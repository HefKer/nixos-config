using System;
using System.Collections.Generic;
using System.Linq;
using Shared;

namespace CraftingBook
{
    // A part to make first, and how often.
    class Step
    {
        internal Craft Craft;
        internal int Times;
        // As often as it can be made right now, with what the steps before it leave.
        internal int Can;
    }

    // Something no known recipe makes.
    class Want
    {
        internal int Item, Have, Needs;
        internal List<string> For = new List<string>();
    }

    // Everything a recipe still takes that the player lacks, down to what has to be gathered.
    class Steps
    {
        // One thing burnt by the dozen for a single other is a way out and not the way: coal from logs, bars from stone.
        const int Wasteful = 10;

        // In the order to make them.
        internal List<Step> Make = new List<Step>();
        internal List<Want> Gather = new List<Want>();
        // Lacking, and already being made or waiting at a station.
        internal HashSet<int> Coming = new HashSet<int>();

        readonly Dictionary<int, int> left = new Dictionary<int, int>();
        readonly Dictionary<int, int> coming = new Dictionary<int, int>();
        readonly Dictionary<int, int> takes = new Dictionary<int, int>();
        readonly Dictionary<int, Craft> ways = new Dictionary<int, Craft>();

        internal Steps(Craft goal, int times, IEnumerable<Job> jobs)
        {
            foreach (var job in jobs)
            {
                int already;
                coming.TryGetValue(job.Item, out already);
                coming[job.Item] = already + job.Amount;
            }
            Expand(goal, times, new List<Craft> { goal });
            Make = Make.OrderBy(s => Depth(s, new List<Step>())).ToList();
            var stock = new Dictionary<int, int>();
            foreach (var step in Make.Where(s => Benches.Reached(s.Craft)))
            {
                step.Can = step.Times;
                foreach (var need in Needs(step.Craft)) step.Can = Math.Min(step.Can, Left(stock, need.Key) / need.Value);
                foreach (var need in Needs(step.Craft)) stock[need.Key] = Left(stock, need.Key) - need.Value * step.Can;
            }
        }

        // What it lacks can be made.
        internal static bool Any(Craft craft)
        {
            return craft.Needs.Any(n => Known.Have(n.Key) < craft.Takes(n) && Best(n.Key, new List<Craft> { craft }) != null);
        }

        static int Left(Dictionary<int, int> stock, int item)
        {
            int some;
            if (!stock.TryGetValue(item, out some)) stock[item] = some = Known.Have(item);
            return some;
        }

        static List<KeyValuePair<int, int>> Needs(Craft craft)
        {
            return craft.Needs.GroupBy(n => n.Key).Select(g => new KeyValuePair<int, int>(g.Key, g.Sum(craft.Takes))).Where(n => n.Value > 0).ToList();
        }

        void Expand(Craft craft, int times, List<Craft> path)
        {
            foreach (var need in Needs(craft))
            {
                var item = need.Key;
                int all;
                takes.TryGetValue(item, out all);
                takes[item] = all + need.Value * times;
                var lacks = need.Value * times;
                var use = Math.Min(lacks, Left(left, item));
                left[item] -= use;
                lacks -= use;
                int soon;
                if (lacks > 0 && coming.TryGetValue(item, out soon) && soon > 0)
                {
                    use = Math.Min(lacks, soon);
                    coming[item] = soon - use;
                    lacks -= use;
                    Coming.Add(item);
                }
                if (lacks == 0) continue;
                Craft way;
                if (!ways.TryGetValue(item, out way)) ways[item] = way = Best(item, path);
                if (way == null || path.Contains(way))
                {
                    var want = Gather.Find(w => w.Item == item);
                    if (want == null) Gather.Add(want = new Want { Item = item });
                    want.Have = Known.Have(item);
                    want.Needs = takes[item];
                    var name = Known.Name(craft.Output);
                    if (!want.For.Contains(name)) want.For.Add(name);
                    continue;
                }
                var more = (lacks + way.Amount - 1) / way.Amount;
                left[item] += more * way.Amount - lacks;
                var step = Make.Find(s => s.Craft == way);
                if (step == null) Make.Add(step = new Step { Craft = way });
                step.Times += more;
                Expand(way, more, path.Concat(new[] { way }).ToList());
            }
        }

        // Where it can be made from here first, without mana before with, then what lacks least.
        static Craft Best(int item, List<Craft> path)
        {
            return Known.Crafts.Where(c => c.Output == item && c.Amount > 0 && !path.Contains(c) && !(c.Needs.Count == 1 && c.Needs[0].Value >= Wasteful * c.Amount))
                .OrderBy(c => Known.At(c).Reach <= Reach.Placed ? 0 : 1).ThenBy(c => c.Drains ? 1 : 0).ThenBy(c => Known.Lacks(c)).ThenBy(c => Known.At(c).Reach).FirstOrDefault();
        }

        // Steps it waits for, one behind the other.
        int Depth(Step step, List<Step> path)
        {
            if (path.Contains(step)) return 0;
            var before = Make.Where(s => step.Craft.Needs.Any(n => n.Key == s.Craft.Output)).ToList();
            var here = path.Concat(new[] { step }).ToList();
            return before.Count == 0 ? 0 : 1 + before.Max(s => Depth(s, here));
        }
    }
}
