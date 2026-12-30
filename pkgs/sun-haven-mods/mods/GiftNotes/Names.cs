using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Wish;

namespace GiftNotes
{
    // Which items a journal or hint means: it writes "Fire Crystals", "All Sushi", "Any Gloves" or "Small and Large Mana Tome".
    static class Names
    {
        static readonly Regex pair = new Regex("^(\\S+) and (\\S+) (.+)$");
        static readonly List<int> none = new List<int>();
        static Dictionary<string, List<int>> byName;
        static Dictionary<string, List<int>> meant;
        static ItemInfoDatabase from;

        internal static List<int> Items(string words)
        {
            var all = SingletonBehaviour<ItemInfoDatabase>.Instance;
            if (byName == null || !ReferenceEquals(from, all))
            {
                from = all;
                meant = new Dictionary<string, List<int>>();
                byName = all.allItemSellInfos.GroupBy(i => Plain(LocalizeText.TranslateText(i.Value.keyName, i.Value.name)))
                    .Where(g => g.Key != "").ToDictionary(g => g.Key, g => g.Select(i => i.Key).ToList());
            }
            List<int> found;
            return meant.TryGetValue(words, out found) ? found : meant[words] = Find(words);
        }

        static List<int> Find(string words)
        {
            var name = Plain(words);
            List<int> exact;
            if (byName.TryGetValue(name, out exact)) return exact;
            var two = pair.Match(name);
            if (two.Success) return new[] { 1, 2 }.SelectMany(i => Find(two.Groups[i].Value + " " + two.Groups[3].Value)).ToList();
            var kind = name.StartsWith("all ") || name.StartsWith("any ") ? name.Substring(4) : words.Trim().EndsWith("s") ? name : null;
            return kind == null ? none : byName.Where(n => n.Key == kind || n.Key.EndsWith(" " + kind)).SelectMany(n => n.Value).ToList();
        }

        static string Plain(string name)
        {
            name = (name ?? "").Trim(' ', '.', ',', '!').ToLowerInvariant();
            if (name.StartsWith("and ")) name = name.Substring(4);
            return name.EndsWith("s") && !name.EndsWith("ss") ? name.Substring(0, name.Length - 1) : name;
        }
    }
}
