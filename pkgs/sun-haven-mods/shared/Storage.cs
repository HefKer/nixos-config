// Compiled into each mod: chests whose name says what goes in them.
using System;
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace Shared
{
    // A chest named "Storage" takes what has no home yet, "Storage: Food, Ores" only those, "Storage: Food, !Forage" no apples.
    internal static class Storage
    {
        const string Word = "storage";
        static readonly char[] between = { ' ', '-' }, commas = { ',', '&', '+', '/' };
        static readonly string[] singles = { "Tools", "Weapons", "Armor", "Cosmetics", "Quest items" };

        // Null for a chest that is no storage, else its kinds, none for all.
        static string[] Kinds(string name)
        {
            var words = (name ?? "").Trim(' ', '\u2063').ToLowerInvariant();
            if (!words.StartsWith(Word, StringComparison.Ordinal)) return null;
            var rest = words.Substring(Word.Length).TrimStart();
            if (rest == "") return new string[0];
            // "Storage 2" is a second one, "Storage room" just a name.
            if (rest.All(char.IsDigit)) return new string[0];
            return rest[0] != ':' ? null : rest.Substring(1).Split(commas).Select(k => k.Replace("! ", "!").Trim()).Where(k => k.Trim('!') != "").ToArray();
        }

        static bool Not(string kind) { return kind[0] == '!'; }

        // "Storage: !Forage" takes all but that.
        internal static bool TakesAll(string name, int id)
        {
            var kinds = Kinds(name);
            return kinds != null && kinds.All(Not) && !Refuses(name, id);
        }

        internal static bool TakesKind(string name, int id)
        {
            var kinds = Kinds(name);
            return kinds != null && kinds.Any(k => !Not(k) && Is(k, id)) && !Refuses(name, id);
        }

        // By a "!Forage" in its name, also when it holds some already.
        internal static bool Refuses(string name, int id)
        {
            var kinds = Kinds(name);
            return kinds != null && kinds.Any(k => Not(k) && Is(k.Substring(1), id));
        }

        // What doesn't pile up goes only into a chest named after its kind.
        internal static bool Single(int id) { return Of(id).Any(singles.Contains); }

        static bool Is(string kind, int id)
        {
            var word = One(kind);
            if (Of(id).Any(k => One(k.ToLowerInvariant()) == word || word == "animal" && k == "Animal products")) return true;
            // A word that is a kind finds only that: "food" isn't Animal Food.
            if (Recipes.Kinds.Values.Any(l => l.Any(k => One(k.ToLowerInvariant()) == word))) return false;
            // Else words of its name.
            var item = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
            var name = (item.name ?? "").ToLowerInvariant().Split(between).Concat(LocalizeText.TranslateText(item.keyName, item.name).ToLowerInvariant().Split(between)).Select(One).ToList();
            return One(kind).Split(between).Select(One).All(name.Contains);
        }

        internal static List<string> Of(int id)
        {
            List<string> kinds;
            return Recipes.Kinds.TryGetValue(id, out kinds) ? kinds : new List<string>();
        }

        static string One(string word)
        {
            if (word.EndsWith("ies", StringComparison.Ordinal)) return word.Substring(0, word.Length - 3) + "y";
            return word.Length > 3 && word.EndsWith("s", StringComparison.Ordinal) && !word.EndsWith("ss", StringComparison.Ordinal) ? word.Substring(0, word.Length - 1) : word;
        }
    }
}
