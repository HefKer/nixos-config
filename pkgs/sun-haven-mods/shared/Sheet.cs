// Compiled into each mod: a window of its own that is a copy of a crafting station's.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using PSS;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;

namespace Shared
{
    // The game's list, note on the left and frame, without the station's own parts. `guard` runs whatever a click or a late answer starts.
    internal class Sheet
    {
        // Any table will do, they share their window.
        const int SomeTable = 10684;
        internal static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);

        readonly string name, title;
        readonly Action<Action> guard;
        FieldInfo tableUi, tableWindow, tablePanel;
        GameObject window;
        CraftingUI like;

        // A recipe's row, to copy.
        internal CraftingPanel RowLike;
        internal Transform Pane, Note, Frame;
        internal SunHavenInputField Search;
        internal readonly Dictionary<string, Toggle> Switches = new Dictionary<string, Toggle>();

        internal Sheet(string name, string title, Action<Action> guard)
        {
            this.name = name;
            this.title = title;
            this.guard = guard;
            tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
            tableWindow = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "ui"));
            tablePanel = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "_craftingPanelPrefab"));
        }

        internal bool IsOpen { get { return window && window.activeInHierarchy; } }

        // `build` adds what is the mod's own, once.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Open(Action<CraftingTable> build, Action show)
        {
            if (window && RowLike)
            {
                Show(show);
                return;
            }
            Drop();
            Database.GetData(SomeTable, (ItemData item) => guard(() =>
            {
                var table = item.useItem is Placeable ? ((Placeable)item.useItem).Decoration as CraftingTable : null;
                if (!table) throw new MissingMemberException("no crafting table to copy the window of");
                // The answer may come twice after two clicks.
                if (!window)
                {
                    var copy = Copy(table);
                    build(table);
                    window = copy;
                }
                Show(show);
            }), () => { });
        }

        void Show(Action show)
        {
            if (UIHandler.InventoryOpen) UIHandler.Instance.CloseInventory();
            UIHandler.Instance.CloseExternalUI();
            UIHandler.Instance.OpenUI(window, window.transform.parent);
            show();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Close()
        {
            if (IsOpen) UIHandler.Instance.CloseExternalUI(window);
        }

        // The mod broke.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Drop()
        {
            Close();
            if (window) UnityEngine.Object.Destroy(window.transform.parent.gameObject);
            window = null;
        }

        // The same part in the copy: a station keeps the list of its window's parts outside of it.
        static T Twin<T>(T part, Transform from, Transform to) where T : Component
        {
            var path = new Stack<int>();
            for (var at = part.transform; at != from; at = at.parent)
            {
                if (!at) throw new MissingMemberException("a station's window lost " + part.name);
                path.Push(at.GetSiblingIndex());
            }
            while (path.Count > 0) to = to.GetChild(path.Pop());
            return to.GetComponent<T>();
        }

        static bool Under(Transform part, Transform top)
        {
            for (; part; part = part.parent) if (part == top) return true;
            return false;
        }

        GameObject Copy(CraftingTable table)
        {
            like = (CraftingUI)tableUi.GetValue(table);
            RowLike = (CraftingPanel)tablePanel.GetValue(table);
            Switches.Clear();
            var from = ((GameObject)tableWindow.GetValue(table)).transform;
            // Where the game puts the window back on closing. Off with the window, not with the copy still in the works.
            var home = new GameObject(name);
            home.transform.SetParent(UIHandler.Instance.transform, false);
            var copy = UnityEngine.Object.Instantiate(from.gameObject, home.transform);
            copy.SetActive(false);
            copy.name = name;
            Pane = Twin(like.craftingPane, from, copy.transform);
            Search = Twin(like.sortByInput, from, copy.transform);
            var heading = Twin(like.titleText, from, copy.transform);
            // It would write the station's name back once the window opens.
            var translator = heading.GetComponent("Localize");
            if (translator) UnityEngine.Object.DestroyImmediate(translator);
            heading.text = title;
            Note = Search.transform.parent.parent;
            Frame = Note.parent;
            for (var i = 0; i < Frame.childCount; i++)
            {
                var part = Frame.GetChild(i);
                var exit = part.name.StartsWith("ExitButton", StringComparison.Ordinal);
                part.gameObject.SetActive(exit || part.name.StartsWith("Background", StringComparison.Ordinal) || part == Note || Under(Pane, part) || Under(heading.transform, part));
                if (!exit) continue;
                // The copied one closes the table it came from.
                var button = part.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => guard(Close));
            }
            for (var i = 0; i < Note.childCount; i++) Note.GetChild(i).gameObject.SetActive(Under(Search.transform, Note.GetChild(i)));
            Search.onValueChanged = new SunHavenInputField.OnChangeEvent();
            return copy;
        }

        internal void Heading(string text, float y)
        {
            var font = like.sortUseNearbyChests.GetComponentsInChildren<TextMeshProUGUI>(true).First();
            var label = Vanilla.Label(text + " heading", Note, Middle, new Vector2(0f, y), new Vector2(140f, 20f), font, 16f);
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
        }

        internal Toggle Switch(string name, float y, Action<bool> change)
        {
            var toggle = Shared.Switches.Add(name, name, like.sortUseNearbyChests, Note, 13f, on => guard(() => change(on)));
            toggle.GetComponent<RectTransform>().anchoredPosition = new Vector2(-49.5f, y);
            return Switches[name] = toggle;
        }

        // In the strip under the list, empty in a station's window too.
        internal Transform Below(string name, float x, float width, Action click)
        {
            return Vanilla.Button(name, Frame, Middle, new Vector2(x, -174f), new Vector2(width, 20f), RowLike.buyButtonTMP, 11f, () => guard(click), true);
        }

        internal void Clear()
        {
            for (var i = Pane.childCount - 1; i >= 0; i--)
            {
                var old = Pane.GetChild(i).gameObject;
                // Gone at the end of the frame, and out of the layout at once.
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }
        }

        internal void ToTop()
        {
            var scroll = Pane.GetComponentInParent<ScrollRect>();
            if (scroll) scroll.verticalNormalizedPosition = 1f;
        }

        internal static TextMeshProUGUI Text(Transform button) { return button.Find("Label").GetComponent<TextMeshProUGUI>(); }

        // A section's heading: a dark strip, no button to look at, although a click folds it.
        internal Transform Bar(string text, Action click = null)
        {
            var bar = Vanilla.Button("Bar", Pane, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(340f, 20f), RowLike.buyButtonTMP, 14f, () => guard(click ?? (() => { })));
            Vanilla.Strip(bar.GetComponent<Image>());
            var label = Text(bar);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = Vanilla.Gold;
            label.GetComponent<RectTransform>().sizeDelta = new Vector2(324f, 20f);
            label.text = text;
            return bar;
        }

        internal void More(int left, Action click) { Middling("Show " + left + " more", 130f, true, click); }

        // One button for a whole list.
        internal void All(string text, Action click) { Middling(text, 200f, false, click); }

        internal void Say(string text)
        {
            var line = Vanilla.Label("Bar", Pane, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(340f, 24f), RowLike.buyButtonTMP, 13f);
            line.alignment = TextAlignmentOptions.Center;
            line.color = Color.white;
            line.text = text;
        }

        // The list makes its lines as wide as itself: a button that isn't needs one to stand in.
        void Middling(string text, float width, bool quiet, Action click)
        {
            var line = new GameObject("Bar", typeof(RectTransform));
            Vanilla.Place(line, Pane, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(340f, 24f));
            Text(Vanilla.Button("Press", line.transform, Middle, new Vector2(0f, 0f), new Vector2(width, 20f), RowLike.buyButtonTMP, 13f, () => guard(click), quiet)).text = text;
        }

        // A row as in a station's list. `body` holds its parts.
        internal CraftingPanel Row(string name, out Transform body)
        {
            var row = UnityEngine.Object.Instantiate(RowLike, Pane);
            row.name = name;
            body = row.buyButton.transform.parent;
            return row;
        }

        internal static void Timer(CraftingPanel row, Transform body, bool on)
        {
            row.craftTimeTMP.gameObject.SetActive(on);
            var clock = body.Find("TimerImage");
            if (clock) clock.gameObject.SetActive(on);
        }

        // Without what only a recipe has.
        internal static void Plain(CraftingPanel row, Transform body)
        {
            foreach (var part in new Component[] { row.buyButton, row.buy5Button, row.buy20Button, row.input1Image, row.input2Image, row.input3Image }) part.gameObject.SetActive(false);
            Timer(row, body, false);
            var back = body.GetComponent<Image>();
            if (back) Vanilla.Paper(back);
        }

        internal void Picture(ItemImage image, int id, string text, int amount, bool lacking)
        {
            image.SetAmount(text, amount);
            image.SetDisabled(lacking);
            Database.GetData(id, (ItemData item) => guard(() =>
            {
                if (!image) return;
                image.Initialize(item.GetItem());
                image.SetAmount(text, amount);
            }), () => { });
        }
    }
}
