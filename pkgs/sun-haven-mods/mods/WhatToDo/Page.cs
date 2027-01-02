using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Shared;
using TMPro;
using UnityEngine;
using Wish;

namespace WhatToDo
{
    // The window: a section for each kind of thing to do, a row for each thing.
    static class Page
    {
        internal const string WindowName = "WhatToDo";
        const int StartOf = 6, Batch = 30;
        const string Nothing = "Nothing left to do. Go explore, or call it a day.";
        const float LookEvery = 3f, Soon = 0.4f;

        static Sheet sheet;
        static readonly HashSet<string> folded = new HashSet<string>();
        // How many more than the first few each section shows.
        static readonly Dictionary<string, int> more = new Dictionary<string, int>();
        static List<Task> tasks = new List<Task>();
        static HashSet<string> chosen = new HashSet<string>();
        static TextMeshProUGUI summary;
        static string shown;
        static float lookAt;
        static bool looked;
        static Func<string, string, string, string, float, float, bool> lead;
        static Func<string, bool> guide;
        static Func<string> leading;

        internal static void Start()
        {
            sheet = new Sheet(WindowName, "What To Do", Plugin.Try);
            folded.Clear();
            folded.Add(Tasks.Ignored);
            more.Clear();
            looked = false;
        }

        internal static void Open()
        {
            sheet.Open(Build, () =>
            {
                if (!looked)
                {
                    lead = Others.Find<Func<string, string, string, string, float, float, bool>>("QuestGuide.Plugin", "Lead");
                    guide = Others.Find<Func<string, bool>>("QuestGuide.Plugin", "Guide");
                    leading = Others.Find<Func<string>>("QuestGuide.Plugin", "Leading");
                }
                looked = true;
                more.Clear();
                Fill();
                sheet.ToTop();
            });
        }

        internal static void Close() { if (sheet != null) sheet.Close(); }
        internal static void Drop() { if (sheet != null) sheet.Drop(); }

        // From the first switch to the last, which the panel ends below.
        const float SwitchesHigh = 210f;

        static void Build(CraftingTable table)
        {
            // Nothing to search for here.
            sheet.Search.transform.parent.gameObject.SetActive(false);
            summary = Vanilla.Label("Summary", sheet.Frame, Sheet.Middle, new Vector2(32f, 183f), new Vector2(340f, 20f), sheet.RowLike.outputTMP, 14f);
            summary.alignment = TextAlignmentOptions.Center;
            summary.color = Color.white;
            sheet.Heading("Show", 120f);
            for (var i = 0; i < Tasks.Sections.Length; i++)
            {
                var section = Tasks.Sections[i];
                sheet.Switch(section, 100f - SwitchesHigh * i / (Tasks.Sections.Length - 1), on =>
                {
                    Plugin.Sections[section].Value = on;
                    Fill();
                }).SetIsOnWithoutNotify(Plugin.Sections[section].Value);
            }
        }

        // What gets done while it is open leaves the list.
        internal static void Tick()
        {
            if (sheet == null || !sheet.IsOpen || Time.unscaledTime < lookAt) return;
            Look();
            if (Signs() != shown) Show();
        }

        static void Look()
        {
            lookAt = Time.unscaledTime + LookEvery;
            tasks = Tasks.All();
            chosen = Tasks.Chosen();
        }

        static string Signs() { return string.Join("\n", tasks.Select(t => t.Section + t.Title + t.Detail + Added(t)).ToArray()); }

