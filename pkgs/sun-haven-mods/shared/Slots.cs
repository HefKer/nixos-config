// Compiled into each mod: puts items into the slots of chests around the player and takes them out, open or closed.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;

namespace Shared
{
    // Not the game's AddItem and RemoveItem: they expect the window to be open, with its icons on screen.
    internal static class Slots
    {
        internal static int Stack(int id) { return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id].stackSize; }

        static IEnumerable<SlotItemData> In(Inventory inventory, int from, int to)
        {
            return inventory.Items == null ? new List<SlotItemData>() : inventory.Items.Skip(from).Take(Math.Min(to, inventory.maxSlots) - from);
        }

        internal static bool Holds(Inventory inventory, int id) { return In(inventory, 0, int.MaxValue).Any(s => s.amount > 0 && s.item.ID() == id); }

        static int Room(SlotItemData slot, int id)
        {
            if (slot.item.ID() == id) return Math.Max(0, Stack(id) - slot.amount);
            return slot.item.ID() == 0 && slot.slot.ValidateItem(id) ? Stack(id) : 0;
        }

        internal static int Room(Inventory inventory, int id, int from = 0, int to = int.MaxValue) { return In(inventory, from, to).Sum(s => Room(s, id)); }

        // Started stacks first. `amount` becomes what is still without a place, right even if this throws.
        internal static void Add(Inventory inventory, Item item, ref int amount, int from = 0, int to = int.MaxValue)
        {
            var id = item.ID();
            var slots = In(inventory, from, to).ToList();
            var changed = new List<SlotItemData>();
            var left = amount;
            foreach (var slot in slots.Where(s => s.item.ID() == id).Concat(slots.Where(s => s.item.ID() == 0)).ToList())
            {
                var add = Math.Min(left, Room(slot, id));
                if (add <= 0) continue;
                if (slot.item.ID() == 0) slot.item = item.DeepCloneItem();
                slot.id = id;
                slot.amount += add;
                left -= add;
                amount = left;
                changed.Add(slot);
            }
            Show(inventory, id, changed);
        }

        // Into `taken`, right even if this throws.
        internal static void Take(Inventory inventory, int id, int amount, List<ItemAmount> taken, int from = 0, int to = int.MaxValue)
        {
            var changed = new List<SlotItemData>();
            foreach (var slot in In(inventory, from, to).Where(s => s.amount > 0 && s.item.ID() == id))
            {
                var part = Math.Min(slot.amount, amount);
                if (part <= 0) break;
                taken.Add(new ItemAmount { item = slot.item.DeepCloneItem(), amount = part });
                amount -= part;
                slot.amount -= part;
                changed.Add(slot);
                if (slot.amount > 0) continue;
                slot.item = new NormalItem(0);
                slot.id = 0;
            }
            Show(inventory, id, changed);
        }

        // After every slot is right, so a picture that fails leaves the items whole.
        static void Show(Inventory inventory, int id, List<SlotItemData> changed)
        {
            inventory.NeedToRecalculateAmounts(id);
            foreach (var slot in changed)
            {
                var icons = slot.slot.GetComponentsInChildren<ItemIcon>(true);
                foreach (var icon in icons)
                    if (slot.amount == 0) Remove(icon, slot.slot);
                    else if (icon.item != null && icon.item.ID() == id) icon.UpdateAmount(slot.amount);
                    else icon.Initialize(slot);
                if (icons.Length == 0 && slot.amount > 0) UnityEngine.Object.Instantiate(SingletonBehaviour<Prefabs>.Instance.ItemIcon, slot.slot.transform).Initialize(slot);
            }
            if (changed.Count > 0) inventory.UpdateInventory();
        }

        static void Remove(ItemIcon icon, Slot slot)
        {
            // Unity destroys it only at the end of the frame, and an item may come in before.
            icon.transform.SetParent(null, false);
            UnityEngine.Object.Destroy(icon.gameObject);
            var button = slot.GetComponent<UnityEngine.UI.Selectable>();
            if (button) button.interactable = true;
        }
    }
}
