using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;
using ZeroFormatter;

namespace ChestTerminal
{
    // A shipping portal: one around the player, or one the save holds on another farm. What lies in it is paid overnight.
    class Portal
    {
        // As many as every portal in the game has. One emptied overnight is saved without any.
        const short SlotCount = 30;

        static FieldInfo inventory, state;

        readonly FarmSellingCrate live;
        readonly DecorationPositionData far;

        Portal(FarmSellingCrate live, DecorationPositionData far)
        {
            this.live = live;
            this.far = far;
        }

        internal static void Start()
        {
            inventory = Parts.Need(AccessTools.DeclaredField(typeof(FarmSellingCrate), "sellingInventory"));
            state = Parts.Need(AccessTools.DeclaredField(typeof(FarmSellingCrate), "data"));
        }

        internal static List<Portal> All()
        {
            var here = Object.FindObjectsOfType<FarmSellingCrate>().Where(c =>
            {
                var data = (PortalData)state.GetValue(c);
                return data != null && !data.inUse && data.chests.ContainsKey(LobbySettings.MySharedID);
            }).Select(c => new Portal(c, null)).ToList();
            var kinds = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos;
            return here.Concat(Farm.Far(i => kinds.ContainsKey(i) && kinds[i].decorationType == DecorationType.SellingPortal).Select(p => new Portal(null, p.Value)).Where(p => p.Read() != null)).ToList();
        }

        Inventory Slots { get { return (Inventory)inventory.GetValue(live); } }

        // Null for one that can't be read.
        PortalData Read()
        {
            PortalData data = null;
            if (Decoration.DeserializeMeta(far.meta, ref data)) return data.chests == null ? null : data;
            // Never opened.
            return far.meta == null || far.meta.Length == 0 ? new PortalData() : null;
        }

        static Dictionary<short, InventoryItemData> Items(PortalData data)
        {
            ChestData mine;
            var items = data.chests.TryGetValue(LobbySettings.MySharedID, out mine) && mine.items != null ? new Dictionary<short, InventoryItemData>(mine.items) : new Dictionary<short, InventoryItemData>();
            for (short i = 0; i < SlotCount; i++)
                if (!items.ContainsKey(i)) items[i] = new InventoryItemData { Item = new NormalItem(0), Amount = 0 };
            return items;
        }

        // Everything in the portals, by item.
        internal static Dictionary<int, int> Held()
        {
            return All().SelectMany(p => p.live ? (p.Slots.Items ?? new List<SlotItemData>()).Select(s => new KeyValuePair<int, int>(s.id, s.amount)) : Items(p.Read()).Values.Where(Farm.Full).Select(s => new KeyValuePair<int, int>(s.Item.ID(), s.Amount)))
                .Where(s => s.Key > 0 && s.Value > 0).GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.Sum(s => s.Value));
        }

        internal int Room(int id)
        {
            if (live) return Shared.Slots.Room(Slots, id);
            var stack = Shared.Slots.Stack(id);
            return Items(Read()).Values.Sum(s => !Farm.Full(s) ? stack : s.Item.ID() == id ? System.Math.Max(0, stack - s.Amount) : 0);
        }

        // `amount` becomes what is still without a place, right even if this throws.
        internal void Add(Item item, ref int amount)
        {
            if (live)
            {
                Shared.Slots.Add(Slots, item, ref amount);
                live.SaveMeta();
                live.SendNewMeta(live.meta);
                return;
            }
            var data = Read();
            var items = Items(data);
            var left = Farm.Fill(items, item, amount);
            var chests = new Dictionary<ulong, ChestData>(data.chests);
            chests[LobbySettings.MySharedID] = new ChestData { items = items };
            var written = ZeroFormatterSerializer.Serialize(new PortalData { inUse = data.inUse, chests = chests });
            // The portal is only replaced by what reads back the same.
            PortalData back = null;
            if (!Decoration.DeserializeMeta(written, ref back) || back.chests == null || !chests.All(c => back.chests.ContainsKey(c.Key) && Farm.Same(back.chests[c.Key].items, c.Value.items)))
                throw new InvalidDataException("a portal didn't read back as written");
            far.meta = written;
            amount = left;
        }
    }
}