        static void Fill()
        {
            Look();
            Show();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Show()
        {
            shown = Signs();
            sheet.Clear();
            var added = tasks.Count(Added);
            var count = tasks.Count(ToDo);
            summary.text = count + (count == 1 ? " thing" : " things") + " to do" + (added == 0 ? "" : ", " + added + " in your quests");
            var any = false;
            foreach (var section in Tasks.Sections.Concat(new[] { Tasks.Ignored }))
            {
                var some = tasks.Where(t => t.Section == section).ToList();
                var last = section == Tasks.Ignored;
                if (section == Tasks.Money && !any) sheet.Say(Nothing);
                if (some.Count == 0 || !last && !Plugin.Sections[section].Value) continue;
                any |= section != Tasks.Money;
                var name = section;
                var closed = folded.Contains(name);
                var bar = sheet.Bar((closed ? "+ " : "- ") + name + " (" + some.Count + ")", () =>
                {
                    if (!folded.Remove(name)) folded.Add(name);
                    Show();
                });
                if (closed) continue;
                int extra;
                more.TryGetValue(name, out extra);
                var visible = some.Take(StartOf + extra).ToList();
                // Those in sight, so nothing unseen ends up among the quests.
                var open = visible.Where(t => t.Toggle != null && !Added(t)).ToList();
                if (open.Count > 1) Button("AddAll", bar, 138f, "Add all", () =>
                {
                    foreach (var task in open) task.Toggle();
                    Fill();
                }, 14f);
                if (section == Tasks.Idle && some.Count > 1 && Tasks.MakeAll != null) Button("MakeAll", bar, 138f, "Make all", () =>
                {
                    Tasks.MakeAll();
                    if (sheet.IsOpen) Fill();
                }, 14f);
                foreach (var task in visible) Row(task);
                if (some.Count > visible.Count) sheet.More(some.Count - visible.Count, () =>
                {
                    more[name] = extra + Batch;
                    Show();
                });
            }
        }

        static bool ToDo(Task task) { return task.Section != Tasks.Ignored && task.Section != Tasks.Money && Plugin.Sections[task.Section].Value; }

        static bool Added(Task task) { return task.Id != null && chosen.Contains(task.Id); }

        static void Row(Task task)
        {
            Transform body;
            var row = sheet.Row(task.Title, out body);
            Sheet.Plain(row, body);
            row.outputTMP.gameObject.SetActive(false);
            if (task.Item > 0) sheet.Picture(row.outputImage, task.Item, "", 1, false);
            else row.outputImage.gameObject.SetActive(false);
            var guided = task.HasPlace && (task.Quest == null ? lead != null : guide != null);
            // Up to three buttons from the right, and the text has what they leave.
            var x = 148f;
            var width = 300f - 45f * new[] { task.Toggle != null, task.Act != null, guided, task.Ignore != null }.Count(b => b);
            // A recipe's name in its own look, and below it plain ink.
            var hinted = task.Detail.IndexOf('\n') >= 0;
            var title = Text("Title", body, hinted ? 17f : 13f, 15f, width, row.outputTMP, task.Title, 1);
            title.color = Color.white;
            var detail = Text("Detail", body, hinted ? -6f : -5f, hinted ? 10f : 12f, width, row.buyButtonTMP, task.Detail, hinted ? 3 : 2);
            detail.color = Vanilla.Ink;
            if (task.Toggle != null)
            {
                Button("Add", body, x, Added(task) ? "Remove" : "Add", () =>
                {
                    task.Toggle();
                    Fill();
                });
                x -= 45f;
            }
            if (task.Act != null)
            {
                Button("Do", body, x, task.Do, () =>
                {
                    task.Act();
                    if (!sheet.IsOpen) return;
                    Fill();
                    // A quest accepted may be handed in a moment later.
                    lookAt = Time.unscaledTime + Soon;
                }, 18f, false);
                x -= 45f;
            }
            if (guided) Button("Guide", body, x, leading != null && task.Quest == null && leading() == task.Heading ? "Stop" : "Guide me", () => Guide(task));
            if (guided) x -= 45f;
            if (task.Ignore != null) Button("Ignore", body, x, "Ignore", () =>
            {
                task.Ignore();
                Fill();
            });
        }

        static TextMeshProUGUI Text(string name, Transform body, float y, float size, float width, TMP_Text like, string text, int lines)
        {
            var label = Vanilla.Label(name, body, Sheet.Middle, new Vector2(-134f + width / 2f, y), new Vector2(width, 16f), like, size);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Vanilla.Cut(label, lines);
            label.text = text;
            return label;
        }

        static void Button(string name, Transform body, float x, string text, Action click, float height = 18f, bool quiet = true)
        {
            Sheet.Text(Vanilla.Button(name, body, Sheet.Middle, new Vector2(x, 0f), new Vector2(43f, height), sheet.RowLike.buyButtonTMP, 10f, () => Plugin.Try(click), quiet)).text = text;
        }

        static void Guide(Task task)
        {
            var shows = task.Quest != null ? guide(task.Quest) : lead(task.Heading, task.Detail, task.Npc, task.Scene, task.X, task.Y);
            if (shows) Close();
            else Plugin.Say(task.Quest != null ? "No place to point at for this quest" : "Track a quest first, so the guide has a place on the screen");
        }
    }
}
