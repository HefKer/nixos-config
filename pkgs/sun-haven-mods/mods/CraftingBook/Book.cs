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
using Button = UnityEngine.UI.Button;

namespace CraftingBook
{
    // The window: a copy of a station's own, with every known recipe in it.
    static class Book
    {
        internal const string WindowName = "CraftingBook";
        const int Batch = 30, StartOf = 5;
        static readonly Vector2 middle = Sheet.Middle;

        static Sheet sheet;
        static Transform sortButton, groupButton, worksButton;
        // Shows what the stations are making in place of the recipes.
        static bool works;
        // Shows what this recipe lacks in place of the list, for making it so many times.
        static Craft goal;
        static int times = 1;
        static Func<int, int, bool> fetch;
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
            sheet = new Sheet(WindowName, "All Recipes", Plugin.Try);
            refillAt = 0f;
            makeable = tracked = uneaten = hidden = lookedForHider = works = false;
            folded.Clear();
            goal = null;
            times = 1;
        }

        internal static bool IsOpen { get { return sheet != null && sheet.IsOpen; } }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Open(string words = "", bool making = false, string parts = null)
        {
            sheet.Open(Build, () => Show(words, making, parts));
        }

        static void Show(string words, bool making, string parts)
        {
            sheet.Search.SetTextWithoutNotify(words);
            works = making;
            Known.Look();
            goal = parts == null ? null : Known.Crafts.Find(c => c.Name == parts);
            times = 1;
            if (!lookedForHider)
            {
                hides = Others.Find<Func<string, bool>>("RecipeHider.Plugin", "Hides");
                heart = Others.Find<Action<Transform, bool>>("ItemMarks.Plugin", "Heart");
                tracks = Others.Find<Func<string, bool>>("TrackAnything.Plugin", "Tracks");
                track = Others.Find<Action<string, string, Dictionary<int, int>, string, string, float, float>>("TrackAnything.Plugin", "Track");
                fetch = Others.Find<Func<int, int, bool>>("QuestGuide.Plugin", "Fetch");
                recount = Others.Find<Action>("RecipeHider.Plugin", "Recount");
            }
            lookedForHider = true;
            sheet.Switches["Show hidden"].gameObject.SetActive(hides != null);
            if (recount != null) recount();
            Refill();
        }

        internal static void Close() { if (sheet != null) sheet.Close(); }

        // The mod broke.
        internal static void Drop() { if (sheet != null) sheet.Drop(); }

        static void Build(CraftingTable table)
        {
            Known.Ask(table);
            sheet.Search.onValueChanged.AddListener(words => refillAt = Time.unscaledTime + 0.2f);
            sheet.Heading("Show", 120f);
            Switch("Can make now", 100f, on => makeable = on);
            Switch("Tracked", 86f, on => tracked = on);
            Switch("Not eaten yet", 72f, on => uneaten = on);
            Switch("Show hidden", 58f, on => hidden = on);
            sheet.Heading("Kinds", 36f);
            for (var i = 0; i < Listing.Kinds.Length; i++)
            {
                var kind = Listing.Kinds[i];
                Switch(kind, 15f - 14f * i, on => Plugin.Kinds[kind].Value = on).SetIsOnWithoutNotify(Plugin.Kinds[kind].Value);
            }
            sortButton = sheet.Below("Sort", -76f, 130f, () =>
            {
                Plugin.Sort.Value = (Sorting)(((int)Plugin.Sort.Value + 1) % 5);
                Refill();
            });
            groupButton = sheet.Below("Group", 38f, 92f, () =>
            {
                if (goal != null)
                {
                    times = times == 1 ? 5 : times == 5 ? 20 : 1;
                    Fill();
                    return;
                }
                Plugin.Group.Value = (Grouping)(((int)Plugin.Group.Value + 1) % 3);
                Refill();
            });
            worksButton = sheet.Below("Works", 146f, 118f, () =>
            {
                if (goal != null)
                {
                    // Back to the list as it was.
                    goal = null;
                    Fill();
                    sheet.ToTop();
                    return;
                }
                works = !works;
                sheet.Search.SetTextWithoutNotify("");
                Refill();
            });
        }

