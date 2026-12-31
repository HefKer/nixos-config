// Compiled into each mod: items out of every chest there is, and back to the player when they find no use.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;

namespace Shared
{
    internal static class Supply
    {
        // The hotbar is filled last; from 50 on are clothes.
        internal const int Hotbar = 10, BagEnd = 50;

        // An open chest has the bag's items in slots of its own.
        internal static Inventory Bag { get { return ItemIcon.PrimaryInventory ? ItemIcon.PrimaryInventory : Player.Instance.Inventory; } }

        // Online, another player may have one open.
        internal static List<Chest> Chests(Chest own = null)
        {
            return Stock.Live.Where(c => c == own || ChestManager.associatedChests.ContainsKey(c.sellingInventory)).ToList();
        }

        internal static int Sum(List<ItemAmount> items) { return items.Sum(i => i.amount); }

        // Around the player first, then the farms. All back in the bag if anything breaks.
        internal static List<ItemAmount> FromChests(Chest own, int id, int amount)
        {
            var taken = new List<ItemAmount>();
            try
            {
                foreach (var chest in Chests(own))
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
                Land(taken);
                throw;
            }
            finally { Stock.Forget(); }
            return taken;
        }

        // From the bag before the chests.
        internal static List<ItemAmount> Take(int id, int amount)
        {
            var taken = new List<ItemAmount>();
            try
            {
                Slots.Take(Bag, id, amount, taken, 0, BagEnd);
                if (Sum(taken) < amount) taken.AddRange(FromChests(null, id, amount - Sum(taken)));
            }
            catch (Exception)
            {
                Land(taken);
                throw;
            }
            return taken;
        }

        internal static void Land(List<ItemAmount> items)
        {
            foreach (var item in items) Land(item.item, item.amount);
        }

        // Into the bag, else at the player's feet.
        internal static void Land(Item item, int amount)
        {
            Slots.Add(Bag, item, ref amount, Hotbar, BagEnd);
            if (amount > 0) Slots.Add(Bag, item, ref amount, 0, Hotbar);
            var at = Player.Instance.transform.position;
            if (amount > 0) Pickup.Spawn(at.x, at.y, at.z, item, amount);
        }
    }
}
