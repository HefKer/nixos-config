using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace CraftingBook
{
    enum Sorting { Makeable, Name, Price, Rarity, Game }
    enum Grouping { Kind, Station, None }

    class Section
    {
        // Empty for a list without sections.
        internal string Name = "";
        internal List<Craft> Crafts;
    }

    // Which recipes the book shows, and in what order.
    static class Listing
    {
        internal static readonly string[] Kinds = { "Tools and gear", "Food and drink", "Materials", "Seeds and farming", "Stations", "Furniture", "Other" };

        internal static string Kind(Craft craft)
        {
            switch (craft.Kind)
            {
                case "tool": case "gear": case "ring": return Kinds[0];
                case "food": return Kinds[1];
                case "material": return Kinds[2];
                case "seed": case "farm": return Kinds[3];
                case "station": return Kinds[4];
                case "furniture": case "paper": return Kinds[5];
                default: return Kinds[6];
            }
        }

        // Search looks through every kind, by what is made first and then by what it takes.
        internal static List<Section> Of(List<Craft> known, string words, Func<string, bool> shows, bool makeable, Func<Craft, bool> also, Sorting sorting, Grouping grouping)
        {
            words = (words ?? "").Trim();
            var searching = words != "";
            var lacks = new Dictionary<Craft, int>();
            var picked = known.Where(c => searching ? Match(c, words) < 3 : shows(Kind(c))).Where(also).ToList();
            foreach (var craft in picked) lacks[craft] = Known.Lacks(craft);
            picked = picked.Where(c => !makeable || lacks[c] == 0).ToList();
            var items = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos;
            Func<Craft, ItemSellInfo> item = c => items.ContainsKey(c.Output) ? items[c.Output] : new ItemSellInfo();
            IOrderedEnumerable<Craft> sorted;
            var first = picked.OrderBy(c => searching ? Match(c, words) : 0);
            switch (sorting)
            {
                case Sorting.Makeable: sorted = first.ThenBy(c => lacks[c]); break;
                case Sorting.Name: sorted = first.ThenBy(c => Known.Name(c.Output), StringComparer.CurrentCultureIgnoreCase); break;
                case Sorting.Price: sorted = first.ThenByDescending(c => item(c).sellPrice * c.Amount); break;
                case Sorting.Rarity: sorted = first.ThenByDescending(c => (int)item(c).rarity); break;
                default: sorted = first; break;
            }
            if (searching || grouping == Grouping.None) return new List<Section> { new Section { Crafts = sorted.ToList() } };
            var groups = sorted.GroupBy(c => grouping == Grouping.Kind ? Kind(c) : Known.At(c).Name).Select(g => new Section { Name = g.Key, Crafts = g.ToList() });
            return (grouping == Grouping.Kind ? groups.OrderBy(g => Array.IndexOf(Kinds, g.Name)) : groups.OrderBy(g => g.Name, StringComparer.Ordinal)).ToList();
        }

        static int Match(Craft craft, string words)
        {
            var at = Known.Name(craft.Output).IndexOf(words, StringComparison.CurrentCultureIgnoreCase);
            if (at >= 0) return at == 0 ? 0 : 1;
            return craft.Needs.Any(n => Known.Name(n.Key).IndexOf(words, StringComparison.CurrentCultureIgnoreCase) >= 0) ? 2 : 3;
        }
    }
}
