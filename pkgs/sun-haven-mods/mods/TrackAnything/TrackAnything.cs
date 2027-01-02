using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using I2.Loc;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Wish;

namespace TrackAnything
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.trackanything";
        public const string Name = "Track Anything";
        public const string ButtonName = "TrackAnything";

        internal const string Tracking = "tracking";
        const string Repairs = "tracking repairs";
        const string Snaccoons = "tracking Snaccoons";
        const string Recipes = "tracking recipes";
        const int Gold = 60000;

        // The Snaccoons the story asks to feed, while it does.
        static readonly Dictionary<string, string[]> quested = new Dictionary<string, string[]>
        {
            { "NorthTownMonster", new[] { "NewJourneyToWithergate1Quest", "NewJourneyToWithergate2Quest", "ClearingTheRoad2Quest" } },
        };

        static Parts parts;
        static FieldInfo signUsable, signProgress, signPrice, signItems, signText, signKey, tableText, tableKey;
        // The sign or Snaccoon about to speak.
        static object speaker;
        // The signs of every area the player has been in.
        static Entries signs;
        // The Snaccoons spoken to, tracked or not.
        static Entries met;
        static int lookedIn;
        static float lookAt;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            speaker = null;
            signs = met = null;
            lookedIn = -1;
            lookAt = 0f;
            var harmony = new Harmony(Id);
            parts.Start(Tracking, () =>
            {
                InLog.Start(harmony);
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")), Parts.Patch(typeof(Plugin), "BeforeLogUpdate"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(DialogueController), "PushDialogue")), Parts.Patch(typeof(Plugin), "BeforeDialogue"));
            });
            parts.Start(Repairs, () =>
            {
                signUsable = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "canUse"));
                signProgress = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "progressToken"));
                signPrice = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "price"));
                signItems = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "requiredItems"));
                signText = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "text"));
                signKey = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "textKey"));
                Speaks(harmony, typeof(RepairSign));
            });
            parts.Start(Snaccoons, () =>
            {
                Farm.Read("chests.txt");
                Speaks(harmony, typeof(HungryMonster));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(HungryMonster), "EndInteract")), postfix: Parts.Patch(typeof(Plugin), "AfterFeeding"));
            });
            parts.Start(Recipes, () =>
            {
                tableText = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "interactText"));
                tableKey = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "interactTextKey"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingPanel), "Initialize")), postfix: Parts.Patch(typeof(Plugin), "AfterPanel"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "Craft")), Parts.Patch(typeof(Plugin), "BeforeCraft"), Parts.Patch(typeof(Plugin), "AfterCraft"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Tracking) + ", " + parts.State(Repairs) + ", " + parts.State(Snaccoons) + ", " + parts.State(Recipes));
        }

        void Update()
        {
            parts.Tell();
            Try(Repairs, LookAround);
        }

        // Once in each area, when it has settled.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void LookAround()
        {
            if (!Player.Instance || GameManager.SceneTransitioning || ScenePortalManager.ActiveSceneIndex < 0) return;
            if (ScenePortalManager.ActiveSceneIndex != lookedIn)
            {
                lookedIn = ScenePortalManager.ActiveSceneIndex;
                lookAt = Time.unscaledTime + 2f;
            }
            if (lookAt == 0f || Time.unscaledTime < lookAt) return;
            lookAt = 0f;
            foreach (var sign in UnityEngine.Object.FindObjectsOfType<RepairSign>())
            {
                var entry = Repair(sign);
                if (entry != null && (bool)signUsable.GetValue(sign)) Signs().Keep(entry);
            }
        }

        static Entries Signs()
        {
            var file = Parts.Beside("TrackAnythingSigns");
            if (signs == null || signs.File != file) signs = new Entries(file);
            return signs;
        }

        static Entries Met()
        {
            var file = Parts.Beside("TrackAnythingSnaccoons");
            if (met == null || met.File != file) met = new Entries(file);
            return met;
        }

        // Replant looks this up by name. What Snaccoons the player has spoken to still want, by item: those there now, and not among the quests already.
        public static Dictionary<int, int> Feeding()
        {
            var wants = new Dictionary<int, int>();
            Try(Snaccoons, () =>
            {
                var now = (int)SingletonBehaviour<DayCycle>.Instance.Season;
                foreach (var hungry in Met().All.Where(e => (e.Season < 0 || e.Season == now) && !SingletonBehaviour<GameSave>.Instance.GetProgressBoolWorld(e.Progress) && !IsQuest(e.Progress, Player.Instance.QuestList)))
                    foreach (var need in hungry.Needs)
                    {
                        int already;
                        wants.TryGetValue(need.Key, out already);
                        wants[need.Key] = already + need.Value;
                    }
            });
            return wants;
        }

        static void Speaks(Harmony harmony, Type who)
        {
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(who, "Interact")), Parts.Patch(typeof(Plugin), "BeforeSpeaking"), finalizer: Parts.Patch(typeof(Plugin), "AfterSpeaking"));
        }

        // What To Do looks these up by name. What is broken in the areas the player has been in: id, title, where, area, x, y and what it takes as "item:amount,...".
        public static List<string[]> Broken()
        {
            var broken = new List<string[]>();
            Try(Repairs, () => broken = Signs().All.Where(e => !SingletonBehaviour<GameSave>.Instance.GetProgressBoolWorld(e.Progress)).Select(e => new[]
            {
                e.Id, e.Title, e.Finish, e.Scene, e.X.ToString(CultureInfo.InvariantCulture), e.Y.ToString(CultureInfo.InvariantCulture), string.Join(",", e.Needs.Select(n => n.Key + ":" + n.Value).ToArray()),
            }).ToList());
            return broken;
        }

        public static void ToggleRepair(string id)
        {
            Try(Repairs, () =>
            {
                var entry = Signs().Find(id);
                if (entry != null) InLog.Toggle(entry);
            });
        }

        // The ids of everything tracked, and one of the caller's own: put there or brought up to date, and taken off when it is done. `step` says what is left when no item does.
        public static List<string> Chosen()
        {
            var ids = new List<string>();
            Try(Tracking, () => ids = InLog.All.Select(e => e.Id).ToList());
            return ids;
        }

        public static void Put(string id, string title, string about, string step, string npc, string scene, float x, float y, Dictionary<int, int> needs)
        {
            Try(Tracking, () =>
            {
                var entry = new Entry { Id = Entry.Clean(id), Title = title, About = about, Finish = step, Step = step, Npc = npc ?? "", Scene = scene ?? "", X = x, Y = y, Needs = new Dictionary<int, int>(needs) };
                if (InLog.Has(entry.Id)) InLog.Update(entry);
                else InLog.Toggle(entry);
            });
        }

        public static void Drop(string id)
        {
            Try(Tracking, () => { if (InLog.Has(id)) InLog.Forget(id); });
        }

        // For Quest Guide: the person a quest of ours leads to, null for none.
        public static string Whom(string quest)
        {
            string npc = null;
            Try(Tracking, () =>
            {
                var entry = InLog.Of(quest);
                if (entry != null && entry.Npc != "") npc = entry.Npc;
            });
            return npc;
        }

        internal static void Try(string part, Action work)
        {
            if (parts.Off(part) || parts.Off(Tracking)) return;
            try { work(); }
            catch (Exception e)
            {
                parts.TurnOff(part, e);
                if (part != Tracking) return;
                try { InLog.Clear(); }
                catch (Exception) { }
            }
        }

        static void BeforeLogUpdate(QuestList __instance) { Try(Tracking, () => InLog.Sync(__instance)); }
        static void BeforeSpeaking(object __instance) { speaker = __instance; }
        static void AfterSpeaking() { speaker = null; }

        static void BeforeDialogue(DialogueNode dialogue, ref UnityAction onComplete)
        {
            var who = speaker;
            speaker = null;
            if (who == null) return;
            var after = onComplete;
            if (who is RepairSign) Try(Repairs, () => OfferRepair((RepairSign)who, dialogue));
            else Try(Snaccoons, () => after = OfferFeeding((HungryMonster)who, dialogue, after));
            onComplete = after;
        }

        static void AfterFeeding(HungryMonster __instance) { Try(Snaccoons, () => Fed(__instance)); }
        static void AfterPanel(CraftingPanel __instance, CraftingTable craftingTable, Recipe recipe) { Try(Recipes, () => ShowButton(__instance, craftingTable, recipe)); }

        static void BeforeCraft(CraftingTable __instance, Recipe recipe, int amount, out bool __state)
        {
            var made = false;
            Try(Recipes, () => made = InLog.Has(RecipeId(recipe)) && __instance.CanCraft(recipe, amount));
            __state = made;
        }

        static void AfterCraft(CraftingTable __instance, Recipe recipe, bool __state)
        {
            if (!__state) return;
            Try(Recipes, () =>
            {
                InLog.Forget(RecipeId(recipe));
                __instance.NeedsRefresh();
            });
        }

        internal static bool IsQuest(string progress, QuestList log)
        {
            string[] quests;
            return quested.TryGetValue(progress, out quests) && quests.Any(log.HasQuest);
        }

        static Response Offer(Entry entry, Action after)
        {
            return new Response
            {
                responseText = () => InLog.Has(entry.Id) ? "Take off my quests" : "Add to my quests",
                action = () =>
                {
                    Try(Tracking, () => InLog.Toggle(entry));
                    after();
                },
            };
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void OfferRepair(RepairSign sign, DialogueNode dialogue)
        {
            // A sign under construction has no answers.
            if (dialogue.responses == null || !dialogue.responses.ContainsKey(2)) return;
            var entry = Repair(sign);
            if (entry == null) return;
            dialogue.responses[3] = dialogue.responses[2];
            dialogue.responses[2] = Offer(entry, () => sign.EndInteract(0));
        }

        // Null for the farm's bridge, which has no progress.
        static Entry Repair(RepairSign sign)
        {
            var progress = (Progress)signProgress.GetValue(sign);
            if (!progress) return null;
            var about = LocalizeText.TranslateText((string)signKey.GetValue(sign), (string)signText.GetValue(sign));
            var entry = Place(sign.transform, progress.progressID, "Repair: " + What(progress.progressID), Regex.Replace(about, "<.*?>", "").Replace("[]", " "), "Repair it");
            foreach (var item in (List<ItemInfo>)signItems.GetValue(sign)) Need(entry, item.item.id, item.amount);
            Need(entry, Gold, (int)signPrice.GetValue(sign));
            return entry;
        }

        // "RestoringSaleStandOne" to "Sale Stand One". The benches are named after their maps.
        static string What(string progress)
        {
            var what = Regex.Replace(progress, "^(Restoring|Repaired)", "");
            if (what.EndsWith("Bench")) return "Bench";
            return Regex.Replace(what, "(?<=[a-z])(?=[A-Z])", " ").Replace("Cafe", "Café");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static UnityAction OfferFeeding(HungryMonster snaccoon, DialogueNode dialogue, UnityAction feed)
        {
            if (snaccoon.bundleType != BundleType.Snaccoon || !snaccoon.progressTokenWhenFull || dialogue.responses != null || feed == null) return feed;
            var quest = IsQuest(snaccoon.progressTokenWhenFull.progressID, Player.Instance.QuestList);
            Met().Keep(Hungry(snaccoon));
            var meal = Meal(snaccoon);
            if (quest && meal.Count == 0) return feed;
            var feeding = false;
            dialogue.responses = new Dictionary<int, Response>
            {
                { 1, new Response { responseText = () => "See what it wants", action = () => feeding = true } },
                { 3, new Response { responseText = () => ScriptLocalization.Quest_NotRightNow } },
            };
            if (!quest) dialogue.responses[2] = Offer(Hungry(snaccoon), () => { });
            if (meal.Count > 0)
            {
                dialogue.dialogueText = new List<string> { string.Join("\n", dialogue.dialogueText.ToArray()) + "\nYour bag and chests have: " + string.Join(", ", meal.Select(m => m.Value + " " + ItemName(m.Key)).ToArray()) };
                var all = meal.Sum(m => m.Value) == Hungry(snaccoon).Needs.Values.Sum();
                dialogue.responses[0] = new Response
                {
                    responseText = () => all ? "Feed it all it wants" : "Feed it what you have",
                    action = () => Try(Snaccoons, () => Feed(snaccoon)),
                };
            }
            // The game runs this after any answer.
            return () => { if (feeding) feed(); };
        }

        // What it still wants and the player has anywhere.
        static Dictionary<int, int> Meal(HungryMonster snaccoon)
        {
            Stock.Forget();
            return Hungry(snaccoon).Needs.ToDictionary(n => n.Key, n => Math.Min(n.Value, Supply.Bag.GetAmount(n.Key) + Stock.InChests(n.Key).Sum(c => c.Value))).Where(n => n.Value > 0).ToDictionary(n => n.Key, n => n.Value);
        }

        // Into its slots without its window. What finds no place comes back to the bag.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Feed(HungryMonster snaccoon)
        {
            var into = snaccoon.sellingInventory;
            for (var i = 0; i < into.Items.Count; i++)
            {
                var slot = into.Items[i];
                if (!slot.slot || !slot.slot.onlyAcceptSpecificItem || slot.slot.serializedItemToAccept == null) continue;
                var lacks = slot.slot.numberOfItemToAccept - slot.amount;
                if (lacks <= 0) continue;
                foreach (var food in Supply.Take(slot.slot.serializedItemToAccept.id, lacks))
                {
                    var left = food.amount;
                    try { Slots.Add(into, food.item, ref left, i, i + 1); }
                    finally { if (left > 0) Supply.Land(food.item, left); }
                }
            }
            snaccoon.UpdateChestForMultiplayer();
            // Wakes it up when it had enough, as closing its window does.
            snaccoon.EndInteract(0);
        }

        static string ItemName(int id)
        {
            var item = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
            return LocalizeText.TranslateText(item.keyName, item.name);
        }

        static Entry Hungry(HungryMonster snaccoon)
        {
            var entry = Place(snaccoon.transform, snaccoon.progressTokenWhenFull.progressID, "Feed the Snaccoon", "It sleeps in the way, and wakes up once it had all it wants.", "Feed it");
            if (snaccoon.hasSetSeason) entry.Season = (int)snaccoon.setSeason;
            foreach (var slot in snaccoon.sellingInventory.Items)
                if (slot.slot && slot.slot.onlyAcceptSpecificItem && slot.slot.serializedItemToAccept != null)
                    Need(entry, slot.slot.serializedItemToAccept.id, slot.slot.numberOfItemToAccept - slot.amount);
            return entry;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Fed(HungryMonster snaccoon)
        {
            if (snaccoon.bundleType != BundleType.Snaccoon || !snaccoon.progressTokenWhenFull) return;
            InLog.Update(Hungry(snaccoon));
            Met().Keep(Hungry(snaccoon));
        }

        static Entry Place(Transform at, string progress, string title, string about, string finish)
        {
            var where = SceneName();
            var p = at.position;
            return new Entry
            {
                Id = progress,
                Progress = progress,
                Title = title,
                About = about + (where == "" ? "" : " Where: " + where + "."),
                Finish = finish + (where == "" ? "" : ", " + where),
                Scene = ScenePortalManager.ActiveSceneName,
                X = p.x,
                Y = p.y,
            };
        }

        static void Need(Entry entry, int item, int amount)
        {
            if (amount <= 0) return;
            int already;
            entry.Needs.TryGetValue(item, out already);
            entry.Needs[item] = already + amount;
        }

        static string SceneName()
        {
            SceneSettings scene;
            var known = SceneSettingsManager.Instance.sceneNameDictionary.TryGetValue(ScenePortalManager.ActiveSceneName, out scene);
            return known && scene ? scene.formalSceneName ?? "" : "";
        }

        // For Crafting Book, by the recipe's own name: is it among the quests, and put it there or take it off. An empty scene where no station is known.
        public static bool Tracks(string recipe)
        {
            var on = false;
            Try(Recipes, () => on = InLog.Has("recipe " + Entry.Clean(recipe)));
            return on;
        }

        public static void Track(string recipe, string item, Dictionary<int, int> needs, string station, string scene, float x, float y)
        {
            Try(Recipes, () => InLog.Toggle(new Entry
            {
                Id = "recipe " + Entry.Clean(recipe), Title = "Craft: " + item, About = "Made at: " + station + ".", Finish = "Craft it, " + station,
                Scene = scene, X = x, Y = y, Needs = new Dictionary<int, int>(needs),
            }));
        }

        static string RecipeId(Recipe recipe) { return "recipe " + Entry.Clean(recipe.name); }

        // Under the game's own craft buttons, on a recipe the player can't make yet.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowButton(CraftingPanel panel, CraftingTable table, Recipe recipe)
        {
            var row = panel.buy20Button.transform.parent;
            var button = row.Find(ButtonName);
            // What a skill tome takes changes every day.
            var show = !(recipe is SkillTomeRecipe) && (InLog.Has(RecipeId(recipe)) || !table.CanCraft(recipe, 1));
            if (show && !button) button = AddButton(panel, row, table, recipe);
            if (!button) return;
            button.gameObject.SetActive(show);
            Label(button, recipe);
        }

        static void Label(Transform button, Recipe recipe)
        {
            button.Find("Label").GetComponent<TextMeshProUGUI>().text = InLog.Has(RecipeId(recipe)) ? "Stop" : "Track";
        }

        static Transform AddButton(CraftingPanel panel, Transform row, CraftingTable table, Recipe recipe)
        {
            var above = panel.buy20Button.GetComponent<RectTransform>();
            // Between the crafting time and the panel's edge.
            var at = new Vector2(above.anchoredPosition.x + 7f, above.anchoredPosition.y - 19f);
            Transform button = null;
            button = Vanilla.Button(ButtonName, row, above.anchorMin, at, new Vector2(26f, 14f), panel.buyButtonTMP, 9f, () => Try(Recipes, () =>
            {
                InLog.Toggle(Craft(table, recipe));
                Label(button, recipe);
            }), true);
            return button;
        }

        static Entry Craft(CraftingTable table, Recipe recipe)
        {
            var made = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[recipe.output2.id];
            var at = LocalizeText.TranslateText((string)tableKey.GetValue(table), (string)tableText.GetValue(table));
            var entry = Place(table.transform, "", "Craft: " + LocalizeText.TranslateText(made.keyName, made.name), "Made at: " + at + ".", "Craft it, " + at);
            entry.Id = RecipeId(recipe);
            foreach (var input in recipe.Input)
                // These two refill by themselves.
                if (input.name != "Mana" && input.name != "Health")
                    Need(entry, input.id, recipe.ModifiedAmount(input.amount, input.id, recipe.output2.id, recipe.isFood));
            return entry;
        }
    }
}
