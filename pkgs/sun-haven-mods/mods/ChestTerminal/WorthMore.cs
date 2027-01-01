using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace ChestTerminal
{
    // One recipe, for its price, as a dish not eaten yet or for more bites of one, and how often what is over is enough for it.
    class Make { internal Craft Craft; internal int Times; internal float Gain; internal bool Dish, More; }

    // What is over but sells for more once crafted, by recipes the player knows at stations they have.
    static class WorthMore
    {
        const int FirstMoney = 60000;

        static int counted;
        static List<Make> makes = new List<Make>();
        static Dictionary<int, int> held = new Dictionary<int, int>();
        static Dictionary<int, Make> better = new Dictionary<int, Make>();
        static Dictionary<int, float[]> worth;

        internal static void Forget() { counted = -1; }

        internal static List<Make> Makes
        {
            get
            {
                Look();
                return makes;
            }
        }

        // How many of an item wait to be crafted.
        internal static int Held(int id)
        {
            Look();
            int n;
            return held.TryGetValue(id, out n) ? n : 0;
        }

        // "Copper Bar (+36%)", null when it is best sold as it is.
        internal static string Better(int id)
        {
            Look();
            Make make;
            return better.TryGetValue(id, out make) ? Moves.Name(make.Craft.Output) + " (+" + Math.Max(1, (int)Math.Round(make.Gain * 100f - 100f)) + "%)" : null;
        }

        static void Look()
        {
            // Asking brings the count up to date first.
            Keep.Amount(0);
            if (counted == Keep.Counts) return;
            counted = Keep.Counts;
            makes = new List<Make>();
            held = new Dictionary<int, int>();
            better = new Dictionary<int, Make>();
            worth = new Dictionary<int, float[]>();
            var left = Keep.Held().Where(Recipes.Loose.Contains).ToDictionary(i => i, i => Keep.Over(i)).Where(i => i.Value > 0).ToDictionary(i => i.Key, i => i.Value);
            // Dishes not eaten yet first, one of each, from all that isn't promised.
            var free = new Dictionary<int, int>();
            foreach (var dish in Keep.Dishes)
            {
                foreach (var need in dish.Needs.Where(n => !free.ContainsKey(n.Key))) free[need.Key] = Keep.Free(need.Key);
                if (!dish.Needs.All(n => free[n.Key] >= dish.Takes(n))) continue;
                foreach (var need in dish.Needs) free[need.Key] -= dish.Takes(need);
                makes.Add(new Make { Craft = dish, Times = 1, Dish = true });
            }
            // Where little is kept by hand, they cut into what is over.
            foreach (var rest in free)
            {
                int over;
                if (!left.TryGetValue(rest.Key, out over) || over <= rest.Value) continue;
                held[rest.Key] = over - rest.Value;
                left[rest.Key] = rest.Value;
            }
            if (left.Count == 0) return;
            var stations = Farm.Placed();
            // Then more of dishes that go on making the player stronger, the fewest times eaten first.
            foreach (var dish in Recipes.All.Where(c => !c.Drains && Recipes.Bites(c.Output) > 0 && c.Needs.Count > 0 && c.Needs.All(n => left.ContainsKey(n.Key)) && c.Stations.Any(stations.Contains) && c.Unlocked)
                .GroupBy(c => c.Output).Select(g => g.First()).Where(c => !Keep.Making.Contains(c.Output) && !makes.Any(m => m.Craft.Output == c.Output)).OrderByDescending(c => Recipes.Bites(c.Output)).ToList())
            {
                var lacks = Recipes.Bites(dish.Output) - Keep.Owned(dish.Output);
                if (lacks > 0) Take(new Make { Craft = dish, More = true }, (lacks + dish.Amount - 1) / Math.Max(1, dish.Amount), left);
            }
            // The best first, each from what the ones before it leave.
            foreach (var make in Recipes.All.Where(c => !c.Drains && c.Needs.Count > 0 && c.Needs.All(n => n.Key < FirstMoney && left.ContainsKey(n.Key)) && Keep.CanSell(c.Output) && c.Stations.Any(stations.Contains) && c.Unlocked)
                .Select(c => new Make { Craft = c, Gain = Gain(c) }).Where(m => m.Gain > 1f).OrderByDescending(m => m.Gain).ToList())
            {
                if (makes.Any(m => m.More && m.Craft.Name == make.Craft.Name) || !Take(make, int.MaxValue, left)) continue;
                foreach (var need in make.Craft.Needs.Where(n => !better.ContainsKey(n.Key))) better[need.Key] = make;
            }
        }

        // False when not even one can be made.
        static bool Take(Make make, int most, Dictionary<int, int> left)
        {
            make.Times = Math.Min(most, make.Craft.Needs.Min(n => left[n.Key] / Math.Max(1, make.Craft.Takes(n))));
            if (make.Times == 0) return false;
            makes.Add(make);
            foreach (var need in make.Craft.Needs)
            {
                var takes = make.Times * make.Craft.Takes(need);
                left[need.Key] -= takes;
                int already;
                held.TryGetValue(need.Key, out already);
                held[need.Key] = already + takes;
            }
            return true;
        }

        // What it sells for against what goes in, 0 where they sell for different money.
        static float Gain(Craft craft)
        {
            var makes = Worth(craft.Output);
            var paid = Array.FindIndex(makes, w => w > 0f);
            if (paid < 0 || craft.Needs.Any(n => Worth(n.Key).Where((w, i) => w > 0f != (i == paid)).Any())) return 0f;
            var takes = craft.Needs.Sum(n => Worth(n.Key)[paid] * craft.Takes(n));
            return takes > 0f ? makes[paid] * craft.Amount / takes : 0f;
        }

        // Gold, orbs and tickets for one, with the skills that raise it.
        static float[] Worth(int id)
        {
            const int many = 100;
            float[] known;
            if (worth.TryGetValue(id, out known)) return known;
            var item = Moves.Sample(id);
            return worth[id] = new[] { item.SellPrice(many) / (float)many, item.OrbSellPrice(many) / (float)many, item.TicketSellPrice(many) / (float)many };
        }
    }
}