        static Toggle Switch(string name, float y, Action<bool> change)
        {
            return sheet.Switch(name, y, on =>
            {
                change(on);
                Refill();
            });
        }

        internal static void Tick()
        {
            if (!IsOpen) return;
            if (refillAt > 0f && Time.unscaledTime >= refillAt)
            {
                refillAt = 0f;
                // A search is for recipes.
                works = false;
                goal = null;
                Refill();
            }
            if (Time.unscaledTime < countAt) return;
            var before = Signs();
            Count();
            if (!works && goal == null) return;
            if (Signs() == before) Clocks();
            else
            {
                Known.Look();
                Fill();
            }
        }

        static string Signs() { return string.Join(",", jobs.Select(j => j.Key + j.Amount).ToArray()); }

        static void Count()
        {
            countAt = Time.unscaledTime + 1f;
            jobs = Benches.Jobs();
            var done = jobs.Count(j => j.Done);
            Text(worksButton).text = works || goal != null ? "Back to recipes" : done > 0 ? "<color=" + Vanilla.Green + ">Done: " + done + "</color>" + (jobs.Count > done ? ", making " + (jobs.Count - done) : "") : jobs.Count > 0 ? "Making " + jobs.Count : "Nothing in the works";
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
            sheet.ToTop();
        }

        static bool Also(Craft craft)
        {
            if (tracked && !Player.Instance.QuestList.questLog.ContainsKey("TrackAnything recipe " + craft.Name)) return false;
            if (uneaten && !Recipes.Uneaten(craft.Output)) return false;
            // Search finds what is hidden, as in a station.
            return hides == null || hidden || sheet.Search.text.Trim() != "" || !hides(craft.Name);
        }

