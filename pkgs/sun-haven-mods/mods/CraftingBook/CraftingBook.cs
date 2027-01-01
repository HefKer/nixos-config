using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using TMPro;
using UnityEngine;
using Wish;

namespace CraftingBook
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.craftingbook";
        public const string Name = "Crafting Book";
        public const string ButtonName = "CraftingBookButton", ElsewhereName = "CraftingBookElsewhere", QuestName = "CraftingBookQuest";

        const string Whole = "the crafting book", Quests = "the quests' craft buttons";
        // Looking at every chest and station takes a moment, and the log asks twice a second.
        const float LookEvery = 10f;
        const int MostElsewhere = 5;

        static Parts parts;
        internal static Dictionary<string, ConfigEntry<bool>> Kinds;
        internal static ConfigEntry<Sorting> Sort;
        internal static ConfigEntry<int> Days;
        internal static ConfigEntry<Grouping> Group;
        static FieldInfo tableUi, tablePanels;
        // What to search for in the station about to open, and until when.
        static string wanted;
        static float wantedUntil;
        static float nextLook;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            wanted = null;
            nextLook = 0f;
            Kinds = new Dictionary<string, ConfigEntry<bool>>();
            foreach (var kind in Listing.Kinds) Kinds[kind] = Config.Bind("Kinds", kind, kind != "Furniture", "The book lists these. Its own switches change this, and search finds every kind.");
            Sort = Config.Bind("List", "Sort", Sorting.Makeable, "What comes first. The button under the list changes this.");
            Group = Config.Bind("List", "Group", Grouping.Kind, "How the list is divided. The button under the list changes this.");
            Days = Config.Bind("Stations", "Days to queue", 3, new ConfigDescription("How many days of work a station is given at once by what it could be making, as far as your chests go.", new AcceptableValueRange<int>(1, 7)));
            parts.Start(Whole, () =>
            {
                Known.Start();
                Book.Start();
                Suggest.Start();
                var harmony = new Harmony(Id);
                Benches.Start(harmony);
                tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
                tablePanels = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingPanels"));
                var open = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "OpenUI"));
                var fill = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "InitializeCraftingPanelsRoutine"));
                var bag = Parts.Need(AccessTools.DeclaredMethod(typeof(UIHandler), "OpenInventory"));
                harmony.Patch(open, postfix: Parts.Patch(typeof(Plugin), "AfterOpen"));
                harmony.Patch(fill, postfix: Parts.Patch(typeof(Plugin), "AfterFill"));
                harmony.Patch(bag, postfix: Parts.Patch(typeof(Plugin), "AfterBag"));
            });
            parts.Start(Quests, () => new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")), postfix: Parts.Patch(typeof(Plugin), "AfterLog")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Whole) + ", " + parts.State(Quests));
        }

        void Update()
        {
            parts.Tell();
            Try(Book.Tick);
        }

        internal static void Try(Action action)
        {
            if (parts.Off(Whole)) return;
            try { action(); }
            catch (Exception e)
            {
                parts.TurnOff(Whole, e);
                try { Book.Drop(); }
                catch (Exception) { }
            }
        }

        // For What To Do: what the stations are making and what is done there.
        public static void ShowWorks() { Try(() => Book.Open("", true)); }

        // For What To Do: how many stations hold something finished, on which farms, and one such item. Null for none.
        public static string[] Finished()
        {
            string[] finished = null;
            Try(() =>
            {
                Benches.Look();
                var done = Benches.Jobs().Where(j => j.Done).ToList();
                var benches = done.SelectMany(j => j.Benches).Distinct().ToList();
                if (benches.Count > 0) finished = new[] { benches.Count.ToString(), string.Join(", ", benches.Where(b => b.Farm != null).Select(b => b.Farm.Name).Distinct().ToArray()), done[0].Item.ToString() };
            });
            return finished;
        }

        // For What To Do: all of it into the bag, from wherever the player is.
        public static void TakeFinished()
        {
            Try(() =>
            {
                Benches.Look();
                foreach (var job in Benches.Jobs().Where(j => j.Done).ToList()) Benches.Take(job, () => { });
            });
        }

        // For What To Do: what stations with little left to do could be making, as recipe, item, how many of it, how often, and the rest in words.
        public static List<string[]> Ideas()
        {
            var ideas = new List<string[]>();
            Try(() => ideas = Suggest.All().Select(i => new[] { i.Craft.Name, i.Craft.Output.ToString(), (i.Times * i.Craft.Amount).ToString(), i.Times.ToString(), Suggest.Detail(i) }).ToList());
            return ideas;
        }

        public static void MakeIdea(string recipe, int times)
        {
            Try(() =>
            {
                var idea = Suggest.All().Find(i => i.Craft.Name == recipe);
                if (idea != null) Book.Make(idea.Craft, Math.Min(times, idea.Times));
            });
        }

        // Each only as far as what the ones before it leave.
        public static void MakeIdeas()
        {
            Try(() =>
            {
                foreach (var idea in Suggest.All().ToList()) Book.Make(idea.Craft, idea.Times);
            });
        }

        public static void ShowRecipe(string item) { Try(() => Book.Open(item)); }

        // With what it lacks and how to make that first.
        public static void ShowParts(string recipe) { Try(() => Book.Open("", false, recipe)); }

        static void AfterLog(QuestList __instance)
        {
            if (parts.Off(Whole) || parts.Off(Quests)) return;
            try { OnQuests(__instance); }
            catch (Exception e) { parts.TurnOff(Quests, e); }
        }

        const string TrackedRecipe = "TrackAnything recipe ";

        // On each quest in sight that asks for something the player could make, and on a tracked recipe.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void OnQuests(QuestList log)
        {
            var looked = false;
            foreach (var bundle in log.quests.Where(b => b.questPanel && b.questPanel.gameObject.activeInHierarchy))
            {
                var open = Tracked(bundle.quest) || !bundle.complete && Asked(bundle.quest).Any(i => Player.Instance.Inventory.GetAmount(i.id) < i.amount);
                if (open && !looked && Time.unscaledTime >= nextLook)
                {
                    Known.Look();
                    nextLook = Time.unscaledTime + LookEvery;
                }
                looked |= open;
                var show = open && ToMake(bundle.quest) != null;
                var button = bundle.questPanel.transform.Find(QuestName);
                if (show && !button) AddToQuest(bundle.questPanel, bundle.quest);
                else if (button && button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
            }
        }

        static void AddToQuest(QuestPanel panel, Quest quest)
        {
            // Left of Quest Guide's button, where Hand In Anywhere has its own once the quest is complete.
            var button = Vanilla.Button(QuestName, panel.transform, new Vector2(0f, 0.5f), new Vector2(184f, -36f), new Vector2(60f, 18f), panel.questProgress, 13f, () => Try(() =>
            {
                Known.Look();
                var craft = ToMake(quest);
                if (craft != null) Book.Open("", false, craft.Name);
            }));
            button.Find("Label").GetComponent<TextMeshProUGUI>().text = "Craft";
        }

        // Track Anything's quests are named after their recipe.
        static bool Tracked(Quest quest) { return quest.name.StartsWith(TrackedRecipe, StringComparison.Ordinal); }

        static IEnumerable<SerializedItemDataAmount> Asked(Quest quest) { return quest.questAsset.itemRequirements.SelectMany(r => r.items2); }

        // For the first thing that no chest in reach has either: what lacks the least, at the nearest station.
        static Craft ToMake(Quest quest)
        {
            if (Tracked(quest)) return Known.Crafts.Find(c => TrackedRecipe + c.Name == quest.name);
            return Asked(quest).Where(i => Known.Have(i.id) < i.amount)
                .Select(i => Known.Crafts.Where(c => c.Output == i.id).OrderBy(c => Known.Lacks(c)).ThenBy(c => Known.At(c).Reach).FirstOrDefault()).FirstOrDefault(c => c != null);
        }

        static void AfterBag(UIHandler __instance) { Try(() => AddToBag(__instance)); }

        // Between the bag's sorting and its trash can.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AddToBag(UIHandler ui)
        {
            var row = ui._inventoryUI.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "UtilityButtons");
            if (!row) throw new MissingMemberException("the bag has no row of buttons");
            if (row.Find(ButtonName)) return;
            var font = ui._inventoryUI.transform.GetComponentsInChildren<TextMeshProUGUI>(true).First();
            // Half of it, beside What To Do's button.
            AddButton(row, new Vector2(-36.5f, -63f), new Vector2(45f, 20f), font, "Recipes");
        }

        static void AddButton(Transform row, Vector2 at, Vector2 size, TMP_Text font, string text)
        {
            var button = Vanilla.Button(ButtonName, row, new Vector2(0.5f, 0.5f), at, size, font, 12f, () => Try(() => Book.Open()));
            button.Find("Label").GetComponent<TextMeshProUGUI>().text = text;
        }

        static void AfterOpen(CraftingTable __instance) { Try(() => InStation(__instance)); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void InStation(CraftingTable table)
        {
            Known.Opened(table.id);
            var ui = (CraftingUI)tableUi.GetValue(table);
            var box = ui.sortByInput.transform.parent;
            // Left of the search box, past the tabs some stations have.
            if (!box.Find(ButtonName)) AddButton(box, new Vector2(-108f, 0f), new Vector2(66f, 18f), ui.titleText, "All recipes");
            if (wanted != null && Time.unscaledTime < wantedUntil) ui.sortByInput.text = wanted;
            wanted = null;
        }

        // To where it is made.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Go(Craft craft)
        {
            var station = Known.At(craft);
            var item = Known.Name(craft.Output);
            if (station.Reach == Reach.Here && station.Table)
            {
                CloseWindows();
                wanted = item;
                // Finished crafts drop out first, which takes a moment.
                wantedUntil = Time.unscaledTime + 10f;
                station.Table.Interact(0);
                return;
            }
            if (station.Reach == Reach.Placed)
            {
                var lead = Others.Find<Func<string, string, string, string, float, float, bool>>("QuestGuide.Plugin", "Lead");
                CloseWindows();
                if (lead == null || !lead("Make " + item, "Use the " + station.Name, null, station.Scene, station.X, station.Y)) Say("The " + station.Name + " is on your farm in " + station.Farm.Name);
                return;
            }
            if (station.Reach == Reach.Held) Say("Your " + station.Name + " isn't placed: it is in your bag or a chest");
            else if (station.Reach == Reach.Seen) Say("You used the " + station.Name + " somewhere else, not on a farm of yours");
            else Book.Open(station.Name);
        }

        static void CloseWindows()
        {
            Book.Close();
            UIHandler.Instance.CloseExternalUI();
        }

        internal static void Say(string text) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(text); }

        static void AfterFill(CraftingTable __instance, ref IEnumerator __result) { __result = Fill(__instance, __result); }

        static IEnumerator Fill(CraftingTable table, IEnumerator game)
        {
            while (game.MoveNext()) yield return game.Current;
            Try(() => Elsewhere(table));
        }

        // A search that finds nothing here says which station has it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Elsewhere(CraftingTable table)
        {
            var ui = (CraftingUI)tableUi.GetValue(table);
            var words = (ui.sortByInput.text ?? "").Trim();
            if (words.Length < 3 || ((ICollection)tablePanels.GetValue(table)).Count > 0) return;
            Known.Look();
            var found = Known.Crafts.Where(c => Known.Name(c.Output).IndexOf(words, StringComparison.CurrentCultureIgnoreCase) >= 0 && !c.Stations.Contains(table.id)).Take(MostElsewhere);
            foreach (var craft in found)
            {
                var one = craft;
                var button = Vanilla.Button(ElsewhereName, ui.craftingPane, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(340f, 22f), ui.titleText, 12f, () => Try(() => Go(one)), true);
                button.Find("Label").GetComponent<TextMeshProUGUI>().text = Known.Name(craft.Output) + ": made at " + Known.At(craft).Name;
            }
        }
    }
}
