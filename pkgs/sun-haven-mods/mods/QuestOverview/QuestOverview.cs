using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using Shared;
using TMPro;
using UnityEngine;
using Wish;

namespace QuestOverview
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.questoverview";
        public const string Name = "Quest Overview";
        public const string LineName = "QuestOverview";

        const string Overview = "the quest list's overview";
        static readonly Color green = new Color(0x92 / 255f, 1f, 0x86 / 255f);

        static Parts parts;
        // The list's own colours, from a quest not yet painted.
        static Color nameColor, countColor;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            parts.Start(Overview, () => new Harmony(Id).Patch(
                Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")),
                postfix: Parts.Patch(typeof(Plugin), "AfterLogUpdate")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Overview));
        }

        void Update() { parts.Tell(); }

        // The game refreshes its quest log here twice a second or so.
        static void AfterLogUpdate(QuestList __instance)
        {
            if (parts.Off(Overview)) return;
            try { Show(__instance); }
            catch (Exception e) { parts.TurnOff(Overview, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Show(QuestList log)
        {
            foreach (var bundle in log.quests)
            {
                var row = bundle.questNavigation;
                if (!row || !bundle.questPanel) continue;
                var line = row.transform.Find(LineName) ?? AddLine(row);
                row.questName.color = bundle.complete ? green : nameColor;
                row.questCompletionCount.color = bundle.complete ? green : countColor;
                var text = line.GetComponent<TextMeshProUGUI>();
                text.color = bundle.complete ? green : nameColor;
                text.text = Summary(bundle.questPanel.questProgress.text, bundle.complete);
            }
        }

        // A second line under the quest's name, which moves up for it.
        static Transform AddLine(QuestNavigation row)
        {
            nameColor = row.questName.color;
            countColor = row.questCompletionCount.color;
            var above = row.questName.GetComponent<RectTransform>();
            var at = above.anchoredPosition;
            var text = Vanilla.Label(LineName, row.transform, above.anchorMin, new Vector2(at.x, at.y - 5.5f), new Vector2(above.sizeDelta.x, 14f), row.questName, 8f);
            var rect = text.GetComponent<RectTransform>();
            rect.anchorMax = above.anchorMax;
            text.alignment = TextAlignmentOptions.Center;
            text.overflowMode = TextOverflowModes.Ellipsis;
            above.anchoredPosition = new Vector2(at.x, at.y + 4.5f);
            return text.transform;
        }

        // From the quest's to-do column: what is still missing, or once all is there, where to go with it.
        public static string Summary(string toDo, bool complete)
        {
            var lines = (toDo ?? "").Split('\n').Where(l => Plain(l) != "").ToList();
            if (lines.Count == 0) return "";
            if (complete) return Plain(lines[lines.Count - 1]);
            return string.Join(", ", lines.Where(l => l.IndexOf(Vanilla.Green, StringComparison.OrdinalIgnoreCase) < 0).Select(Plain).ToArray());
        }

        static string Plain(string line) { return Regex.Replace(line, "<[^>]*>", "").Trim(' ', '-', '\r'); }
    }
}