        static void Fill()
        {
            sheet.Clear();
            Text(sortButton).text = "Sort: " + new[] { "makeable first", "name", "price", "rarity", "game's order" }[(int)Plugin.Sort.Value];
            sortButton.gameObject.SetActive(goal == null);
            Text(groupButton).text = goal != null ? "Crafts: " + times : "Group: " + new[] { "kind", "station", "none" }[(int)Plugin.Group.Value];
            Count();
            clocks.Clear();
            if (goal != null)
            {
                Parts();
                return;
            }
            if (works)
            {
                Works();
                return;
            }
            var any = false;
            foreach (var section in Listing.Of(Known.Crafts, sheet.Search.text, k => Plugin.Kinds[k].Value, makeable, Also, Plugin.Sort.Value, Plugin.Group.Value))
            {
                any |= section.Crafts.Count > 0;
                var name = section.Name;
                var closed = name != "" && folded.Contains(name);
                if (name != "") sheet.Bar((closed ? "+ " : "- ") + name + " (" + section.Crafts.Count + ")", () =>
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
                if (section.Crafts.Count > room) sheet.More(section.Crafts.Count - room, () =>
                {
                    more[name] = extra + Batch;
                    Fill();
                });
            }
            if (!any) sheet.Say("Nothing here. Search finds every recipe you know.");
        }

        static TextMeshProUGUI Text(Transform button) { return Sheet.Text(button); }

        // What waits to be taken first, then what is ready soonest.
        static void Works()
        {
            var done = jobs.Where(j => j.Done).ToList();
            if (jobs.Count == 0) sheet.Say("Nothing in the works");
            if (done.Count > 1) sheet.All("Take all that is done", () => { foreach (var job in done) Take(job); });
            foreach (var job in jobs) Row(job);
            var ideas = Suggest.All();
            if (ideas.Count > 0) sheet.Bar("Stations with time to spare could make (" + ideas.Count + ")");
            if (ideas.Count > 1) sheet.All("Make all of it", Plugin.MakeIdeas);
            foreach (var idea in ideas) Row(idea.Craft, idea.Times);
        }

        // The goal, what is on its way to it, what to make first and what to gather.
        static void Parts()
        {
            var steps = new Steps(goal, times, jobs);
            Row(goal, times);
            var soon = jobs.Where(j => steps.Coming.Contains(j.Item)).ToList();
            if (soon.Count > 0) sheet.Bar("On its way (" + soon.Count + ")");
            foreach (var job in soon) Row(job);
            if (steps.Make.Count > 0) sheet.Bar("To make first (" + steps.Make.Count + ")");
            var can = steps.Make.Where(s => s.Can > 0).ToList();
            if (can.Count > 1) sheet.All("Make all that can be made now", () => { foreach (var step in can) Make(step.Craft, step.Can); });
            foreach (var step in steps.Make) Row(step.Craft, step.Times);
            if (steps.Gather.Count > 0) sheet.Bar("To gather (" + steps.Gather.Count + ")");
            foreach (var want in steps.Gather) Row(want);
            if (soon.Count + steps.Make.Count + steps.Gather.Count == 0) sheet.Say("You have everything it takes");
        }

        static void Row(Want want)
        {
            Transform body;
            var row = Row("Gather " + want.Item, want.Item, 1, out body);
            Sheet.Plain(row, body);
            var more = want.Needs - want.Have;
            var what = Vanilla.Label("Where", body, middle, new Vector2(18f, 0f), new Vector2(124f, 26f), row.buyButtonTMP, 11f);
            what.alignment = TextAlignmentOptions.Center;
            what.color = Color.white;
            what.text = "You have " + want.Have.ToString("N0") + " of " + want.Needs.ToString("N0") + "\nfor " + (want.For.Count > 2 ? want.For.Count + " things here" : string.Join(" and ", want.For.ToArray()));
            Vanilla.Cut(what, 3);
            // Money comes from everywhere.
            if (fetch == null || want.Item >= 60000 && want.Item <= 60002) return;
            Text(Vanilla.Button("Guide", body, middle, new Vector2(126f, 0f), new Vector2(60f, 20f), row.buyButtonTMP, 11f, () => Plugin.Try(() =>
            {
                // Its card only shows once the window is gone.
                if (fetch(want.Item, more)) UIHandler.Instance.CloseExternalUI();
                else Plugin.Say("No place known for " + Known.Name(want.Item));
            }), true)).text = "Guide me";
        }

        static void ShowParts(Craft craft)
        {
            goal = craft;
            times = 1;
            Fill();
            sheet.ToTop();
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
            var row = sheet.Row(name, out body);
            row.outputTMP.text = Known.Name(item);
            sheet.Picture(row.outputImage, item, amount > 1 ? amount.ToString() : "", amount, false);
            return row;
        }

        static void Row(Job job)
        {
            Transform body;
            var row = Row(job.Key, job.Item, job.Amount, out body);
            Sheet.Plain(row, body);
            var where = Vanilla.Label("Where", body, middle, new Vector2(18f, 0f), new Vector2(124f, 26f), row.buyButtonTMP, 11f);
            where.alignment = TextAlignmentOptions.Center;
            where.color = Color.white;
            where.text = job.Station + (job.Where == "" ? "" : "\n" + job.Where);
            Sheet.Timer(row, body, !job.Done);
            if (job.Done) Text(Vanilla.Button("Take", body, middle, new Vector2(126f, 0f), new Vector2(60f, 20f), row.buyButtonTMP, 12f, () => Plugin.Try(() => Take(job)))).text = "Take";
            else
            {
                row.craftTimeTMP.text = Span.Text(job.Ready);
                clocks.Add(new KeyValuePair<Job, TextMeshProUGUI>(job, row.craftTimeTMP));
            }
        }

        // With `whole` above zero for that many at once, and a single button for them.
        static void Row(Craft craft, int whole = 0)
        {
            Transform body;
            var row = Row(craft.Name, craft.Output, craft.Amount * Math.Max(1, whole), out body);
            var buttons = new[] { row.buyButton, row.buy5Button, row.buy20Button };
            foreach (var button in buttons) button.gameObject.SetActive(false);
            Sheet.Timer(row, body, false);
            if (heart != null) heart(row.outputImage.transform, Recipes.Bites(craft.Output) > 0);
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
                var takes = craft.Takes(craft.Needs[i]) * Math.Max(1, whole);
                var have = Known.Have(craft.Needs[i].Key);
                sheet.Picture(inputs[i], craft.Needs[i].Key, have.ToString("N0") + "/" + takes.ToString("N0"), takes, have < takes);
                if (whole == 0) inputs[i].onPointerDown = () => Plugin.Try(() => ShowParts(craft));
            }
            var station = Known.At(craft);
            // Under the name, where a station's own list has nothing.
            var where = Vanilla.Label("Where", body, middle, new Vector2(-88f, -18f), new Vector2(112f, 10f), row.buyButtonTMP, 9f);
            where.alignment = TextAlignmentOptions.MidlineLeft;
            where.color = Color.white;
            where.text = station.Name + (station.Reach == Reach.Here ? ", <color=" + Vanilla.Green + ">right here</color>"
                : station.Reach == Reach.Placed ? ", " + station.Farm.Name : station.Reach == Reach.Held ? ", not placed" : station.Reach == Reach.Seen ? ", elsewhere" : ", not made yet");
            var closed = Gates.Closed(craft.Output) - Known.Have(craft.Output);
            if (closed > 0) where.text = "<color=#FFD666>" + closed + " more</color> open " + Gates.Floors(craft.Output);
            if (craft.Cost != "")
            {
                var cost = Vanilla.Label("Cost", body, middle, new Vector2(125f, 19f), new Vector2(88f, 9f), row.buyButtonTMP, 9f);
                cost.alignment = TextAlignmentOptions.Center;
                cost.color = Color.white;
                cost.text = "and " + craft.Cost;
            }
            if (track != null) Track(craft, station, row, body);
            // Until a station to craft at turns up, the way to one.
            var go = Vanilla.Button("Go", body, middle, new Vector2(126f, 4f), new Vector2(88f, 20f), row.buyButtonTMP, 10f, () => Plugin.Try(() => Plugin.Go(craft)), true);
            Text(go).text = station.Reach == Reach.Unmade ? "How to make it" : station.Reach == Reach.Seen ? "Where?" : "Go there";
            Benches.Ask(craft, (table, recipe) =>
            {
                if (!row) return;
                go.gameObject.SetActive(false);
                Sheet.Timer(row, body, true);
                row.craftTimeTMP.text = Span.Text(Benches.Minutes(table, recipe) * Math.Max(1, whole));
                if (whole > 0)
                {
                    // As many as there is enough for, when not all.
                    var most = craft.Needs.Count == 0 ? whole : Math.Min(whole, craft.Needs.Min(n => craft.Takes(n) > 0 ? Known.Have(n.Key) / craft.Takes(n) : whole));
                    while (most > 0 && !table.CanCraft(recipe, most)) most--;
                    Wide("Make", body, row, most == whole ? "Make " + whole * craft.Amount : most > 0 ? "Make " + most * craft.Amount + " of " + whole * craft.Amount : "Parts missing", () => Make(craft, most)).interactable = most > 0;
                    return;
                }
                if (!table.CanCraft(recipe, 1) && Steps.Any(craft))
                {
                    Wide("Parts", body, row, "Make the parts", () => ShowParts(craft), true);
                    return;
                }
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

        static Button Wide(string name, Transform body, CraftingPanel row, string text, Action click, bool quiet = false)
        {
            var button = Vanilla.Button(name, body, middle, new Vector2(126f, 4f), new Vector2(88f, 20f), row.buyButtonTMP, 10f, () => Plugin.Try(click), quiet);
            Text(button).text = text;
            return button.GetComponent<Button>();
        }

        internal static void Make(Craft craft, int amount)
        {
            Benches.Make(craft, amount, bench =>
            {
                Plugin.Say("Crafting " + (amount * craft.Amount) + " " + Known.Name(craft.Output) + ": " + Recipes.Stations[bench.Id] + (bench.Where == "" ? "" : ", " + bench.Where));
                Known.Look();
                Suggest.Forget();
                // What is being made isn't offered again, nor what it beats.
                if (recount != null) recount();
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
            }), true);
            Text(button).text = tracks(craft.Name) ? "Stop" : "Track";
        }
    }
}
