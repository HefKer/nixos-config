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
        internal readonly Dictionary<int, int> Stashed = new Dictionary<int, int>(), Sold = new Dictionary<int, int>(), Crafting = new Dictionary<int, int>();
        internal int Gold, Tickets, Orbs;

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

        // The hotbar stays as it is; from 50 on are clothes.
        const int Bag = 10, BagEnd = 50;

        static FieldInfo chestData, recipes;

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
            chestData = Parts.Need(AccessTools.DeclaredField(typeof(Chest), "data"));
            recipes = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "_saveCraftingRecipes"));
        }

        static string Title(Chest chest)
        {
            var data = (ChestData)chestData.GetValue(chest);
            return data == null ? null : data.name;
        }

        // Online, another player may have one open.
        static IEnumerable<Chest> Chests(Chest terminal)
        {
            return Stock.Live.Where(c => c == terminal || ChestManager.associatedChests.ContainsKey(c.sellingInventory)).ToList();
        }

        static List<ItemAmount> FromChests(Chest terminal, int id, int amount)
        {
            var taken = new List<ItemAmount>();
            try
            {
                foreach (var chest in Chests(terminal))
                {
                    var before = taken.Count;
                    Slots.Take(chest.sellingInventory, id, amount - Sum(taken), taken);
                    if (taken.Count > before) chest.UpdateChestForMultiplayer();
                }
                foreach (var farm in GameManager.Multiplayer ? new Farm[0] : Farm.All)
                {
                    if (Sum(taken) >= amount) break;
                    farm.Take(id, amount - Sum(taken), taken, true);
                }
            }
            catch (Exception)
            {
                foreach (var item in taken) Land(item.item, item.amount);
                throw;
            }
            return taken;
        }

        static int Sum(List<ItemAmount> items) { return items.Sum(i => i.amount); }

        static void Land(Item item, int amount)
        {
            var bag = Keep.Bag;
            Slots.Add(bag, item, ref amount, Bag, BagEnd);
            if (amount > 0) Slots.Add(bag, item, ref amount, 0, Bag);
            var at = Player.Instance.transform.position;
            if (amount > 0) Pickup.Spawn(at.x, at.y, at.z, item, amount);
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
                    if (left > 0) Land(items[next].item, left);
                }
            }
            catch (Exception)
            {
                if (left > 0) Land(items[next].item, left);
                foreach (var item in items.Skip(next + 1)) Land(item.item, item.amount);
                throw;
            }
            return moved;
        }

        // From the chests into the bag. Returns how many.
        internal static int Take(Chest terminal, int id, int amount)
        {
            var room = Slots.Room(Keep.Bag, id, 0, BagEnd);
            var taken = FromChests(terminal, id, Math.Min(amount, room));
            Forget();
            foreach (var item in taken) Land(item.item, item.amount);
            return Sum(taken);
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
                var sold = before - amount;
                Moved.Count(moved.Sold, item.ID(), sold);
                moved.Gold += item.SellPrice(sold);
                moved.Tickets += item.TicketSellPrice(sold);
                moved.Orbs += item.OrbSellPrice(sold);
            });
        }

        static int ToChests(Chest terminal, List<ItemAmount> items)
        {
            return Put(items, (Item item, ref int amount) =>
            {
                var id = item.ID();
                // Where it already is, then the storage for its kind, then any storage.
                Into(Chests(terminal).Where(c => Slots.Holds(c.sellingInventory, id)), null, item, ref amount);
                Into(Chests(terminal).Where(c => Storage.TakesKind(Title(c), id)), name => Storage.TakesKind(name, id), item, ref amount);
                Into(Chests(terminal).Where(c => Storage.TakesAll(Title(c))), Storage.TakesAll, item, ref amount);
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
            Func<string, bool> takes = name => Storage.TakesAll(name) || Storage.TakesKind(name, id);
            return Stock.InChests(id).Count > 0 || Chests(terminal).Any(c => takes(Title(c))) || !GameManager.Multiplayer && Farm.All.Any(f => f.Names().Any(takes));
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
            var ids = bag.Items.Skip(Bag).Take(BagEnd - Bag).Where(s => s.amount > 0 && s.item.ID() > 0).Select(s => s.item.ID()).Distinct().Where(Stacks).Where(i => !Keep.InBag.Contains(i)).ToList();
            var over = ids.ToDictionary(i => i, i => Math.Min(Keep.Overstock(i), InBag(bag, i)));
            foreach (var id in ids)
            {
                var sell = Math.Min(over[id], portals.Sum(p => p.Room(id)));
                if (sell > 0) ToPortals(portals, FromBag(bag, id, sell), moved);
                Stash(terminal, bag, id, moved);
            }
            Forget();
            return moved;
        }

        // Tools, gear and pets stay where the player put them.
        static bool Stacks(int id) { return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey(id) && Slots.Stack(id) > 1; }

        static int InBag(Inventory bag, int id) { return bag.Items.Skip(Bag).Take(BagEnd - Bag).Where(s => s.item.ID() == id).Sum(s => s.amount); }

        // By a quick move, from the hotbar too, and all there is of it.
        internal static void StashAll(Chest terminal, int id, Moved moved)
        {
            if (Stacks(id)) Stash(terminal, Keep.Bag, id, moved, 0);
        }

        static void Stash(Chest terminal, Inventory bag, int id, Moved moved, int from = Bag)
        {
            if (!HasHome(terminal, id)) return;
            Moved.Count(moved.Stashed, id, ToChests(terminal, FromBag(bag, id, int.MaxValue, from)));
        }

        static List<ItemAmount> FromBag(Inventory bag, int id, int amount, int from = Bag)
        {
            var taken = new List<ItemAmount>();
            try { Slots.Take(bag, id, amount, taken, from, BagEnd); }
            catch (Exception)
            {
                foreach (var item in taken) Land(item.item, item.amount);
                throw;
            }
            return taken;
        }

        // What of the bag the stash would look at, and how many.
        internal static Dictionary<int, int> InBag()
        {
            var bag = Keep.Bag;
            var ids = bag.Items.Skip(Bag).Take(BagEnd - Bag).Where(s => s.amount > 0 && s.item.ID() > 0).Select(s => s.item.ID()).Distinct().Where(Stacks);
            return ids.Union(Keep.InBag.Where(Stacks)).ToDictionary(i => i, i => InBag(bag, i));
        }

        // Stations around the player that make it.
        static KeyValuePair<CraftingTable, Recipe> Maker(Craft craft)
        {
            foreach (var table in UnityEngine.Object.FindObjectsOfType<CraftingTable>().Where(t => craft.Stations.Contains(t.id)))
            {
                var made = (List<Recipe>)recipes.GetValue(table);
                var recipe = made == null ? null : made.Find(r => r && r.name.Trim() == craft.Name);
                if (recipe) return new KeyValuePair<CraftingTable, Recipe>(table, recipe);
            }
            return new KeyValuePair<CraftingTable, Recipe>();
        }

        // What is over and sells for more once crafted, by what it becomes. `elsewhere` names stations that aren't around.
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
                if (sell > 0) ToPortals(portals, FromChests(terminal, want.Key, sell), moved);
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
            if (moved.Crafting.Count > 0) lines.Add("Crafting: " + List(moved.Crafting));
            if (moved.Sold.Count > 0) lines.Add("Sent to the portal: " + List(moved.Sold) + " (" + Price(moved.Gold, moved.Tickets, moved.Orbs) + ")");
            foreach (var line in lines) SingletonBehaviour<NotificationStack>.Instance.SendNotification(line);
            return lines;
        }
    }
}
