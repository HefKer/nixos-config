using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace ChestTerminal
{
    // What one press of a button moved.
    class Moved
    {
        internal readonly Dictionary<int, int> Stashed = new Dictionary<int, int>(), Sold = new Dictionary<int, int>(), Crafting = new Dictionary<int, int>(), Donated = new Dictionary<int, int>(), Packed = new Dictionary<int, int>();
        internal int Gold, Tickets, Orbs, Last;

        internal static void Count(Dictionary<int, int> to, int id, int amount)
        {
            int n;
            to.TryGetValue(id, out n);
            if (amount > 0) to[id] = n + amount;
        }
    }

    // Every move takes only what has room where it goes. Anything that still finds no place ends in the bag, or at the player's feet.
    static class Moves
    {
        delegate void Placing(Item item, ref int amount);

        // The hotbar stays as it is.
        const int Bag = Supply.Hotbar, BagEnd = Supply.BagEnd;

        static FieldInfo chestData, recipes;
        // What went to the portal since the day began, for whoever wonders where it went.
        static Dictionary<int, int> sold = new Dictionary<int, int>();
        static int soldOn;
        // What was fetched into the bag today to be eaten or placed: the stash leaves it there.
        static Dictionary<int, int> packed = new Dictionary<int, int>();
        static int packedOn;
        // Kinds of food taken along at once, so the bag keeps room for other things.
        const int FoodKinds = 12;

        internal static string Name(int id)
        {
            var info = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
            return LocalizeText.TranslateText(info.keyName, info.name);
        }

        internal static void Forget()
        {
            Stock.Forget();
            Keep.Forget();
        }

        internal static void Start()
        {
            sold = new Dictionary<int, int>();
            packed = new Dictionary<int, int>();
            chestData = Parts.Need(AccessTools.DeclaredField(typeof(Chest), "data"));
            recipes = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "_saveCraftingRecipes"));
            Works.Start();
        }

        static string Title(Chest chest)
        {
            var data = (ChestData)chestData.GetValue(chest);
            return data == null ? null : data.name;
        }

        // Returns how many found a place. The rest lands in the bag, after a failure too.
        static int Put(List<ItemAmount> items, Placing place)
        {
            var moved = 0;
            var next = 0;
            var left = 0;
            try
            {
                for (; next < items.Count; next++)
                {
                    left = items[next].amount;
                    place(items[next].item, ref left);
                    moved += items[next].amount - left;
                    if (left > 0) Supply.Land(items[next].item, left);
                }
            }
            catch (Exception)
            {
                if (left > 0) Supply.Land(items[next].item, left);
                Supply.Land(items.Skip(next + 1).ToList());
                throw;
            }
            return moved;
        }

        // From the chests into the bag. Returns how many.
        internal static int Take(Chest terminal, int id, int amount)
        {
            var room = Slots.Room(Keep.Bag, id, 0, BagEnd);
            var taken = Supply.FromChests(terminal, id, Math.Min(amount, room));
            Forget();
            Supply.Land(taken);
            return Supply.Sum(taken);
        }

        static Dictionary<int, int> PackedToday()
        {
            if (packedOn != DayCycle.Day) packed = new Dictionary<int, int>();
            packedOn = DayCycle.Day;
            return packed;
        }

        // Fills the bag up to that many.
        internal static void Pack(Chest terminal, int id, int amount, Moved moved)
        {
            if (amount <= 0) return;
            PackedToday()[id] = amount;
            var lacks = amount - Keep.Bag.GetAmount(id);
            if (lacks > 0) Moved.Count(moved.Packed, id, Take(terminal, id, lacks));
        }

        // Food that still makes the player stronger, never eaten first, then the food to carry. Returns how many kinds are left for another time.
        internal static int PackFood(Chest terminal, Moved moved)
        {
            Forget();
            var eat = Stock.All().Keys.Where(i => Recipes.Bites(i) > 0).ToDictionary(i => i, i => Math.Min(Recipes.Bites(i), Keep.Free(i))).Where(f => f.Value > 0).OrderByDescending(f => Recipes.Bites(f.Key)).ThenBy(f => f.Key).ToList();
            var carried = Keep.Bag.Items.Take(BagEnd).Where(s => s.amount > 0).Select(s => s.item.ID()).Distinct().Count(i => Recipes.Bites(i) > 0);
            // Topping up what is there takes no slot.
            var some = eat.Where(f => Keep.Bag.GetAmount(f.Key) > 0).ToList();
            some.AddRange(eat.Except(some).Take(Math.Max(0, FoodKinds - carried)).ToList());
            foreach (var food in some) Pack(terminal, food.Key, food.Value, moved);
            var carry = Keep.ForBag;
            foreach (var food in carry)
            {
                var lacks = food.Value - Keep.Bag.GetAmount(food.Key);
                if (lacks > 0) Moved.Count(moved.Packed, food.Key, Take(terminal, food.Key, lacks));
            }
            Forget();
            return eat.Count(f => Keep.Bag.GetAmount(f.Key) == 0);
        }

        // One box after another, opened as from the bag, while it has room. Returns how many.
        internal static int Unbox(Chest terminal, int id, ConsumableBag box, int most)
        {
            var opened = 0;
            while (opened < most && Take(terminal, id, 1) == 1)
            {
                box.Consume(Keep.Bag.Items.FindIndex(s => s.amount > 0 && s.item.ID() == id));
                opened++;
            }
            Forget();
            return opened;
        }

        internal static Dictionary<int, int> SoldToday()
        {
            if (soldOn != DayCycle.Day) sold = new Dictionary<int, int>();
            soldOn = DayCycle.Day;
            return sold;
        }

        internal static int SoldToday(int id)
        {
            int n;
            return SoldToday().TryGetValue(id, out n) ? n : 0;
        }

        static int ToPortals(List<Portal> portals, List<ItemAmount> items, Moved moved)
        {
            return Put(items, (Item item, ref int amount) =>
            {
                var before = amount;
                foreach (var portal in portals.Where(p => p.Room(item.ID()) > 0))
                {
                    portal.Add(item, ref amount);
                    if (amount == 0) break;
                }
                var gone = before - amount;
                Moved.Count(moved.Sold, item.ID(), gone);
                Moved.Count(SoldToday(), item.ID(), gone);
                moved.Gold += item.SellPrice(gone);
                moved.Tickets += item.TicketSellPrice(gone);
                moved.Orbs += item.OrbSellPrice(gone);
            });
        }

        static int ToChests(Chest terminal, List<ItemAmount> items)
        {
            return Put(items, (Item item, ref int amount) =>
            {
                var id = item.ID();
                // Where it already is, then the storage for its kind, then any storage.
                if (Stacks(id)) Into(Supply.Chests(terminal).Where(c => Slots.Holds(c.sellingInventory, id) && !Storage.Refuses(Title(c), id)), null, item, ref amount);
                Into(Supply.Chests(terminal).Where(c => Storage.TakesKind(Title(c), id)), name => Storage.TakesKind(name, id), item, ref amount);
                if (Stacks(id)) Into(Supply.Chests(terminal).Where(c => Storage.TakesAll(Title(c), id)), name => Storage.TakesAll(name, id), item, ref amount);
            });
        }

        static void Into(IEnumerable<Chest> here, Func<string, bool> far, Item item, ref int amount)
        {
            foreach (var chest in here)
            {
                if (amount <= 0) return;
                var before = amount;
                Slots.Add(chest.sellingInventory, item, ref amount);
                if (amount != before) chest.UpdateChestForMultiplayer();
            }
            foreach (var farm in GameManager.Multiplayer ? new Farm[0] : Farm.All)
                if (amount > 0) farm.Add(item, ref amount, far);
        }

        static bool HasHome(Chest terminal, int id)
        {
            Func<string, bool> takes = name => Stacks(id) && Storage.TakesAll(name, id) || Storage.TakesKind(name, id);
            return Stacks(id) && Stock.InChests(id).Count > 0 || Supply.Chests(terminal).Any(c => takes(Title(c))) || !GameManager.Multiplayer && Farm.All.Any(f => f.Names().Any(takes));
        }

        // One of an item as it lies in a chest or as the game makes it, for its price.
        internal static Item Sample(int id)
        {
            var here = Stock.Live.Where(c => c.sellingInventory.Items != null).SelectMany(c => c.sellingInventory.Items).FirstOrDefault(s => s.id == id && s.amount > 0);
            if (here != null) return here.item;
            var type = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id].itemType;
            return type == ItemType.Food ? new FoodItem(id) : type == ItemType.Fish ? new FishItem(id) : type == ItemType.Crop ? (Item)new CropItem(id) : new NormalItem(id);
        }

        internal static bool Sells { get { return !GameManager.Multiplayer && Portal.All().Count > 0; } }

        // The bag: what is over goes to the portal, the rest to the chests that hold it or take it.
        internal static Moved Stash(Chest terminal)
        {
            Forget();
            var moved = new Moved();
            var bag = Keep.Bag;
            var portals = GameManager.Multiplayer ? new List<Portal>() : Portal.All();
            var ids = bag.Items.Skip(Bag).Take(BagEnd - Bag).Where(s => s.amount > 0 && s.item.ID() > 0).Select(s => s.item.ID()).Distinct().Where(Stows).Where(i => Stacks(i) || !Keep.Asked(i)).Where(i => !Keep.InBag.Contains(i)).ToList();
            var carry = Keep.ForBag;
            // What of the food to carry the hotbar doesn't hold yet.
            var stay = carry.ToDictionary(c => c.Key, c => Math.Max(0, c.Value - bag.Items.Take(Bag).Where(s => s.item.ID() == c.Key).Sum(s => s.amount)));
            var fetched = PackedToday();
            Func<int, int> spare = i => Math.Max(0, InBag(bag, i) - Math.Max(stay.ContainsKey(i) ? stay[i] : 0, fetched.ContainsKey(i) ? fetched[i] : 0));
            var over = ids.ToDictionary(i => i, i => Math.Min(Keep.Overstock(i), spare(i)));
            foreach (var id in ids)
            {
                var sell = Math.Min(over[id], portals.Sum(p => p.Room(id)));
                if (sell > 0) ToPortals(portals, FromBag(bag, id, sell), moved);
                Stash(terminal, bag, id, moved, spare(id));
            }
            foreach (var food in stay)
            {
                var lacks = food.Value - InBag(bag, food.Key);
                if (lacks > 0) Moved.Count(moved.Packed, food.Key, Take(terminal, food.Key, lacks));
            }
            Forget();
            return moved;
        }

        // What the stash looks at. What doesn't pile up moves only into a chest named after it.
        static bool Stows(int id) { return Stacks(id) || SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey(id) && Storage.Single(id); }

        static bool Stacks(int id) { return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey(id) && Slots.Stack(id) > 1; }

        static int InBag(Inventory bag, int id) { return bag.Items.Skip(Bag).Take(BagEnd - Bag).Where(s => s.item.ID() == id).Sum(s => s.amount); }

        // By a quick move, from the hotbar too, and all there is of it.
        internal static void StashAll(Chest terminal, int id, Moved moved)
        {
            if (Stows(id)) Stash(terminal, Keep.Bag, id, moved, int.MaxValue, 0);
        }

        static void Stash(Chest terminal, Inventory bag, int id, Moved moved, int amount, int from = Bag)
        {
            if (amount <= 0 || !HasHome(terminal, id)) return;
            Moved.Count(moved.Stashed, id, ToChests(terminal, FromBag(bag, id, amount, from)));
        }

        static List<ItemAmount> FromBag(Inventory bag, int id, int amount, int from = Bag)
        {
            var taken = new List<ItemAmount>();
            try { Slots.Take(bag, id, amount, taken, from, BagEnd); }
            catch (Exception)
            {
                Supply.Land(taken);
                throw;
            }
            return taken;
        }

        // What of the bag the stash would look at, and how many.
        internal static Dictionary<int, int> InBag(Chest terminal)
        {
            var bag = Keep.Bag;
            var ids = bag.Items.Skip(Bag).Take(BagEnd - Bag).Where(s => s.amount > 0 && s.item.ID() > 0).Select(s => s.item.ID()).Distinct().Where(i => Stacks(i) || Stows(i) && HasHome(terminal, i));
            return ids.Union(Keep.InBag.Where(Stows)).ToDictionary(i => i, i => InBag(bag, i));
        }

        // What accepted quests leave of it. From the bag, only what the stash would take too.
        internal static int ToGive(int id)
        {
            var bag = Keep.InBag.Contains(id) ? 0 : InBag(Keep.Bag, id);
            return Math.Min(Stock.InChests(id).Sum(c => c.Value) + bag, Keep.Owned(id) - Keep.Accepted(id));
        }

        // Takes exactly so many out and hands over one of them; `place` writes the amount. False when there are fewer after all.
        internal static bool Give(Chest terminal, int id, int amount, Action<Item> place)
        {
            var taken = Supply.FromChests(terminal, id, amount);
            try
            {
                var lacks = amount - Supply.Sum(taken);
                if (lacks > 0 && !Keep.InBag.Contains(id)) taken.AddRange(FromBag(Keep.Bag, id, lacks));
                if (Supply.Sum(taken) == amount)
                {
                    place(taken[0].item);
                    return true;
                }
            }
            catch (Exception)
            {
                Supply.Land(taken);
                throw;
            }
            Supply.Land(taken);
            return false;
        }

        // Stations around the player that make it.
        static KeyValuePair<CraftingTable, Recipe> Maker(Craft craft)
        {
            foreach (var table in Present.All<CraftingTable>().Where(t => craft.Stations.Contains(t.id)))
            {
                var made = (List<Recipe>)recipes.GetValue(table);
                var recipe = made == null ? null : made.Find(r => r && r.name.Trim() == craft.Name);
                if (recipe) return new KeyValuePair<CraftingTable, Recipe>(table, recipe);
            }
            return new KeyValuePair<CraftingTable, Recipe>();
        }

        // Dishes not eaten yet, and what is over and sells for more once crafted, by what it becomes. `elsewhere` names stations that aren't around.
        internal static Dictionary<int, int> Craftable(out List<string> elsewhere)
        {
            Forget();
            var made = new Dictionary<int, int>();
            elsewhere = new List<string>();
            foreach (var make in WorthMore.Makes)
            {
                if (Maker(make.Craft).Key) Moved.Count(made, make.Craft.Output, make.Times * make.Craft.Amount);
                else elsewhere.Add(Recipes.Stations[make.Craft.Stations.First(Farm.Placed().Contains)]);
            }
            elsewhere = elsewhere.Distinct().ToList();
            return made;
        }

        internal static void Craft(ICollection<int> outputs, Moved moved)
        {
            // Counted again: the list may have stood open for a while.
            Forget();
            foreach (var make in WorthMore.Makes.Where(m => outputs.Contains(m.Craft.Output)).ToList())
            {
                var maker = Maker(make.Craft);
                if (!maker.Key) continue;
                // Mana, and chests the station may not use, can leave less than there is.
                int can = 0, cannot = make.Times + 1;
                while (cannot - can > 1)
                {
                    var half = (can + cannot) / 2;
                    if (maker.Key.CanCraft(maker.Value, half)) can = half;
                    else cannot = half;
                }
                if (can == 0) continue;
                maker.Key.Craft(maker.Value, can);
                Moved.Count(moved.Crafting, make.Craft.Output, can * make.Craft.Amount);
            }
            Forget();
        }

        // What the chests hold more of than to keep, by item. What the bag has over is for the stash.
        internal static Dictionary<int, int> Overstock()
        {
            Forget();
            return Stock.All().Where(i => Keep.CanSell(i.Key)).ToDictionary(i => i.Key, i => Math.Min(i.Value, Keep.Overstock(i.Key))).Where(i => i.Value > 0).ToDictionary(i => i.Key, i => i.Value);
        }

        // Of what the chests hold too much of, enough to reach the goal together with what the portals will pay, most plentiful first.
        internal static Dictionary<int, int> ForGoals()
        {
            // Nothing sells for two kinds of money.
            return ForGoal(Plugin.Goal.Value, GameSave.Coins, i => i.sellPrice).Concat(ForGoal(Plugin.OrbGoal.Value, GameSave.Orbs, i => i.orbSellPrice)).Concat(ForGoal(Plugin.TicketGoal.Value, GameSave.Tickets, i => i.ticketSellPrice))
                .GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.Max(s => s.Value));
        }

        static Dictionary<int, int> ForGoal(int goal, int have, Func<ItemSellInfo, float> pays)
        {
            var items = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos;
            var some = new Dictionary<int, int>();
            if (goal <= have) return some;
            var missing = goal - have - Portal.Held().Where(h => items.ContainsKey(h.Key)).Sum(h => (double)pays(items[h.Key]) * h.Value);
            var portals = Portal.All();
            foreach (var over in Overstock().OrderByDescending(o => o.Value))
            {
                if (missing <= 0) break;
                var price = pays(items[over.Key]);
                if (price <= 0f) continue;
                var amount = Math.Min(Math.Min(over.Value, portals.Sum(p => p.Room(over.Key))), (int)Math.Ceiling(missing / price));
                if (amount <= 0) continue;
                some[over.Key] = amount;
                missing -= (double)price * amount;
            }
            return some;
        }

        internal static void Sell(Chest terminal, Dictionary<int, int> amounts, Moved moved)
        {
            // Counted again: the list may have stood open for a while.
            var now = Overstock();
            var portals = Portal.All();
            foreach (var want in amounts)
            {
                int over;
                now.TryGetValue(want.Key, out over);
                var sell = Math.Min(Math.Min(want.Value, over), portals.Sum(p => p.Room(want.Key)));
                if (sell > 0) ToPortals(portals, Supply.FromChests(terminal, want.Key, sell), moved);
            }
            Forget();
        }

        internal static string Price(int gold, int tickets, int orbs)
        {
            var parts = new[] { new { n = gold, of = " gold" }, new { n = tickets, of = " tickets" }, new { n = orbs, of = " orbs" } };
            return string.Join(", ", parts.Where(p => p.n > 0).Select(p => Number(p.n) + p.of).ToArray());
        }

        internal static string Number(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        static string List(Dictionary<int, int> items)
        {
            var named = items.OrderByDescending(i => i.Value).Take(4).Select(i => Number(i.Value) + " " + Name(i.Key)).ToArray();
            return string.Join(", ", named) + (items.Count > named.Length ? " and " + (items.Count - named.Length) + " more" : "");
        }

        // A line per kind of move, none for nothing.
        internal static List<string> Tell(Moved moved)
        {
            var lines = new List<string>();
            if (moved.Stashed.Count > 0) lines.Add("Put in chests: " + List(moved.Stashed));
            if (moved.Packed.Count > 0) lines.Add("Packed for you: " + List(moved.Packed));
            if (moved.Donated.Count > 0) lines.Add("Donated: " + List(moved.Donated) + (moved.Last == 0 ? "" : ". " + (moved.Last == 1 ? "1 display needs" : moved.Last + " displays need") + " only the last item"));
            if (moved.Crafting.Count > 0) lines.Add("Crafting: " + List(moved.Crafting));
            if (moved.Sold.Count > 0) lines.Add("Sent to the portal: " + List(moved.Sold) + " (" + Price(moved.Gold, moved.Tickets, moved.Orbs) + ")");
            foreach (var line in lines) SingletonBehaviour<NotificationStack>.Instance.SendNotification(line);
            return lines;
        }
    }
}
