using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace ChestTerminal
{
    // What is worth making from the chests right now, for stations with nothing to do. Most useful first, and nothing is counted twice.
    static class Ideas
    {
        const int FirstMoney = 60000;
        // Of each kind of key, made before what gear takes is laid aside.
        const int Keys = 3;

        // Recipe, how often, why.
        static List<string[]> all = new List<string[]>();
        static Dictionary<int, int> spent;
        static int counted;

        internal static void Forget() { counted = -1; }

        internal static List<string[]> All()
        {
            // Asking brings the count up to date first.
            Keep.Amount(0);
            if (!Keep.Ready) return new List<string[]>();
            if (counted == Keep.Counts) return all;
            counted = Keep.Counts;
            all = new List<string[]>();
            spent = new Dictionary<int, int>();
            var placed = Farm.Placed();
            var can = Recipes.All.Where(c => !c.Drains && c.Amount > 0 && c.Needs.Count > 0 && c.Stations.Any(placed.Contains) && c.Unlocked).ToList();
            var makes = WorthMore.Makes;
            foreach (var dish in makes.Where(m => m.Dish)) Add(dish.Craft, 1, Keep.Free, "A dish you haven't eaten yet");
            foreach (var step in Plans.Steps.Where(s => s.Value.For == 0)) Add(step.Key, step.Value.Times, Keep.Free, "Your quests ask for it");
            foreach (var craft in can.GroupBy(c => c.Output).Select(g => g.First()))
            {
                int asked;
                if (!Keep.Museum.TryGetValue(craft.Output, out asked)) continue;
                var lacks = asked - Keep.Owned(craft.Output);
                if (lacks > 0) Add(craft, (lacks + craft.Amount - 1) / craft.Amount, Keep.Free, "The museum still asks for it");
            }
            foreach (var key in can.Where(c => Gates.Floors(c.Output) != null).GroupBy(c => c.Output).Select(g => g.First()).OrderBy(c => c.Output)) Key(key, Keys, Keep.Free);
            foreach (var step in Plans.Steps.Where(s => s.Value.For != 0)) Add(step.Key, step.Value.Times, Keep.Free, "Goes into " + (Named(step.Value.For) ? Moves.Name(step.Value.For) : "something you lack"));
            foreach (var craft in can.Where(c => Plans.Better.Contains(c.Name))) Add(craft, 1, Keep.Free, "Better than what you have");
            foreach (var key in can.Where(c => Gates.Floors(c.Output) != null).GroupBy(c => c.Output).Select(g => g.First()).OrderBy(c => c.Output))
                if (Keep.Owned(key.Output) >= Keys) Key(key, int.MaxValue, i => Keep.Free(i) - (Plans.Gear.ContainsKey(i) ? Plans.Gear[i] : 0));
            foreach (var craft in can.Where(c => c.Kind == "material" && c.Needs.All(n => n.Key < FirstMoney)).GroupBy(c => c.Output).Select(g => g.First()))
            {
                int keep = Keep.Amount(craft.Output), have = Keep.Owned(craft.Output);
                if (keep > have) Add(craft, (keep - have + craft.Amount - 1) / craft.Amount, Keep.Over, "You have " + have + " of the " + keep + " to keep");
            }
            foreach (var make in makes.Where(m => m.More)) Add(make.Craft, make.Times, Keep.Over, "Eating more of it still makes you stronger");
            foreach (var make in makes.Where(m => !m.Dish && !m.More)) Add(make.Craft, make.Times, Keep.Over, "Sells for " + Math.Max(1, (int)Math.Round(make.Gain * 100f - 100f)) + "% more than what goes in", true);
            return all;
        }

        static void Key(Craft craft, int most, Func<int, int> there)
        {
            int have = Keep.Owned(craft.Output), want = Math.Min(Gates.Wanted(craft.Output), most);
            if (want > have) Add(craft, want - have, there, Gates.Why(craft.Output, have));
        }

        static void Add(Craft craft, int times, Func<int, int> there, string why, bool again = false)
        {
            if (!again && Keep.Making.Contains(craft.Output) || all.Any(i => i[0] == craft.Name)) return;
            var takes = craft.Needs.GroupBy(n => n.Key).ToDictionary(g => g.Key, g => g.Sum(craft.Takes));
            foreach (var need in takes.Where(t => t.Value > 0))
            {
                int gone;
                spent.TryGetValue(need.Key, out gone);
                times = Math.Min(times, ((need.Key < FirstMoney ? there(need.Key) : Money(need.Key)) - gone) / need.Value);
            }
            if (times <= 0) return;
            foreach (var need in takes)
            {
                int gone;
                spent.TryGetValue(need.Key, out gone);
                spent[need.Key] = gone + times * need.Value;
            }
            all.Add(new[] { craft.Name, times.ToString(System.Globalization.CultureInfo.InvariantCulture), why });
        }

        static bool Named(int id) { return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey(id); }
        static int Money(int id) { return id == FirstMoney ? GameSave.Coins : id == FirstMoney + 1 ? GameSave.Orbs : id == FirstMoney + 2 ? GameSave.Tickets : 0; }
    }
}
