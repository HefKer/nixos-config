using System;
using System.Collections.Generic;
using System.Linq;
using Shared;

namespace ChestTerminal
{
    // What the player still has reason to craft at stations they have: better tools and gear, what the museum asks, stations and farm things they lack, keys. And what that takes, down to the ore.
    static class Plans
    {
        const int Deepest = 4, FirstMoney = 60000;

        class Plan { internal Craft Craft; internal int Times; }

        // Something to craft on the way, how often, and for what: 0 for a quest.
        internal class Step { internal int Times, For; }

        // By item, the amount and what for.
        internal static Dictionary<int, int> Needs = new Dictionary<int, int>();
        // The part of it that better tools and gear take.
        internal static Dictionary<int, int> Gear = new Dictionary<int, int>();
        internal static List<string> Better = new List<string>();
        // Those that come first are made of what comes later.
        internal static Dictionary<Craft, Step> Steps = new Dictionary<Craft, Step>();
        static Dictionary<int, List<int>> what = new Dictionary<int, List<int>>();
        static Dictionary<int, Craft> makes;
        static Dictionary<int, int> left;

        // `accepted` is counted elsewhere already, but not what it is made of.
        internal static void Look(Dictionary<int, int> accepted, HashSet<int> held)
        {
            Needs = new Dictionary<int, int>();
            what = new Dictionary<int, List<int>>();
            left = new Dictionary<int, int>();
            Steps = new Dictionary<Craft, Step>();
            var placed = Farm.Placed();
            var have = new HashSet<int>(held.Concat(placed).Concat(Keep.Making));
            var can = Recipes.All.Where(c => c.Stations.Any(placed.Contains) && c.Unlocked).ToList();
            makes = can.Where(c => c.Kind == "material" && !c.Drains && c.Amount > 0).GroupBy(c => c.Output).ToDictionary(g => g.Key, g => g.First());
            foreach (var want in accepted) Reserve(want.Key, want.Value, 0, 0);
            var upgrades = Upgrades(can, have).ToList();
            Better = upgrades.Select(u => u.Craft.Name).ToList();
            // A tracked one is accepted.
            var tracked = Wish.Player.Instance.QuestList.questLog;
            foreach (var plans in new[] { upgrades, Shown(can).ToList(), Missing(can, have).ToList() })
            {
                foreach (var plan in plans.Where(p => !tracked.ContainsKey("TrackAnything recipe " + p.Craft.Name)))
                    foreach (var need in plan.Craft.Needs) Reserve(need.Key, plan.Times * plan.Craft.Takes(need), plan.Craft.Output, 0);
                if (plans == upgrades) Gear = new Dictionary<int, int>(Needs);
            }
        }

        // Null for nothing, else "Mithril Pickaxe, Mithril Axe and 6 more".
        internal static string For(int id)
        {
            List<int> outputs;
            if (!what.TryGetValue(id, out outputs)) return null;
            outputs = outputs.Where(Wish.SingletonBehaviour<Wish.ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey).ToList();
            if (outputs.Count == 0) return null;
            return string.Join(", ", outputs.Take(2).Select(Moves.Name).ToArray()) + (outputs.Count > 2 ? " and " + (outputs.Count - 2) + " more" : "");
        }

        static IEnumerable<Plan> Upgrades(List<Craft> can, HashSet<int> have)
        {
            var tools = Recipes.Tools.Where(t => have.Contains(t.Key)).Select(t => t.Value).ToList();
            var best = have.Where(Recipes.Gear.ContainsKey).Select(i => Recipes.Gear[i]).GroupBy(g => g.Slot).ToDictionary(g => g.Key, g => g.Max(i => i.Good));
            var crafts = can.Where(c => !have.Contains(c.Output)).ToList();
            var better = crafts.Where(c => Recipes.Tools.ContainsKey(c.Output) && !Recipes.Tools[c.Output].Beaten(tools) && !Recipes.Outdone(c.Output, can.Contains, have.Contains)).ToList();
            // One of those equally good is enough.
            better.AddRange(crafts.Where(c =>
            {
                Gear gear;
                float worn;
                return Recipes.Gear.TryGetValue(c.Output, out gear) && (!best.TryGetValue(gear.Slot, out worn) || gear.Good > worn);
            }).GroupBy(c => Recipes.Gear[c.Output].Slot + " " + Recipes.Gear[c.Output].Good).Select(g => g.First()));
            return better.GroupBy(c => c.Output).Select(g => new Plan { Craft = g.First(), Times = 1 });
        }

        // For the museum.
        static IEnumerable<Plan> Shown(List<Craft> can)
        {
            foreach (var craft in can.Where(c => !c.Drains && c.Amount > 0 && Keep.Museum.ContainsKey(c.Output)).GroupBy(c => c.Output).Select(g => g.First()))
            {
                var lacks = Keep.Museum[craft.Output] - Keep.Owned(craft.Output);
                if (lacks > 0) yield return new Plan { Craft = craft, Times = (lacks + craft.Amount - 1) / craft.Amount };
            }
        }

        static IEnumerable<Plan> Missing(List<Craft> can, HashSet<int> have)
        {
            // An old and a new anvil are one station.
            var stations = new HashSet<string>(Recipes.Stations.Where(s => have.Contains(s.Key)).Select(s => s.Value));
            foreach (var craft in can.GroupBy(c => c.Output).Select(g => g.First()))
            {
                string station;
                var times = craft.Kind == "station" ? Recipes.Stations.TryGetValue(craft.Output, out station) && stations.Contains(station) || have.Contains(craft.Output) ? 0 : 1
                    // Chests, wardrobes and fridges are a matter of taste.
                    : craft.Kind == "farm" ? have.Contains(craft.Output) || Farm.IsChest(craft.Output) || Totems.Useless(craft.Output) ? 0 : 1
                    : Gates.Floors(craft.Output) != null ? Math.Max(0, Gates.Wanted(craft.Output) - Keep.Owned(craft.Output)) : 0;
                if (times > 0) yield return new Plan { Craft = craft, Times = times };
            }
        }

        // What is there of it is used once. For the rest, what it is made of is needed too.
        static void Reserve(int id, int amount, int output, int depth)
        {
            if (id <= 0 || id >= FirstMoney || amount <= 0) return;
            if (output != 0)
            {
                int already;
                Needs.TryGetValue(id, out already);
                Needs[id] = already + amount;
                List<int> outputs;
                if (!what.TryGetValue(id, out outputs)) what[id] = outputs = new List<int>();
                if (!outputs.Contains(output)) outputs.Add(output);
            }
            int there;
            if (!left.TryGetValue(id, out there)) there = Keep.Owned(id);
            var used = Math.Min(there, amount);
            left[id] = there - used;
            Craft craft;
            if (used == amount || depth == Deepest || !makes.TryGetValue(id, out craft)) return;
            var times = (amount - used + craft.Amount - 1) / craft.Amount;
            Step step;
            if (!Steps.TryGetValue(craft, out step)) Steps[craft] = step = new Step { For = output };
            step.Times += times;
            foreach (var need in craft.Needs) Reserve(need.Key, times * craft.Takes(need), output == 0 ? id : output, depth + 1);
        }
    }
}
