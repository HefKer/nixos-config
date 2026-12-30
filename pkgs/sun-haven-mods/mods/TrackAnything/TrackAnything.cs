using System;
using System.Collections.Generic;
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
        static FieldInfo signProgress, signPrice, signItems, signText, signKey, tableText, tableKey;
        // The sign or Snaccoon about to speak.
        static object speaker;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            speaker = null;
            var harmony = new Harmony(Id);
            parts.Start(Tracking, () =>
            {
                InLog.Start(harmony);
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")), Parts.Patch(typeof(Plugin), "BeforeLogUpdate"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(DialogueController), "PushDialogue")), Parts.Patch(typeof(Plugin), "BeforeDialogue"));
            });
            parts.Start(Repairs, () =>
            {
                signProgress = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "progressToken"));
                signPrice = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "price"));
                signItems = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "requiredItems"));
                signText = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "text"));
                signKey = Parts.Need(AccessTools.DeclaredField(typeof(RepairSign), "textKey"));
                Speaks(harmony, typeof(RepairSign));
            });
            parts.Start(Snaccoons, () =>
            {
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

        void Update() { parts.Tell(); }

        static void Speaks(Harmony harmony, Type who)
        {
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(who, "Interact")), Parts.Patch(typeof(Plugin), "BeforeSpeaking"), finalizer: Parts.Patch(typeof(Plugin), "AfterSpeaking"));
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
            var progress = (Progress)signProgress.GetValue(sign);
            // The farm's bridge has none, and a sign under construction no answers.
            if (!progress || dialogue.responses == null || !dialogue.responses.ContainsKey(2)) return;
            var about = LocalizeText.TranslateText((string)signKey.GetValue(sign), (string)signText.GetValue(sign));
            var entry = Place(sign.transform, progress.progressID, "Repair: " + What(progress.progressID), Regex.Replace(about, "<.*?>", "").Replace("[]", " "), "Repair it");
            foreach (var item in (List<ItemInfo>)signItems.GetValue(sign)) Need(entry, item.item.id, item.amount);
            Need(entry, Gold, (int)signPrice.GetValue(sign));
            dialogue.responses[3] = dialogue.responses[2];
            dialogue.responses[2] = Offer(entry, () => sign.EndInteract(0));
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
            if (IsQuest(snaccoon.progressTokenWhenFull.progressID, Player.Instance.QuestList)) return feed;
            var feeding = false;
            dialogue.responses = new Dictionary<int, Response>
            {
                { 1, new Response { responseText = () => "See what it wants", action = () => feeding = true } },
                { 2, Offer(Hungry(snaccoon), () => { }) },
                { 3, new Response { responseText = () => ScriptLocalization.Quest_NotRightNow } },
            };
            // The game runs this after any answer.
            return () => { if (feeding) feed(); };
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
            if (snaccoon.bundleType == BundleType.Snaccoon && snaccoon.progressTokenWhenFull) InLog.Update(Hungry(snaccoon));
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
            var box = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            Put(box, row, above.anchorMin, new Vector2(above.anchoredPosition.x + 3f, above.anchoredPosition.y - 19f));
            box.GetComponent<Image>().color = new Color(0.2f, 0.36f, 0.56f);
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            Put(label, box.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f));
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = panel.buyButtonTMP.font;
            text.fontSize = 10f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            box.GetComponent<Button>().onClick.AddListener(() => Try(Recipes, () =>
            {
                InLog.Toggle(Craft(table, recipe));
                Label(box.transform, recipe);
            }));
            return box.transform;
        }

        static void Put(GameObject what, Transform parent, Vector2 anchor, Vector2 at)
        {
            var rect = what.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = at;
            rect.sizeDelta = new Vector2(28f, 13f);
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
