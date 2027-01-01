using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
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
        const string Growing = "days a crop takes";
        const string Sorting = "sorting the quests";
        const string Idle = "hiding quests that only need waiting";
        // With this many days left or fewer, a quest goes before the main story.
        const int Soon = 3;
        // Track Anything's repairs and recipes.
        const string Tracked = "TrackAnything ";
        static readonly Color green = new Color(0x92 / 255f, 1f, 0x86 / 255f);

        static Parts parts;
        static ConfigEntry<bool> sort, hide;
        // The list's own colours, from a quest not yet painted.
        static Color nameColor, countColor;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            parts.Start(Overview, () => new Harmony(Id).Patch(
                Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")),
                postfix: Parts.Patch(typeof(Plugin), "AfterLogUpdate")));
            sort = Config.Bind("Quests", "Sort", true, "In the quest list and at the side of the screen: ready quests first, then those with 3 days left or fewer, then the game's own order, with tracked repairs and recipes last.");
            parts.Start(Sorting, () => new Harmony(Id).Patch(
                Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "SetSiblingIndexesForQuestsPanel")),
                prefix: Parts.Patch(typeof(Plugin), "BeforePlacing")));
            hide = Config.Bind("Quests", "Hide what only needs waiting", true, "A quest leaves the side of the screen while all it still wants is growing or being made, and is back once there is something to do. The quest list keeps it.");
            parts.Start(Idle, () =>
            {
                Waiting.Start();
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "SetSiblingIndexesForQuestsPanel")), prefix: Parts.Patch(typeof(Plugin), "BeforeCards"));
            });
            parts.Start(Growing, () =>
            {
                Crops.Start();
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(ItemCollectionQuestRequirement), "CheckForCompletion")), postfix: Parts.Patch(typeof(Plugin), "AfterItems"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Overview) + ", " + parts.State(Growing) + ", " + parts.State(Sorting, sort.Value) + ", " + parts.State(Idle, hide.Value));
        }

        void Update() { parts.Tell(); }

        // The text the game just wrote is copied to the side of the screen too.
        static void AfterItems(ItemCollectionQuestRequirement __instance, Quest quest, TextMeshProUGUI questProgressTMP)
        {
            if (parts.Off(Growing) || !questProgressTMP) return;
            try { AddDays(__instance, quest, questProgressTMP); }
            catch (Exception e) { parts.TurnOff(Growing, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AddDays(ItemCollectionQuestRequirement wants, Quest quest, TextMeshProUGUI text)
        {
            var asset = quest.questAsset;
            var lines = Crops.Lines(wants, asset.daysToDo > 0 ? asset.daysToDo - (int)quest.GetProgress("Days") : (int?)null);
            if (lines != "") text.text += lines;
        }

        // Both lists are laid out from this order right after.
        static void BeforePlacing(QuestList __instance)
        {
            if (parts.Off(Sorting) || !sort.Value) return;
            try { Sort(__instance.quests); }
            catch (Exception e) { parts.TurnOff(Sorting, e); }
        }

        // The side of the screen is laid out from the cards in sight right after.
        static void BeforeCards(QuestList __instance)
        {
            if (parts.Off(Idle) || !Player.Instance) return;
            try { Waiting.Hide(__instance, hide.Value); }
            catch (Exception e) { parts.TurnOff(Idle, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Sort(List<QuestBundle> quests)
        {
            var sorted = quests.OrderBy(Place).ToList();
            quests.Clear();
            quests.AddRange(sorted);
        }

        static int Place(QuestBundle bundle)
        {
            if (bundle.complete) return -1;
            var asset = bundle.quest.questAsset;
            var left = asset.daysToDo - (int)bundle.quest.GetProgress("Days");
            if (asset.daysToDo > 0 && left <= Soon) return Math.Max(0, left);
            return bundle.quest.name.StartsWith(Tracked, StringComparison.Ordinal) ? Soon + 2 : Soon + 1;
        }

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
            Vanilla.Cut(text);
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
