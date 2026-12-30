using System;
using System.Linq;
using Wish;

namespace ChestTerminal
{
    // A chest named "Storage" takes what has no home yet, "Storage: Food, Ores" only those.
    static class Storage
    {
        const string Word = "storage";
        static readonly char[] between = { ' ', '-' }, commas = { ',', '&', '+', '/' };

        // Null for a chest that is no storage, else its kinds, none for all.
        static string[] Kinds(string name)
        {
            var words = (name ?? "").Trim(' ', '\u2063').ToLowerInvariant();
            if (!words.StartsWith(Word, StringComparison.Ordinal)) return null;
            var rest = words.Substring(Word.Length).TrimStart();
            if (rest == "") return new string[0];
            // "Storage 2" is a second one, "Storage room" just a name.
            if (rest.All(char.IsDigit)) return new string[0];
            return rest[0] != ':' ? null : rest.Substring(1).Split(commas).Select(k => k.Trim()).Where(k => k != "").ToArray();
        }

        internal static bool TakesAll(string name)
        {
            var kinds = Kinds(name);
            return kinds != null && kinds.Length == 0;
        }

        internal static bool TakesKind(string name, int id)
        {
            var kinds = Kinds(name);
            return kinds != null && kinds.Any(k => Is(k, id));
        }

        static bool Is(string kind, int id)
        {
            var item = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
            switch (One(kind))
            {
                case "food": return item.itemType == ItemType.Food;
                case "fish": return item.itemType == ItemType.Fish;
                case "crop": return item.itemType == ItemType.Crop;
                case "gem": return item.isGem;
                case "potion": return item.isPotion;
                case "forage": return item.isForageable;
                case "animal": case "animal product": return item.isAnimalProduct;
                case "furniture": return item.decorationType != DecorationType.None;
            }
            // Else words of its name: "ores" is every "… Ore".
            var name = (item.name ?? "").ToLowerInvariant().Split(between).Concat(Moves.Name(id).ToLowerInvariant().Split(between)).Select(One).ToList();
            return One(kind).Split(between).Select(One).All(name.Contains);
        }

        static string One(string word) { return word.Length > 3 && word.EndsWith("s", StringComparison.Ordinal) && !word.EndsWith("ss", StringComparison.Ordinal) ? word.Substring(0, word.Length - 1) : word; }
    }
}
