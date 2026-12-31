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
using UnityEngine.UI;
using Wish;

namespace RecipeHider
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.recipehider";
        public const string Name = "Recipe Hider";
        public const string ButtonName = "RecipeHider", SwitchName = "RecipeHiderShow";

        const string Lists = "hiding recipes";

        static Parts parts;
        internal static ConfigEntry<bool> Stations, Tools, Gear, Furniture;
        static ConfigEntry<bool> order;
        static FieldInfo recipes, gameOrder, tableUi, tableWindow, tablePanels;
        static bool showHidden;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            showHidden = false;
            Stations = Config.Bind("Hide by itself", "Stations I have", true, "A station you have, placed on a farm, in a chest or in your bag, isn't offered again.");
            Tools = Config.Bind("Hide by itself", "Tools I have as good or better", true, "A tool isn't offered once you have it or a better one, unless something worth making takes it.");
            Gear = Config.Bind("Hide by itself", "Weapons and armor I have better", true, "A weapon or a piece of armor isn't offered once you have it or one with more defense, for weapons of a higher level, unless something worth making takes it.");
            Furniture = Config.Bind("Hide by itself", "Furniture I have", true, "Furniture you have one of isn't offered again.");
            order = Config.Bind("Order", "Tracked and makeable first", true, "Recipes you track come first, then what you can make now. The game's own sorting, once picked, comes before this.");
            parts.Start(Lists, () =>
            {
                Hiding.Start();
                recipes = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "_craftingRecipes"));
                gameOrder = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "_saveCraftingRecipes"));
                tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
                tableWindow = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "ui"));
                tablePanels = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingPanels"));
                var fill = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "InitializeCraftingPanelsRoutine"));
                var open = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "OpenUI"));
                var row = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingPanel), "Initialize"));
                var craft = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "Craft"));
                var harmony = new Harmony(Id);
                // Around Hiccups' search, which then picks from what is left.
                var last = Parts.Patch(typeof(Plugin), "AfterFill");
                last.priority = Priority.Last;
                harmony.Patch(fill, postfix: last);
                harmony.Patch(open, prefix: Parts.Patch(typeof(Plugin), "BeforeOpen"));
                harmony.Patch(row, postfix: Parts.Patch(typeof(Plugin), "AfterRow"));
                harmony.Patch(craft, postfix: Parts.Patch(typeof(Plugin), "AfterCraft"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Lists));
        }

        void Update() { parts.Tell(); }

        static void Try(Action action)
        {
            if (parts.Off(Lists)) return;
            try { action(); }
            catch (Exception e) { parts.TurnOff(Lists, e); }
        }

        // Whether a station's list leaves this recipe out. For the Crafting Book, which looks it up by name.
        public static bool Hides(string recipe)
        {
            var hides = false;
            Try(() => hides = Hiding.Is(recipe));
            return hides;
        }

        // Counts what the player has, once before a run of the above.
        public static void Recount() { Try(Hiding.Look); }

        static void BeforeOpen(CraftingTable __instance) { Try(() => ShowSwitch(__instance)); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowSwitch(CraftingTable table)
        {
            var like = ((CraftingUI)tableUi.GetValue(table)).sortUseNearbyChests;
            var found = like.transform.parent.Find(SwitchName);
            if (!found)
            {
                found = Switches.Add(SwitchName, "", like, like.transform.parent, 13f, on => Try(() =>
                {
                    showHidden = on;
                    table.Initialize(false);
                })).transform;
                // The note's free line, under the game's own two switches.
                found.GetComponent<RectTransform>().anchoredPosition = new Vector2(-49.5f, 40.5f);
            }
            found.GetComponent<Toggle>().SetIsOnWithoutNotify(showHidden);
        }

        static void Count(CraftingTable table)
        {
            var like = ((CraftingUI)tableUi.GetValue(table)).sortUseNearbyChests;
            var found = like.transform.parent.Find(SwitchName);
            if (!found) return;
            var hidden = ((List<Recipe>)recipes.GetValue(table)).Count(r => r && Known(r) && Hiding.Is(r.name));
            found.Find("Label").GetComponent<TextMeshProUGUI>().text = "Show hidden" + (hidden == 0 ? "" : " (" + hidden + ")");
        }

        static void AfterFill(CraftingTable __instance, ref IEnumerator __result) { __result = Fill(__instance, __result); }

        // The game fills the list over many frames, and reads its recipes anew in each.
        static IEnumerator Fill(CraftingTable table, IEnumerator game)
        {
            List<Recipe> mine = null;
            Try(() => mine = Listed(table));
            for (;;)
            {
                bool more;
                var all = mine == null ? null : recipes.GetValue(table);
                if (mine != null) recipes.SetValue(table, mine);
                try { more = game.MoveNext(); }
                finally { if (mine != null) recipes.SetValue(table, all); }
                if (!more) yield break;
                yield return game.Current;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<Recipe> Listed(CraftingTable table)
        {
            Hiding.Look();
            Count(table);
            var all = (List<Recipe>)recipes.GetValue(table);
            var searching = Searching(table);
            var hidden = new HashSet<Recipe>(all.Where(r => r && Known(r) && Hiding.Is(r.name)));
            var shown = all.Where(r => r && (showHidden || searching || !hidden.Contains(r)));
            var ours = order.Value && ReferenceEquals(all, gameOrder.GetValue(table));
            return shown.OrderBy(r => hidden.Contains(r) ? 3 : !ours ? 0 : Hiding.IsTracked(r.name) ? 0 : table.CanCraft(r, 1) ? 1 : 2).ToList();
        }

        // Its skill tomes are another thing every day.
        static bool Known(Recipe recipe) { return !(recipe is SkillTomeRecipe); }

        static void AfterCraft(CraftingTable __instance, Recipe recipe) { Try(() => Thin(__instance, recipe)); }

        // Once a tool is being made, neither it nor what it beats is offered any longer.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Thin(CraftingTable table, Recipe made)
        {
            if (!Known(made) || !Hiding.HasRule(made.name) || !((GameObject)tableWindow.GetValue(table)).activeInHierarchy) return;
            Hiding.Look();
            Count(table);
            if (showHidden || Searching(table)) return;
            var rows = (Dictionary<Recipe, CraftingPanel>)tablePanels.GetValue(table);
            foreach (var row in rows.Where(r => r.Key && r.Value && Known(r.Key) && Hiding.Is(r.Key.name)).ToList()) Drop(rows, row.Key, row.Value);
        }

        static void Drop(Dictionary<Recipe, CraftingPanel> rows, Recipe recipe, CraftingPanel row)
        {
            if (rows.Remove(recipe)) UnityEngine.Object.Destroy(row.gameObject);
        }

        static bool Searching(CraftingTable table) { return !string.IsNullOrWhiteSpace(((CraftingUI)tableUi.GetValue(table)).sortByInput.text); }

        static void AfterRow(CraftingPanel __instance, CraftingTable craftingTable, Recipe recipe) { Try(() => ShowButton(__instance, craftingTable, recipe)); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowButton(CraftingPanel panel, CraftingTable table, Recipe recipe)
        {
            if (!Known(recipe)) return;
            var row = panel.buy20Button.transform.parent;
            var button = row.Find(ButtonName);
            // Under the name, where the row is empty.
            if (!button) button = Vanilla.Button(ButtonName, row, new Vector2(0.5f, 0.5f), new Vector2(-124f, -17f), new Vector2(30f, 12f), panel.buyButtonTMP, 8f, () => Try(() => Click(panel, table, recipe)), true);
            Label(button, recipe);
        }

        static void Label(Transform button, Recipe recipe) { button.Find("Label").GetComponent<TextMeshProUGUI>().text = Hiding.Is(recipe.name) ? "Unhide" : "Hide"; }

        static void Click(CraftingPanel panel, CraftingTable table, Recipe recipe)
        {
            if (Hiding.IsTracked(recipe.name))
            {
                SingletonBehaviour<NotificationStack>.Instance.SendNotification("You track this recipe, so it stays");
                return;
            }
            Hiding.Set(recipe.name, !Hiding.Is(recipe.name));
            Count(table);
            Label(panel.buy20Button.transform.parent.Find(ButtonName), recipe);
            // Only this row goes: filling the list anew would scroll it to the top. One still loading isn't among the panels, and the game waits for it.
            if (!showHidden && !Searching(table) && Hiding.Is(recipe.name)) Drop((Dictionary<Recipe, CraftingPanel>)tablePanels.GetValue(table), recipe, panel);
        }
    }
}
