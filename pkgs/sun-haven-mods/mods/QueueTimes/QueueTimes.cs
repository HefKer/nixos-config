using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using Shared;
using TMPro;
using UnityEngine;
using Wish;

namespace QueueTimes
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.queuetimes";
        public const string Name = "Queue Times";
        public const string TotalName = "QueueTimes";

        const string Times = "crafting queue times";

        // Crafts of one item in a row, which the game shows as one picture. In game minutes.
        class Stack { internal Item Item; internal int Crafts, Makes; internal float Each, Ready; }

        static Parts parts;
        static FieldInfo tableUi, tableData, hoveredImage;
        static CraftingTable open;
        // The picture whose tooltip the game is filling in right now.
        static ItemImage filling;
        static float nextLook;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            open = null;
            filling = null;
            nextLook = 0f;
            parts.Start(Times, () =>
            {
                tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
                tableData = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingData"));
                hoveredImage = Parts.Need(AccessTools.DeclaredField(typeof(ItemImage), "_currentHoveredIcon"));
                var opening = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "OpenUI"));
                var select = Parts.Need(AccessTools.DeclaredMethod(typeof(ItemImage), "Select"));
                var text = Parts.Need(AccessTools.DeclaredMethod(typeof(Tooltip), "SetText"));
                var harmony = new Harmony(Id);
                harmony.Patch(opening, postfix: Parts.Patch(typeof(Plugin), "AfterOpen"));
                harmony.Patch(select, prefix: Parts.Patch(typeof(Plugin), "BeforeHover"), postfix: Parts.Patch(typeof(Plugin), "AfterHover"));
                harmony.Patch(text, prefix: Parts.Patch(typeof(Plugin), "BeforeText"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Times));
        }

        void Update()
        {
            parts.Tell();
            if (ReferenceEquals(open, null) || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.5f;
            Try(Look);
        }

        static void Try(Action action)
        {
            if (parts.Off(Times)) return;
            try { action(); }
            catch (Exception e)
            {
                parts.TurnOff(Times, e);
                open = null;
                filling = null;
            }
        }

        static void AfterOpen(CraftingTable __instance)
        {
            open = __instance;
            nextLook = 0f;
        }

        static void BeforeHover(ItemImage __instance) { filling = __instance; }
        static void AfterHover() { filling = null; }

        static void BeforeText(ref string description)
        {
            if (ReferenceEquals(open, null)) return;
            var text = description;
            Try(() => text = Lines() + text);
            description = text;
        }

        // Keeps the total and an open tooltip counting down.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            var ui = open ? (CraftingUI)tableUi.GetValue(open) : null;
            if (!ui || !ui.cancelButton.gameObject.activeInHierarchy)
            {
                open = null;
                return;
            }
            float total;
            Stacks(ui, out total);
            var stack = ui.screenProgressSlider.transform.parent;
            var label = stack.Find(TotalName) ?? AddTotal(ui, stack);
            label.gameObject.SetActive(total > 0f);
            label.GetComponent<TextMeshProUGUI>().text = "Total: " + Text(total);

            var image = (ItemImage)hoveredImage.GetValue(null);
            if (image && image.Item != null && ui.craftingQueueImages.Contains(image))
                image.Item.GetToolTip(Tooltip.Instance, Math.Max(1, image.Amount), image.ShopItem);
        }

        // On the queue's red strip, right of the progress bar.
        static Transform AddTotal(CraftingUI ui, Transform stack)
        {
            var bar = ui.screenProgressSlider.GetComponent<RectTransform>().anchoredPosition;
            var text = Vanilla.Label(TotalName, stack, new Vector2(0.5f, 0.5f), new Vector2(bar.x + 92f, bar.y), new Vector2(80f, 16f), ui.titleText, 11f);
            text.alignment = TextAlignmentOptions.Center;
            return text.transform;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Lines()
        {
            var image = filling ? filling : (ItemImage)hoveredImage.GetValue(null);
            var ui = open && image ? (CraftingUI)tableUi.GetValue(open) : null;
            var at = ui ? ui.craftingQueueImages.IndexOf(image) : -1;
            if (at < 0) return "";
            float total;
            var stacks = Stacks(ui, out total);
            if (at >= stacks.Count) return "";
            var s = stacks[at];
            return "<b>Each" + (s.Makes > 1 ? " " + s.Makes : "") + ":</b> " + Text(s.Each)
                + "\n<b>" + (s.Crafts > 1 ? "All ready in" : "Ready in") + ":</b> " + Text(s.Ready)
                + (stacks.Count > 1 ? "\n<b>Whole queue:</b> " + Text(total) : "") + "\n\n";
        }

        // In the game's own order and grouping, so a picture's place says which stack it is.
        static List<Stack> Stacks(CraftingUI ui, out float total)
        {
            var stacks = new List<Stack>();
            total = 0f;
            var data = (CraftingTableData)tableData.GetValue(open);
            if (data == null) return stacks;
            var first = true;
            foreach (var craft in data.items)
            {
                // The game stores the time stretched by its day speed setting. Its recipe list shows it unstretched.
                var each = craft.craftTime / Settings.DaySpeedMultiplier;
                total += first ? each * (1f - Math.Min(1f, Math.Max(0f, ui.value))) : each;
                first = false;
                if (stacks.Count >= ui.craftingQueueImages.Count) continue;
                var last = stacks.Count == 0 ? null : stacks[stacks.Count - 1];
                if (last == null || !last.Item.EquivalentItem(craft.item)) stacks.Add(last = new Stack { Item = craft.item, Each = each, Makes = craft.amount });
                last.Crafts++;
                last.Ready = total;
            }
            return stacks;
        }

        // Worded like the recipe list: 15 minutes, 1.5 hours.
        public static string Text(float minutes)
        {
            var whole = Math.Max(1, (int)Math.Ceiling(minutes - 0.01f));
            if (whole < 60) return whole + (whole == 1 ? " minute" : " minutes");
            var hours = (whole / 60f).ToString("0.#", CultureInfo.InvariantCulture);
            return hours + (hours == "1" ? " hour" : " hours");
        }
    }
}
