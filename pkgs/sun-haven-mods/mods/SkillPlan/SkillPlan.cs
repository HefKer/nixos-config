using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Wish;

namespace SkillPlan
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.skillplan";
        public const string Name = "Skill Plan";
        public const string BadgeName = "SkillPlanBadge";

        // It spends the save's skill points, so it stands or falls as a whole.
        const string Whole = "reserving skill points";
        const string Gold = "#F8F377";

        // A rank of a skill, by the game's own name for it.
        class Point { internal string Node; internal int Rank; }

        static Parts parts;
        static FieldInfo counted;
        static MethodInfo unlocked;
        static List<Point> plan;
        static string planOf;
        static Skills shown;
        static Dictionary<string, SkillNode> nodes;
        static bool changed;
        // While a reserved point is being spent.
        static bool spending;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            plan = null;
            planOf = null;
            shown = null;
            changed = spending = false;
            parts.Start(Whole, () =>
            {
                counted = Parts.Need(AccessTools.DeclaredField(typeof(Skills), "updatedOnce"));
                unlocked = Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(SkillNode), "Available"));
                var harmony = new Harmony(Id);
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(SkillNode), "OnSubmit")), Parts.Patch(typeof(Plugin), "BeforeClick"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(SkillNode), "UpdateToolTip")), Parts.Patch(typeof(Plugin), "BeforeToolTip"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(SkillNode), "SkillDescription")), postfix: Parts.Patch(typeof(Plugin), "AfterDescription"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Skills), "LateUpdate")), postfix: Parts.Patch(typeof(Plugin), "AfterCount"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Whole));
        }

        void Update() { parts.Tell(); }

        static void Try(Action action)
        {
            if (parts.Off(Whole)) return;
            try { action(); }
            catch (Exception e) { parts.TurnOff(Whole, e); }
        }

        // In the order they were reserved.
        static List<Point> Plan
        {
            get
            {
                var file = Parts.Beside("SkillPlan");
                if (plan != null && file == planOf) return plan;
                planOf = file;
                plan = new List<Point>();
                foreach (var words in (File.Exists(file) ? File.ReadAllLines(file) : new string[0]).Select(l => l.Split(' ')))
                {
                    int rank;
                    if (words.Length == 2 && int.TryParse(words[1], out rank)) plan.Add(new Point { Node = words[0], Rank = rank });
                }
                changed = true;
                return plan;
            }
        }

        static void Keep()
        {
            changed = true;
            Directory.CreateDirectory(Path.GetDirectoryName(planOf));
            File.WriteAllLines(planOf, plan.Select(p => p.Node + " " + p.Rank).ToArray());
        }

        static bool Spendable(SkillNode node)
        {
            return node.NodeAmount < node.nodePoints && Skills.skillPointsUsed.ContainsKey(node.profession) && Skills.AvailableSkillPoint(node.profession) && (bool)unlocked.Invoke(node, null);
        }

        // A click that can't spend a point reserves one. What can be bought now is left to the game.
        static bool BeforeClick(SkillNode __instance, BaseEventData eventData)
        {
            var vanilla = true;
            if (!spending) Try(() => vanilla = Click(__instance, eventData as PointerEventData));
            return vanilla;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Click(SkillNode node, PointerEventData mouse)
        {
            var own = Plan.Where(p => p.Node == node.nodeName).ToList();
            if (mouse != null && mouse.button == PointerEventData.InputButton.Right && own.Count > 0)
            {
                plan.Remove(own.Last());
                Keep();
                return false;
            }
            if (Spendable(node) || node.NodeAmount >= node.nodePoints) return true;
            if (node.NodeAmount + own.Count < node.nodePoints) plan.Add(new Point { Node = node.nodeName, Rank = node.NodeAmount + own.Count + 1 });
            // A controller has no right click: once all of it is reserved, the next press lets go.
            else plan.RemoveAll(p => p.Node == node.nodeName);
            Keep();
            return true;
        }

        static bool BeforeToolTip() { return !spending; }

        static void AfterDescription(SkillNode __instance, ref string __result)
        {
            var text = "";
            Try(() => text = Describe(__instance));
            __result += text;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Describe(SkillNode node)
        {
            var places = Places(node);
            if (places.Length > 0) return Line("Reserved, in line: " + string.Join(", ", places) + ". Right click takes one back.");
            return node.NodeAmount >= node.nodePoints || Spendable(node) ? "" : Line("Click to reserve your next point for it.");
        }

        static string Line(string text) { return "\n<color=" + Gold + ">" + text + "</color>"; }

        // Each skill tree has points and a line of its own.
        static string[] Places(SkillNode node)
        {
            SkillNode other;
            return Plan.Where(p => nodes != null && nodes.TryGetValue(p.Node, out other) && other.profession == node.profession)
                .Select((p, i) => p.Node == node.nodeName ? (i + 1).ToString() : null).Where(p => p != null).ToArray();
        }

        // The game has just counted the points, after a level up or while the window is open.
        static void AfterCount(Skills __instance) { Try(() => Spend(__instance)); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Spend(Skills skills)
        {
            if (!SingletonBehaviour<GameSave>.Instance || SingletonBehaviour<GameSave>.Instance.CurrentSave == null) return;
            if (!ReferenceEquals(shown, skills))
            {
                shown = skills;
                nodes = skills._professionNodeDictionary.Values.SelectMany(t => t).Where(n => n).GroupBy(n => n.nodeName).ToDictionary(g => g.Key, g => g.First());
                changed = true;
            }
            SkillNode node;
            // Written only now that the save has them too: a day given up gives the reservation back.
            if (Plan.RemoveAll(p => nodes.TryGetValue(p.Node, out node) && p.Rank <= node.NodeAmount) > 0) Keep();
            // One a frame. The first whose tier is open: points in others open the rest.
            var next = plan.Find(p => nodes.TryGetValue(p.Node, out node) && Spendable(node));
            if (next != null)
            {
                plan.Remove(next);
                changed = true;
                Buy(nodes[next.Node]);
                counted.SetValue(skills, false);
            }
            if (!changed) return;
            changed = false;
            foreach (var one in nodes.Values) Mark(one);
        }

        static void Buy(SkillNode node)
        {
            spending = true;
            try { node.OnSubmit(null); }
            finally { spending = false; }
            if (SingletonBehaviour<NotificationStack>.Instance)
                SingletonBehaviour<NotificationStack>.Instance.SendNotification("Skill point spent: " + node.nodeTitle + (node.nodePoints > 1 ? " " + node.NodeAmount + "/" + node.nodePoints : ""));
        }

        // Its places in line, across from the rank.
        static void Mark(SkillNode node)
        {
            var places = Places(node);
            var badge = node.transform.Find(BadgeName);
            if (!badge)
            {
                if (places.Length == 0) return;
                var label = Vanilla.Label(BadgeName, node.transform, new Vector2(0.5f, 0.5f), new Vector2(-13f, 9f), new Vector2(24f, 28f), node.GetComponentsInChildren<TextMeshProUGUI>(true)[0], 14f);
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color(0.97f, 0.95f, 0.47f);
                badge = label.transform;
            }
            badge.gameObject.SetActive(places.Length > 0);
            badge.GetComponent<TextMeshProUGUI>().text = string.Join(",", places);
        }
    }
}
