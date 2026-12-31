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
        const float LookEvery = 3f;

        static Sheet sheet;
        static readonly HashSet<string> folded = new HashSet<string>();
        // How many more than the first few each section shows.
        static readonly Dictionary<string, int> more = new Dictionary<string, int>();
        static List<Task> tasks = new List<Task>();
        static HashSet<string> chosen = new HashSet<string>();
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

        static void Build(CraftingTable table)
        {
            // Nothing to search for here.
            sheet.Search.gameObject.SetActive(false);
            sheet.Heading("Show", 120f);
            for (var i = 0; i < Tasks.Sections.Length; i++)
            {
                var section = Tasks.Sections[i];
                sheet.Switch(section, 98f - 16f * i, on =>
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

        static string Signs() { return string.Join("\n", tasks.Select(t => t.Section + t.Title + t.Detail + (t.Id != null && chosen.Contains(t.Id))).ToArray()); }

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
            var any = false;
            foreach (var section in Tasks.Sections)
            {
                var some = tasks.Where(t => t.Section == section).ToList();
                if (some.Count == 0 || !Plugin.Sections[section].Value) continue;
                any = true;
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
                var open = visible.Where(t => t.Toggle != null && !chosen.Contains(t.Id)).ToList();
                if (open.Count > 1) Button("AddAll", bar, 138f, "Add all", () =>
                {
                    foreach (var task in open) task.Toggle();
                    Fill();
                }, 14f);
                foreach (var task in visible) Row(task);
                if (some.Count > visible.Count) sheet.Bar("Show more (" + (some.Count - visible.Count) + ")", () =>
                {
                    more[name] = extra + Batch;
                    Show();
                });
            }
            if (!any) sheet.Bar("Nothing left to do. Go explore, or call it a day.", () => { });
        }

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
            var x = 146f;
            var width = 300f - 52f * new[] { task.Toggle != null, task.Act != null, guided }.Count(b => b);
            Text("Title", body, row, 8f, 13f, width, task.Title).color = Color.white;
            Text("Detail", body, row, -8f, 11f, width, task.Detail);
            if (task.Toggle != null)
            {
                Button("Add", body, x, chosen.Contains(task.Id) ? "Remove" : "Add", () =>
                {
                    task.Toggle();
                    Fill();
                });
                x -= 52f;
            }
            if (task.Act != null)
            {
                Button("Do", body, x, task.Do, () =>
                {
                    task.Act();
                    if (sheet.IsOpen) Fill();
                });
                x -= 52f;
            }
            if (guided) Button("Guide", body, x, leading != null && task.Quest == null && leading() == task.Title ? "Stop" : "Guide me", () => Guide(task));
        }

        static TextMeshProUGUI Text(string name, Transform body, CraftingPanel row, float y, float size, float width, string text)
        {
            var label = Vanilla.Label(name, body, Sheet.Middle, new Vector2(-134f + width / 2f, y), new Vector2(width, 16f), row.outputTMP, size);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.text = text;
            return label;
        }

        static void Button(string name, Transform body, float x, string text, Action click, float height = 18f)
        {
            Sheet.Text(Vanilla.Button(name, body, Sheet.Middle, new Vector2(x, 0f), new Vector2(50f, height), sheet.RowLike.buyButtonTMP, 10f, () => Plugin.Try(click))).text = text;
        }

        static void Guide(Task task)
        {
            var shows = task.Quest != null ? guide(task.Quest) : lead(task.Title, task.Detail, task.Npc, task.Scene, task.X, task.Y);
            if (shows) Close();
            else Plugin.Say(task.Quest != null ? "No place to point at for this quest" : "Track a quest first, so the guide has a place on the screen");
        }
    }
}
