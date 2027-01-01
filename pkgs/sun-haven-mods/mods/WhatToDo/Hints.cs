using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace WhatToDo
{
    // How to get what a quest asks for and the player lacks, to weigh before accepting it.
    static class Hints
    {
        // What a thing is made of is looked into this deep.
        const int Deepest = 2;

        static Func<int, int, string[]> source;
        static Func<Dictionary<int, int[]>> growing;

        internal static void LookForOthers()
        {
            source = Others.Find<Func<int, int, string[]>>("QuestGuide.Plugin", "Hint");
            growing = Others.Find<Func<Dictionary<int, int[]>>>("FarmRounds.Plugin", "Growing");
        }

        // A line of its own, empty when nothing is lacking or known.
        internal static string For(QuestAsset quest)
        {
            var needs = quest.itemRequirements.SelectMany(r => r.items2).Where(i => i.id < 60000).ToList();
            var ways = needs.Where(n => Tasks.Owned(n.id) < n.amount).Select(n => new { n.id, How = How(n.id, n.amount - Tasks.Owned(n.id), quest.daysToDo, 1) }).Where(w => w.How != null)
                .Select(w => needs.Count > 1 ? Tasks.ItemName(w.id) + ": " + w.How : char.ToUpperInvariant(w.How[0]) + w.How.Substring(1)).ToArray();
            return ways.Length == 0 ? "" : "\n" + string.Join(". ", ways) + ".";
        }

        static string How(int item, int more, int days, int depth)
        {
            int[] plants;
            if (growing != null && growing().TryGetValue(item, out plants) && plants[0] > 0 && (days <= 0 || plants[1] <= days))
                return plants[0] + " growing, " + (plants[1] <= 0 ? "some ripe now" : "the first ripe in " + Days(plants[1]));
            var found = source == null ? null : source(item, days);
            if (found != null && found[0] == "0") return found[1];
            var made = Made(item, more, days, depth);
            if (made != null) return made;
            if (found != null) return found[1];
            return Recipes.All.Any(c => c.Output == item) ? "made by a recipe you don't have yet" : source == null ? null : "no known way to get it";
        }

        // The recipe with the least still to find.
        static string Made(int item, int more, int days, int depth)
        {
            if (depth > Deepest) return null;
            string best = null;
            var fewest = int.MaxValue;
            foreach (var craft in Recipes.All.Where(c => c.Output == item && c.Unlocked && c.Stations.Any(Recipes.Stations.ContainsKey)))
            {
                var times = (more + craft.Amount - 1) / craft.Amount;
                var lacks = craft.Needs.Select(n => new KeyValuePair<int, int>(n.Key, craft.Takes(n) * times - Tasks.Owned(n.Key))).Where(n => n.Value > 0).ToList();
                // Alchemy turns one metal into the next: no way to start from nothing.
                if (lacks.Count >= fewest || craft.Drains && lacks.Count > 0) continue;
                fewest = lacks.Count;
                best = "make it at the " + Recipes.Stations[craft.Stations.First(Recipes.Stations.ContainsKey)];
                var takes = (int)Math.Ceiling(craft.Hours * times / 24f);
                if (takes > 1) best += " in about " + Days(takes) + (days > 0 && takes > days ? ", too long for this" : "");
                if (lacks.Count == 0) best += ", you have all it takes";
                else
                {
                    best += ", still needs " + string.Join(", ", lacks.Select(l => l.Value + " " + Tasks.ItemName(l.Key)).ToArray());
                    var how = lacks.Count == 1 && lacks[0].Key < 60000 ? How(lacks[0].Key, lacks[0].Value, days, depth + 1) : null;
                    if (how != null) best += " (" + how + ")";
                }
            }
            return best;
        }

        static string Days(int count) { return count + (count == 1 ? " day" : " days"); }
    }
}
