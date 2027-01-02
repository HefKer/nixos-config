using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace ChestTerminal
{
    // How many of an item to hold on to, from everything that may still ask for it. What asks is never told: it would be a spoiler.
    public static class Keep
    {
        public const int Never = -1;
        const int Gift = 5, Spare = 20, EasySpare = 10, FirstMoney = 60000;
        const float LookEvery = 5f;
        // Track Anything's quests, which stay known to the game after they are dropped.
        const string Tracked = "TrackAnything ";

        static FieldInfo known;
        static Func<Dictionary<int, int>> museumWants;
        static Func<Dictionary<int, string>> likedBy;
        static bool lookedForOthers;
        static float nextLook;
        // What accepted quests ask, which no hand-set amount goes below, and what else may.
        static Dictionary<int, int> accepted, later;
        // What `later` is made of.
        static Dictionary<int, Dictionary<string, int>> why;
        // What accepted quests and the museum ask.
        static Dictionary<int, int> promised;
        // What it still asks for, by item.
        internal static Dictionary<int, int> Museum = new Dictionary<int, int>();
        static HashSet<int> used;
        // What any recipe takes.
        static HashSet<int> crafted;
        static string file;
        static Dictionary<int, int> byHand = new Dictionary<int, int>();
        static HashSet<int> inBag = new HashSet<int>();

        // Food for the bag, and what a dish not eaten yet takes: by ingredient, the dishes.
        static Dictionary<int, int> supplies = new Dictionary<int, int>();
        static Dictionary<int, List<int>> dishes = new Dictionary<int, List<int>>();
        static List<Craft> uneaten = new List<Craft>();

        // What the stations are at, as of the last count.
        internal static HashSet<int> Making = new HashSet<int>();

        // Goes up with every new count.
        internal static int Counts { get; private set; }

        // The museum's list takes a while after the world loads. Until then nothing counts as overstock.
        internal static bool Ready { get; private set; }

        internal static void Start()
        {
            known = Parts.Need(AccessTools.DeclaredField(typeof(QuestManager), "questDictionary"));
            Recipes.Read("recipes.txt");
            Farm.Read("chests.txt");
            Stock.Forget();
            museumWants = null;
            likedBy = null;
            lookedForOthers = false;
            file = null;
            Forget();
        }

        internal static void Forget()
        {
            nextLook = 0f;
            Ready = false;
            WorthMore.Forget();
        }

        internal static Inventory Bag { get { return Supply.Bag; } }

        public static int Owned(int id) { return Bag.GetAmount(id) + Stock.InChests(id).Sum(c => c.Value); }

        // Every item there is any of.
        internal static HashSet<int> Held()
        {
            var held = new HashSet<int>(Stock.All().Keys);
            if (Bag.Items != null) held.UnionWith(Bag.Items.Where(s => s.id > 0 && s.amount > 0).Select(s => s.id));
            return held;
        }

        internal static bool CanSell(int id) { return Recipes.Loose.Contains(id) && SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey(id); }

        internal static List<string> Better()
        {
            // One just begun is no longer missing.
            if (!Making.SetEquals(Works.Items())) Forget();
            Look();
            return new List<string>(Plans.Better);
        }

        // By an accepted quest.
        internal static bool Asked(int id)
        {
            Look();
            return Of(accepted, id) > 0;
        }

        public static int Amount(int id)
        {
            Look();
            int hand;
            if (!byHand.TryGetValue(id, out hand)) return Of(accepted, id) + Of(later, id);
            return hand == Never ? Never : Math.Max(hand, Of(accepted, id));
        }

        public static bool ByHand(int id)
        {
            Look();
            return byHand.ContainsKey(id);
        }

        // How many there are more of than to keep.
        internal static int Over(int id)
        {
            var keep = Amount(id);
            return !Ready || keep == Never || !CanSell(id) ? 0 : Math.Max(0, Owned(id) - keep);
        }

        // Of those, how many are best sold as they are.
        internal static int Overstock(int id)
        {
            var over = Over(id);
            return over == 0 ? 0 : Math.Max(0, over - WorthMore.Held(id));
        }

        // What the stash leaves where it is.
        public static HashSet<int> InBag
        {
            get
            {
                Load();
                return inBag;
            }
        }

        public static void StayInBag(int id, bool stay)
        {
            Load();
            if (stay) inBag.Add(id);
            else inBag.Remove(id);
            Save();
        }

        // Null for the amount worked out here.
        public static void Set(int id, int? amount)
        {
            Look();
            if (amount == null) byHand.Remove(id);
            else byHand[id] = Math.Max(Never, amount.Value);
            WorthMore.Forget();
            Save();
        }

        static void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            // Whole and beside the old one first, so a crash leaves one of the two.
            File.WriteAllLines(file + ".new", byHand.OrderBy(h => h.Key).Select(h => h.Key.ToString(CultureInfo.InvariantCulture) + "\t" + (h.Value == Never ? "never" : h.Value.ToString(CultureInfo.InvariantCulture)))
                .Concat(inBag.OrderBy(i => i).Select(i => i.ToString(CultureInfo.InvariantCulture) + "\tbag")).ToArray());
            if (File.Exists(file)) File.Delete(file);
            File.Move(file + ".new", file);
        }

        static void Load()
        {
            var now = Parts.Beside("ChestTerminal");
            if (now == file) return;
            byHand = new Dictionary<int, int>();
            inBag = new HashSet<int>();
            var from = File.Exists(now) ? now : now + ".new";
            foreach (var f in (File.Exists(from) ? File.ReadAllLines(from) : new string[0]).Select(l => l.Split('\t')))
            {
                int id, amount;
                if (f.Length != 2 || !int.TryParse(f[0], out id)) continue;
                if (f[1] == "bag") inBag.Add(id);
                else if (f[1] == "never") byHand[id] = Never;
                else if (int.TryParse(f[1], out amount) && amount >= 0) byHand[id] = amount;
            }
            file = now;
        }

        static int Of(Dictionary<int, int> amounts, int id)
        {
            int n;
            return amounts.TryGetValue(id, out n) ? n : 0;
        }

        static void Add(Dictionary<int, int> to, int id, int amount) { to[id] = Of(to, id) + amount; }

        static void Later(int id, int amount, string reason)
        {
            if (amount <= 0) return;
            Add(later, id, amount);
            Dictionary<string, int> parts;
            if (!why.TryGetValue(id, out parts)) why[id] = parts = new Dictionary<string, int>();
            int n;
            parts.TryGetValue(reason, out n);
            parts[reason] = n + amount;
        }

        static void Look()
        {
            Load();
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            Counts++;
            if (!lookedForOthers)
            {
                museumWants = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "MuseumWants");
                likedBy = Others.Find<Func<Dictionary<int, string>>>("GiftNotes.Plugin", "LikedBy");
            }
            lookedForOthers = true;
            Making = Works.Items();
            accepted = new Dictionary<int, int>();
            later = new Dictionary<int, int>();
            why = new Dictionary<int, Dictionary<string, int>>();
            used = new HashSet<int>();
            crafted = new HashSet<int>();
            ForQuests();
            ForRecipes();
            var museum = museumWants == null ? null : museumWants();
            Ready = museum != null;
            museum = museum ?? new Dictionary<int, int>();
            Museum = museum;
            promised = new Dictionary<int, int>(accepted);
            foreach (var want in museum) Add(promised, want.Key, want.Value);
            foreach (var want in museum) Later(want.Key, want.Value, "museum");
            foreach (var liked in likedBy == null ? new List<int>() : likedBy().Keys.ToList()) Later(liked, Gift, "gifts");
            foreach (var id in SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.Keys.Where(i => Recipes.Bites(i) > 0)) Later(id, Recipes.Bites(id), "to eat");
            ForDishes();
            var held = Held();
            Plans.Look(accepted, held);
            foreach (var need in Plans.Needs) Later(need.Key, need.Value, "better gear");
            for (var key = Gates.First; key <= Gates.Last; key++) Later(key, Gates.Wanted(key), "mines and chests");
            supplies = Supplies.Pick(id => !held.Contains(id) ? 0 : Owned(id) - Of(promised, id) - (Recipes.Uneaten(id) ? 1 : 0));
            foreach (var supply in supplies) Later(supply.Key, supply.Value, "your bag");
            foreach (var id in used.Union(crafted))
            {
                var spare = crafted.Contains(id) ? Math.Max(0, Plugin.ForCrafting.Value) : Spare;
                Later(id, Easy(id) ? Math.Min(EasySpare, spare) : spare, crafted.Contains(id) ? "crafting" : "spare");
            }
        }

        // Soon grown, picked or caught again. Logs count as forage too, but building takes them by the hundred.
        static bool Easy(int id)
        {
            List<string> kinds;
            return Recipes.Kinds.TryGetValue(id, out kinds) && !kinds.Contains("Materials") && kinds.Any(k => k == "Crops" || k == "Forage" || k == "Fish" || k == "Food");
        }

        static void ForQuests()
        {
            var log = Player.Instance.QuestList;
            // Quests that come again ask one at a time.
            var again = new Dictionary<int, int>();
            var quests = ((Dictionary<string, QuestAsset>)known.GetValue(SingletonBehaviour<QuestManager>.Instance)).Values.Where(q => q && !log.questLog.ContainsKey(q.name));
            foreach (var quest in log.questLog.Values)
                foreach (var want in Wants(quest.quest.questAsset)) Add(accepted, want.Key, want.Value);
            foreach (var quest in quests)
            {
                if (quest.name.StartsWith(Tracked, StringComparison.Ordinal)) continue;
                var repeats = quest.repeatable || quest.questType == QuestType.BulletinBoard;
                if (!repeats && log.QuestComplete(quest.name)) continue;
                foreach (var want in Wants(quest))
                    if (repeats) again[want.Key] = Math.Max(Of(again, want.Key), want.Value);
                    else Later(want.Key, want.Value, "later quests");
            }
            foreach (var want in again) Later(want.Key, want.Value, "later quests");
        }

        static Dictionary<int, int> Wants(QuestAsset quest)
        {
            var shown = new Dictionary<int, int>();
            var taken = new Dictionary<int, int>();
            foreach (var item in (quest.itemRequirements ?? new List<ItemCollectionQuestRequirement>()).Where(r => r != null && r.items2 != null).SelectMany(r => r.items2)) Add(shown, item.id, item.amount);
            foreach (var item in quest.removeItemsOnComplete2 ?? new List<SerializedItemDataAmount>()) Add(taken, item.id, item.amount);
            foreach (var item in taken) shown[item.Key] = Math.Max(Of(shown, item.Key), item.Value);
            foreach (var money in shown.Keys.Where(i => i <= 0 || i >= FirstMoney).ToList()) shown.Remove(money);
            used.UnionWith(shown.Keys);
            return shown;
        }

        // Recipes at the player's stations for a food whose first bite gives a bonus, while there is none of it.
        static void ForDishes()
        {
            dishes = new Dictionary<int, List<int>>();
            var stations = Farm.Placed();
            uneaten = Recipes.All.Where(c => !c.Drains && Recipes.Uneaten(c.Output) && SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey(c.Output) && c.Needs.Count > 0 && c.Needs.All(n => n.Key < FirstMoney) && c.Stations.Any(stations.Contains) && c.Unlocked)
                .GroupBy(c => c.Output).Select(g => g.First()).Where(c => Owned(c.Output) == 0 && !Making.Contains(c.Output)).ToList();
            foreach (var dish in uneaten)
                foreach (var need in dish.Needs)
                {
                    Later(need.Key, dish.Takes(need), "new dishes");
                    List<int> makes;
                    if (!dishes.TryGetValue(need.Key, out makes)) dishes[need.Key] = makes = new List<int>();
                    makes.Add(dish.Output);
                }
        }

        internal static List<Craft> Dishes
        {
            get
            {
                Look();
                return uneaten;
            }
        }

        // How many of an item no accepted quest asks for, nor the museum.
        internal static int Free(int id)
        {
            Look();
            return Math.Max(0, Owned(id) - Of(promised, id));
        }

        // Of an amount about to be sold, how many would be missed.
        internal static int Short(int id, int selling)
        {
            Look();
            if (Of(byHand, id) == Never) return selling;
            return Math.Min(selling, Math.Max(0, Of(promised, id) + Of(Plans.Needs, id) + Recipes.Bites(id) - Owned(id)));
        }

        internal static Dictionary<int, int> ForGear
        {
            get
            {
                Look();
                return Plans.Needs;
            }
        }

        internal static int Accepted(int id)
        {
            Look();
            return Of(accepted, id);
        }

        internal static Dictionary<int, int> ForBag
        {
            get
            {
                Look();
                return new Dictionary<int, int>(supplies);
            }
        }

        // "crafting 53, later quests 12, your bag 10": what for, never which quest or whose gift, as that would be a spoiler.
        internal static string Why(int id)
        {
            Look();
            if (byHand.ContainsKey(id)) return "set by you";
            Dictionary<string, int> parts;
            var all = why.TryGetValue(id, out parts) ? new Dictionary<string, int>(parts) : new Dictionary<string, int>();
            if (Of(accepted, id) > 0) all["your quests"] = Of(accepted, id);
            return string.Join(", ", all.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value).ToArray());
        }

        // "Tomato Soup and 2 more", null when it makes nothing new.
        internal static string Dish(int id)
        {
            Look();
            List<int> makes;
            return dishes.TryGetValue(id, out makes) ? Moves.Name(makes[0]) + (makes.Count > 1 ? " and " + (makes.Count - 1) + " more" : "") : null;
        }

        // Enough for the hungriest one known, once.
        static void ForRecipes()
        {
            var most = new Dictionary<int, int>();
            foreach (var recipe in Recipes.All)
            {
                var unlocked = recipe.Unlocked;
                foreach (var need in recipe.Needs.Where(n => n.Key < FirstMoney))
                {
                    crafted.Add(need.Key);
                    if (unlocked) most[need.Key] = Math.Max(Of(most, need.Key), need.Value);
                }
            }
            foreach (var need in most) Later(need.Key, need.Value, "crafting");
        }
    }
}
