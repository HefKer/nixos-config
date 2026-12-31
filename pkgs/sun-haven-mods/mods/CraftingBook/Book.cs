using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using PSS;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace CraftingBook
{
    // The window: a copy of a station's own, with every known recipe in it.
    static class Book
    {
        internal const string WindowName = "CraftingBook";
        // Any table will do, they share their window.
        const int SomeTable = 10684;
        const int Batch = 30, StartOf = 5;
        static readonly Vector2 middle = new Vector2(0.5f, 0.5f);

        static FieldInfo tableUi, tableWindow, tablePanel;
        static GameObject window;
        static CraftingUI like;
        static CraftingPanel rowLike;
        static Transform pane;
        static SunHavenInputField search;
        static Dictionary<string, Toggle> switches;
        static Transform sortButton, groupButton, worksButton;
        // Shows what the stations are making in place of the recipes.
        static bool works;
        static List<Job> jobs = new List<Job>();
        static readonly List<KeyValuePair<Job, TextMeshProUGUI>> clocks = new List<KeyValuePair<Job, TextMeshProUGUI>>();
        static float countAt;
        static Func<string, bool> tracks;
        static Action<string, string, Dictionary<int, int>, string, string, float, float> track;
        // How many more than the first few each section shows.
        static readonly Dictionary<string, int> more = new Dictionary<string, int>();
        static float refillAt;
        static bool makeable, tracked, uneaten, hidden;
        static Action<Transform, bool> heart;
        static readonly HashSet<string> folded = new HashSet<string>();
        static Func<string, bool> hides;
        static Action recount;
        static bool lookedForHider;

        internal static void Start()
        {
            tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
            tableWindow = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "ui"));
            tablePanel = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "_craftingPanelPrefab"));
            window = null;
            refillAt = 0f;
            makeable = tracked = uneaten = hidden = lookedForHider = works = false;
            folded.Clear();
        }

        internal static bool IsOpen { get { return window && window.activeInHierarchy; } }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Open(string words = "")
        {
            if (window && rowLike)
            {
                Show(words);
                return;
            }
            Drop();
            Database.GetData(SomeTable, (ItemData item) => Plugin.Try(() =>
            {
                var table = item.useItem is Placeable ? ((Placeable)item.useItem).Decoration as CraftingTable : null;
                if (!table) throw new MissingMemberException("no crafting table to copy the window of");
                // The answer may come twice after two clicks.
                if (!window) Build(table);
                Show(words);
            }), () => { });
        }

        static void Show(string words)
        {
            if (UIHandler.InventoryOpen) UIHandler.Instance.CloseInventory();
            UIHandler.Instance.CloseExternalUI();
            UIHandler.Instance.OpenUI(window, window.transform.parent);
            search.SetTextWithoutNotify(words);
            works = false;
            Known.Look();
            if (!lookedForHider)
            {
                hides = Others.Find<Func<string, bool>>("RecipeHider.Plugin", "Hides");
                heart = Others.Find<Action<Transform, bool>>("ItemMarks.Plugin", "Heart");
                tracks = Others.Find<Func<string, bool>>("TrackAnything.Plugin", "Tracks");
                track = Others.Find<Action<string, string, Dictionary<int, int>, string, string, float, float>>("TrackAnything.Plugin", "Track");
                recount = Others.Find<Action>("RecipeHider.Plugin", "Recount");
            }
            lookedForHider = true;
            switches["Show hidden"].gameObject.SetActive(hides != null);
            if (recount != null) recount();
            Refill();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Close()
        {
            if (IsOpen) UIHandler.Instance.CloseExternalUI(window);
        }

        // The mod broke.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Drop()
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

        static void Build(CraftingTable table)
        {
            like = (CraftingUI)tableUi.GetValue(table);
            rowLike = (CraftingPanel)tablePanel.GetValue(table);
            Known.Ask(table);
            var from = ((GameObject)tableWindow.GetValue(table)).transform;
            // Where the game puts the window back on closing. Off with the window, not with the copy still in the works.
            var home = new GameObject(WindowName);
            home.transform.SetParent(UIHandler.Instance.transform, false);
            var copy = UnityEngine.Object.Instantiate(from.gameObject, home.transform);
            copy.SetActive(false);
            copy.name = WindowName;
            pane = Twin(like.craftingPane, from, copy.transform);
            search = Twin(like.sortByInput, from, copy.transform);
            var title = Twin(like.titleText, from, copy.transform);
            title.text = "All Recipes";
            var note = search.transform.parent.parent;
            var frame = note.parent;
            for (var i = 0; i < frame.childCount; i++)
            {
                var part = frame.GetChild(i);
                var exit = part.name.StartsWith("ExitButton", StringComparison.Ordinal);
                part.gameObject.SetActive(exit || part.name.StartsWith("Background", StringComparison.Ordinal) || part == note || Under(pane, part) || Under(title.transform, part));
                if (!exit) continue;
                // The copied one closes the table it came from.
                var button = part.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(() => Plugin.Try(Close));
            }
            for (var i = 0; i < note.childCount; i++) note.GetChild(i).gameObject.SetActive(Under(search.transform, note.GetChild(i)));
            search.onValueChanged = new SunHavenInputField.OnChangeEvent();
            search.onValueChanged.AddListener(words => refillAt = Time.unscaledTime + 0.2f);

            var words13 = like.sortUseNearbyChests.GetComponentsInChildren<TextMeshProUGUI>(true).First();
            switches = new Dictionary<string, Toggle>();
            Heading("Show", note, 120f, words13);
            Switch("Can make now", note, 100f, on => makeable = on);
            Switch("Tracked", note, 86f, on => tracked = on);
            Switch("Not eaten yet", note, 72f, on => uneaten = on);
            Switch("Show hidden", note, 58f, on => hidden = on);
            Heading("Kinds", note, 36f, words13);
            for (var i = 0; i < Listing.Kinds.Length; i++)
            {
                var kind = Listing.Kinds[i];
                Switch(kind, note, 15f - 14f * i, on => Plugin.Kinds[kind].Value = on).SetIsOnWithoutNotify(Plugin.Kinds[kind].Value);
            }
            // The strip under the list, empty in a station's window too.
            sortButton = Vanilla.Button("Sort", frame, middle, new Vector2(-76f, -174f), new Vector2(130f, 20f), rowLike.buyButtonTMP, 11f, () => Plugin.Try(() =>
            {
                Plugin.Sort.Value = (Sorting)(((int)Plugin.Sort.Value + 1) % 5);
                Refill();
            }));
            groupButton = Vanilla.Button("Group", frame, middle, new Vector2(38f, -174f), new Vector2(92f, 20f), rowLike.buyButtonTMP, 11f, () => Plugin.Try(() =>
            {
                Plugin.Group.Value = (Grouping)(((int)Plugin.Group.Value + 1) % 3);
                Refill();
            }));
            worksButton = Vanilla.Button("Works", frame, middle, new Vector2(146f, -174f), new Vector2(118f, 20f), rowLike.buyButtonTMP, 11f, () => Plugin.Try(() =>
            {
                works = !works;
                search.SetTextWithoutNotify("");
                Refill();
            }));
            window = copy;
        }

        static void Heading(string text, Transform note, float y, TMP_Text font)
        {
            var label = Vanilla.Label(text + " heading", note, middle, new Vector2(0f, y), new Vector2(140f, 20f), font, 16f);
            label.alignment = TextAlignmentOptions.Center;
            label.text = text;
        }

        static Toggle Switch(string name, Transform note, float y, Action<bool> change)
        {
            var toggle = Switches.Add(name, name, like.sortUseNearbyChests, note, 13f, on => Plugin.Try(() =>
            {
                change(on);
                Refill();
            }));
            toggle.GetComponent<RectTransform>().anchoredPosition = new Vector2(-49.5f, y);
            return switches[name] = toggle;
        }

        internal static void Tick()
        {
            if (!IsOpen) return;
            if (refillAt > 0f && Time.unscaledTime >= refillAt)
            {
                refillAt = 0f;
                // A search is for recipes.
                works = false;
                Refill();
            }
            if (Time.unscaledTime < countAt) return;
            var before = Signs();
            Count();
            if (works && Signs() != before) Fill();
            else if (works) Clocks();
        }

        static string Signs() { return string.Join(",", jobs.Select(j => j.Key + j.Amount).ToArray()); }

        static void Count()
        {
            countAt = Time.unscaledTime + 1f;
            jobs = Benches.Jobs();
            var done = jobs.Count(j => j.Done);
            Text(worksButton).text = works ? "Back to recipes" : done > 0 ? "<color=" + Vanilla.Green + ">Done: " + done + "</color>" + (jobs.Count > done ? ", making " + (jobs.Count - done) : "") : jobs.Count > 0 ? "Making " + jobs.Count : "Nothing in the works";
        }

        static void Clocks()
        {
            foreach (var clock in clocks)
            {
                var job = jobs.Find(j => j.Key == clock.Key.Key);
                if (job != null && clock.Value) clock.Value.text = Span.Text(job.Ready);
            }
        }

        static void Refill()
        {
            more.Clear();
            Fill();
            var scroll = pane.GetComponentInParent<ScrollRect>();
            if (scroll) scroll.verticalNormalizedPosition = 1f;
        }

        static bool Also(Craft craft)
        {
            if (tracked && !Player.Instance.QuestList.questLog.ContainsKey("TrackAnything recipe " + craft.Name)) return false;
            if (uneaten && !Recipes.Uneaten(craft.Output)) return false;
            // Search finds what is hidden, as in a station.
            return hides == null || hidden || search.text.Trim() != "" || !hides(craft.Name);
        }

        static void Fill()
        {
            for (var i = pane.childCount - 1; i >= 0; i--)
            {
                var old = pane.GetChild(i).gameObject;
                // Gone at the end of the frame, and out of the layout at once.
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }
            Text(sortButton).text = "Sort: " + new[] { "makeable first", "name", "price", "rarity", "game's order" }[(int)Plugin.Sort.Value];
            Text(groupButton).text = "Group: " + new[] { "kind", "station", "none" }[(int)Plugin.Group.Value];
            Count();
            clocks.Clear();
            if (works)
            {
                Works();
                return;
            }
            var any = false;
            foreach (var section in Listing.Of(Known.Crafts, search.text, k => Plugin.Kinds[k].Value, makeable, Also, Plugin.Sort.Value, Plugin.Group.Value))
            {
                any |= section.Crafts.Count > 0;
                var name = section.Name;
                var closed = name != "" && folded.Contains(name);
                if (name != "") Bar((closed ? "+ " : "- ") + name + " (" + section.Crafts.Count + ")", () =>
                {
                    if (!folded.Remove(name)) folded.Add(name);
                    Fill();
                });
                if (closed) continue;
                int extra;
                more.TryGetValue(name, out extra);
                // Only the first few of a section, so a long one doesn't bury the next.
                var room = extra + (name == "" ? Batch : StartOf);
                foreach (var craft in section.Crafts.Take(room)) Row(craft);
                if (section.Crafts.Count > room) Bar("Show more (" + (section.Crafts.Count - room) + ")", () =>
                {
                    more[name] = extra + Batch;
                    Fill();
                });
            }
            if (!any) Bar("Nothing here. Search finds every recipe you know.", () => { });
        }

        static TextMeshProUGUI Text(Transform button) { return button.Find("Label").GetComponent<TextMeshProUGUI>(); }

        static void Bar(string text, Action click)
        {
            var bar = Vanilla.Button("Bar", pane, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(340f, 20f), rowLike.buyButtonTMP, 13f, () => Plugin.Try(click));
            Text(bar).text = text;
        }

        // What waits to be taken first, then what is ready soonest.
        static void Works()
        {
            var done = jobs.Where(j => j.Done).ToList();
            if (jobs.Count == 0) Bar("Nothing in the works", () => { });
            if (done.Count > 1) Bar("Take all that is done", () => { foreach (var job in done) Take(job); });
            foreach (var job in jobs) Row(job);
        }

        static void Take(Job job)
        {
            Benches.Take(job, () => Plugin.Try(() =>
            {
                Known.Look();
                if (IsOpen) Fill();
            }));
        }

        static CraftingPanel Row(string name, int item, int amount, out Transform body)
        {
            var row = UnityEngine.Object.Instantiate(rowLike, pane);
            row.name = name;
            body = row.buyButton.transform.parent;
            row.outputTMP.text = Known.Name(item);
            Picture(row.outputImage, item, amount > 1 ? amount.ToString() : "", amount, false);
            return row;
        }

        static void Timer(CraftingPanel row, Transform body, bool on)
        {
            row.craftTimeTMP.gameObject.SetActive(on);
            var clock = body.Find("TimerImage");
            if (clock) clock.gameObject.SetActive(on);
        }

        static void Row(Job job)
        {
            Transform body;
            var row = Row(job.Key, job.Item, job.Amount, out body);
            foreach (var part in new Component[] { row.buyButton, row.buy5Button, row.buy20Button, row.input1Image, row.input2Image, row.input3Image }) part.gameObject.SetActive(false);
            var where = Vanilla.Label("Where", body, middle, new Vector2(18f, 0f), new Vector2(124f, 26f), row.buyButtonTMP, 11f);
            where.alignment = TextAlignmentOptions.Center;
            where.color = Color.white;
            where.text = job.Station + (job.Where == "" ? "" : "\n" + job.Where);
            Timer(row, body, !job.Done);
            if (job.Done) Text(Vanilla.Button("Take", body, middle, new Vector2(126f, 0f), new Vector2(60f, 20f), row.buyButtonTMP, 12f, () => Plugin.Try(() => Take(job)))).text = "Take";
            else
            {
                row.craftTimeTMP.text = Span.Text(job.Ready);
                clocks.Add(new KeyValuePair<Job, TextMeshProUGUI>(job, row.craftTimeTMP));
            }
        }

        static void Row(Craft craft)
        {
            Transform body;
            var row = Row(craft.Name, craft.Output, craft.Amount, out body);
            var buttons = new[] { row.buyButton, row.buy5Button, row.buy20Button };
            foreach (var button in buttons) button.gameObject.SetActive(false);
            Timer(row, body, false);
            if (heart != null) heart(row.outputImage.transform, Recipes.Uneaten(craft.Output));
            var inputs = new[] { row.input1Image, row.input2Image, row.input3Image };
            for (var i = 0; i < inputs.Length; i++)
            {
                if (i >= craft.Needs.Count)
                {
                    inputs[i].Initialize(new NormalItem(0));
                    inputs[i].SetAmount("", 1);
                    inputs[i].CanHover = false;
                    continue;
                }
                var takes = craft.Takes(craft.Needs[i]);
                var have = Known.Have(craft.Needs[i].Key);
                Picture(inputs[i], craft.Needs[i].Key, have.ToString("N0") + "/" + takes.ToString("N0"), takes, have < takes);
            }
            var station = Known.At(craft);
            // Under the name, where a station's own list has nothing.
            var where = Vanilla.Label("Where", body, middle, new Vector2(-88f, -18f), new Vector2(112f, 10f), row.buyButtonTMP, 9f);
            where.alignment = TextAlignmentOptions.MidlineLeft;
            where.color = Color.white;
            where.text = station.Name + (station.Reach == Reach.Here ? ", <color=" + Vanilla.Green + ">right here</color>"
                : station.Reach == Reach.Placed ? ", " + station.Farm.Name : station.Reach == Reach.Held ? ", not placed" : station.Reach == Reach.Seen ? ", elsewhere" : ", not made yet");
            if (craft.Cost != "")
            {
                var cost = Vanilla.Label("Cost", body, middle, new Vector2(125f, 19f), new Vector2(88f, 9f), row.buyButtonTMP, 9f);
                cost.alignment = TextAlignmentOptions.Center;
                cost.color = Color.white;
                cost.text = "and " + craft.Cost;
            }
            if (track != null) Track(craft, station, row, body);
            // Until a station to craft at turns up, the way to one.
            var go = Vanilla.Button("Go", body, middle, new Vector2(126f, 4f), new Vector2(88f, 20f), row.buyButtonTMP, 10f, () => Plugin.Try(() => Plugin.Go(craft)));
            Text(go).text = station.Reach == Reach.Unmade ? "How to make it" : station.Reach == Reach.Seen ? "Where?" : "Go there";
            Benches.Ask(craft, (table, recipe) =>
            {
                if (!row) return;
                go.gameObject.SetActive(false);
                Timer(row, body, true);
                row.craftTimeTMP.text = Span.Text(Benches.Minutes(table, recipe));
                var texts = new[] { row.buyButtonTMP, row.buy5ButtonTMP, row.buy20ButtonTMP };
                var amounts = new[] { 1, 5, 20 };
                for (var i = 0; i < buttons.Length; i++)
                {
                    var amount = amounts[i];
                    var can = table.CanCraft(recipe, amount);
                    buttons[i].gameObject.SetActive(true);
                    buttons[i].interactable = can;
                    // As a station shows them. Their own click belongs to the station the row was copied from.
                    texts[i].text = can ? "x <color=#FEE463>" + amount : "x " + amount;
                    texts[i].color = can ? Color.white : new Color(1f, 1f, 1f, 140f / 255f);
                    buttons[i].onClick = new Button.ButtonClickedEvent();
                    buttons[i].onClick.AddListener(() => Plugin.Try(() => Make(craft, amount)));
                }
            });
        }

        static void Make(Craft craft, int amount)
        {
            Benches.Make(craft, amount, bench =>
            {
                Plugin.Say("Crafting " + (amount * craft.Amount) + " " + Known.Name(craft.Output) + ": " + Recipes.Stations[bench.Id] + (bench.Where == "" ? "" : ", " + bench.Where));
                Known.Look();
                if (IsOpen) Fill();
            });
        }

        // Where a station's own list has it too.
        static void Track(Craft craft, Station station, CraftingPanel row, Transform body)
        {
            Transform button = null;
            button = Vanilla.Button("Track", body, middle, new Vector2(161f, -15f), new Vector2(26f, 14f), row.buyButtonTMP, 9f, () => Plugin.Try(() =>
            {
                var at = station.Table ? station.Table.transform.position : new Vector3(station.X, station.Y, 0f);
                var scene = station.Table ? ScenePortalManager.ActiveSceneName : station.Scene ?? "";
                track(craft.Name, Known.Name(craft.Output), craft.Needs.GroupBy(n => n.Key).ToDictionary(g => g.Key, g => g.Sum(craft.Takes)), station.Name, scene, at.x, at.y);
                Text(button).text = tracks(craft.Name) ? "Stop" : "Track";
            }));
            Text(button).text = tracks(craft.Name) ? "Stop" : "Track";
        }

        static void Picture(ItemImage image, int id, string text, int amount, bool lacking)
        {
            image.SetAmount(text, amount);
            image.SetDisabled(lacking);
            Database.GetData(id, (ItemData item) => Plugin.Try(() =>
            {
                if (!image) return;
                image.Initialize(item.GetItem());
                image.SetAmount(text, amount);
            }), () => { });
        }
    }
}
