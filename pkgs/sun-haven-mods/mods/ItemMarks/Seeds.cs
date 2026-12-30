using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace ItemMarks
{
    // What a seed's tooltip says: whether it still ripens, what a plant earns a day, and what its crop is needed for.
    static class Seeds
    {
        internal static List<string> Lines(int id, Dictionary<int, int> museum, Dictionary<int, string> quests, Func<int, string> dish)
        {
            var lines = new List<string>();
            Seed seed;
            CropInfo crop;
            var known = SingletonBehaviour<ItemInfoDatabase>.Instance;
            if (!Recipes.Seeds.TryGetValue(id, out seed) || !known.cropInfos.TryGetValue(id, out crop) || crop.cropStages.Length == 0) return lines;
            var days = Seasons.Growing(crop);
            var left = Seasons.Left(crop.seasons);
            var ripens = left == null || left >= days;
            lines.Add("<b>Planted today:</b> " + (left == Seasons.Over ? "out of season, grows in " + string.Join(" and ", crop.seasons.Select(s => s.ToString()).ToArray())
                : ripens ? "ripe " + Seasons.On(days) + (seed.Regrow > 0 ? ", then every " + (seed.Regrow == 1 ? "day" : seed.Regrow + " days") : "")
                : "won't ripen, " + (days - left) + (days - left == 1 ? " day" : " days") + " short"));
            // A greenhouse or a crop of all seasons: over a month.
            if (ripens) lines.Add("<b>Earns:</b> " + Earns(known.allItemSellInfos[id], known.allItemSellInfos[seed.Crop], seed, days, left ?? Math.Max(Seasons.Month, days)));
            var needs = new List<string>();
            string asked;
            if (museum != null && museum.ContainsKey(seed.Crop)) needs.Add("the museum");
            if (quests.TryGetValue(seed.Crop, out asked)) needs.Add(asked.Replace("\n", ", "));
            var made = dish == null ? null : dish(seed.Crop);
            if (made != null) needs.Add(made + ", not eaten yet");
            if (needs.Count > 0) lines.Add("<b>Its crop is needed for:</b> " + string.Join(", ", needs.ToArray()));
            return lines;
        }

        static string Earns(ItemSellInfo seed, ItemSellInfo crop, Seed grown, int days, int left)
        {
            var coin = crop.sellPrice > 0f ? " gold" : crop.orbSellPrice > 0f ? " orbs" : " tickets";
            Func<ItemSellInfo, float> price = i => crop.sellPrice > 0f ? i.sellPrice : crop.orbSellPrice > 0f ? i.orbSellPrice : i.ticketSellPrice;
            var again = grown.Regrow > 0 ? (left - days) / grown.Regrow : 0;
            var a = (price(crop) * grown.Yield * (1 + again) - price(seed)) / Math.Max(1, days + again * grown.Regrow);
            // The game sells seeds back too, so what one is worth is a cost whether bought or found.
            return a <= 0f ? "no more than selling the seed" : "about " + (a < 10f ? Math.Round(a, 1) : Math.Round(a)) + coin + " a day more than selling the seed";
        }
    }
}
