using System;
using System.Collections.Generic;
using System.Linq;
using Shared;

namespace ChestTerminal
{
    // The food to carry: what gives back the most mana and the most health for the money it would sell for.
    static class Supplies
    {
        // Less than this isn't worth a slot. An orb or a ticket counts as this much gold.
        const int Least = 25, Coin = 10;

        // `has` says how many of a food are there to be eaten.
        internal static Dictionary<int, int> Pick(Func<int, int> has)
        {
            var picked = new Dictionary<int, int>();
            var wanted = Plugin.Supplies.Value;
            if (wanted <= 0) return picked;
            var there = Recipes.Foods.Where(f => Math.Max(f.Value.Mana, f.Value.Health) >= Least && Keep.CanSell(f.Key)).Select(f => new KeyValuePair<int, int>(f.Key, has(f.Key))).Where(f => f.Value > 0).ToDictionary(f => f.Key, f => f.Value);
            foreach (var gives in new Func<Restores, int>[] { r => r.Mana, r => r.Health })
            {
                var best = there.Keys.Where(f => gives(Recipes.Foods[f]) >= Least).OrderByDescending(f => gives(Recipes.Foods[f]) / Price(f)).ThenByDescending(f => gives(Recipes.Foods[f])).ToList();
                // One stack where a single food is enough, else the best ones together.
                var enough = best.Where(f => there[f] >= wanted).Take(1).ToList();
                var left = wanted;
                foreach (var food in enough.Count > 0 ? enough : best)
                {
                    if (left <= 0) break;
                    int already;
                    picked.TryGetValue(food, out already);
                    var some = Math.Min(left, there[food]);
                    picked[food] = Math.Max(already, some);
                    left -= some;
                }
            }
            return picked;
        }

        static float Price(int food)
        {
            var item = Moves.Sample(food);
            return Math.Max(1f, (item.SellPrice(100) + Coin * (item.OrbSellPrice(100) + item.TicketSellPrice(100))) / 100f);
        }
    }
}
