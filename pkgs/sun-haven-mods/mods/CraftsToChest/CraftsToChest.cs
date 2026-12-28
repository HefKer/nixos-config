using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace CraftsToChest
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.craftstochest";
        public const string Name = "Crafts To Chest";

        const string Putting = "putting finished crafts away";
        // How long after collecting a skill's bonus copy may still come out of the table.
        const float BonusWithin = 10f;

        class Collected { internal CraftingTable Table; internal int Item; internal float Until; internal int Dropped; }

        static Parts parts;
        static ConfigEntry<bool> on;
        static FieldInfo craftingData, opening;
        static MethodInfo openRoutine, setBubble;
        static readonly HashSet<CraftingTable> full = new HashSet<CraftingTable>();
        static readonly List<Collected> collected = new List<Collected>();
        // What to tell the player: the text, the item and how many.
        static readonly Dictionary<string, KeyValuePair<int, int>> stored = new Dictionary<string, KeyValuePair<int, int>>();
        static float nextLook;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            full.Clear();
            collected.Clear();
            stored.Clear();
            nextLook = 0f;
            on = Config.Bind("Crafts", "Put finished crafts away", true,
                "A finished craft goes into a chest in the same area that already holds that item. Off: it waits at the table, as in the game.");
            parts.Start(Putting, () =>
            {
                craftingData = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingData"));
                opening = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "opening"));
                openRoutine = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "OpenRoutine"));
                setBubble = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "SetNotificationBubble"));
                var spawn = Parts.Need(AccessTools.DeclaredMethod(typeof(Pickup), "Spawn", new[]
                {
                    typeof(float), typeof(float), typeof(float), typeof(Item), typeof(int), typeof(bool), typeof(float),
                    typeof(Pickup.BounceAnimation), typeof(float), typeof(float), typeof(bool)
                }));
                var harmony = new Harmony(Id);
                harmony.Patch(setBubble, postfix: Parts.Patch(typeof(Plugin), "AfterBubble"));
                harmony.Patch(spawn, prefix: Parts.Patch(typeof(Plugin), "BeforeDrop"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Putting, on.Value));
        }

        // The bubble over a table: shown when a craft finishes, and for finished ones when an area loads.
        static void AfterBubble(CraftingTable __instance) { full.Add(__instance); }

        // What a collected table drops goes to the chests; only what doesn't fit lands on the ground.
        static bool BeforeDrop(float x, float y, float z, Item item, ref int amount)
        {
            if (collected.Count == 0 || parts.Off(Putting)) return true;
            try
            {
                var from = collected.Find(c => c.Item == item.ID() && Time.unscaledTime <= c.Until && At(c.Table, x, y, z));
                if (from == null) return true;
                from.Dropped++;
                amount = Store(item, amount);
                return amount > 0;
            }
            catch (Exception e)
            {
                parts.TurnOff(Putting, e);
                return true;
            }
        }

        static bool At(CraftingTable table, float x, float y, float z)
        {
            if (!table) return false;
            var at = table.transform.position;
            return at.y == y && at.z == z && Math.Abs(at.x - x) < 3f;
        }

        void Update()
        {
            parts.Tell();
            if (parts.Off(Putting)) return;
            try { Look(); }
            catch (Exception e) { parts.TurnOff(Putting, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            if (stored.Count > 0) TellStored();
            if (full.Count == 0 || !on.Value || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 0.5f;
            if (!Player.Instance || GameManager.SceneTransitioning) return;
            // Two players' games would each put the same craft away.
            if (GameManager.Multiplayer && !GameManager.Host) return;
            collected.RemoveAll(c => !c.Table || Time.unscaledTime > c.Until);
            foreach (var table in full.ToList())
            {
                var data = table ? (CraftingTableData)craftingData.GetValue(table) : null;
                if (data == null || data.completeItems == null || data.completeItems.Count == 0) full.Remove(table);
                else Collect(table, data.completeItems);
            }
        }

        static void Collect(CraftingTable table, IList<ItemAmount> done)
        {
            var fits = new HashSet<int>(done.GroupBy(i => i.item.ID()).Where(Fits).Select(g => g.Key));
            if (fits.Count == 0) return;
            var take = done.Where(i => fits.Contains(i.item.ID())).ToList();
            var stay = done.Where(i => !fits.Contains(i.item.ID())).ToList();
            var from = fits.ToDictionary(id => id, id => new Collected { Table = table, Item = id, Until = Time.unscaledTime + BonusWithin });
            collected.AddRange(from.Values);
            done.Clear();
            foreach (var item in take) done.Add(item);

            var next = 0;
            var before = 0;
            try
            {
                // The game's own collecting, with its bonuses. In one go: leaving the area halfway would lose the rest.
                var game = (IEnumerator)openRoutine.Invoke(table, null);
                while (true)
                {
                    before = next < take.Count ? from[take[next].item.ID()].Dropped : 0;
                    if (!game.MoveNext()) break;
                    next++;
                }
            }
            catch (Exception)
            {
                if (done.Count == 0)
                {
                    if (next < take.Count && from[take[next].item.ID()].Dropped > before) next++;
                    stay.AddRange(take.Skip(next));
                }
                // Else the table would never hand out anything again.
                opening.SetValue(table, false);
                throw;
            }
            finally
            {
                foreach (var item in stay) done.Add(item);
                table.SaveMeta();
                table.SendNewMeta(table.meta);
                foreach (var item in stay) setBubble.Invoke(table, new object[] { item.item, item.amount });
            }
        }

        // With room to spare for the bonuses: a skill can double a craft, two others add one each.
        static bool Fits(IGrouping<int, ItemAmount> crafts)
        {
            var most = crafts.Sum(c => 2 * c.amount + 2);
            var room = 0;
            foreach (var chest in Chests(crafts.Key))
                foreach (var slot in chest.sellingInventory.Items) room += Room(slot, crafts.Key);
            return room >= most;
        }

        // Plain chests that already hold it. A chest someone has open isn't in the game's list.
        static List<Chest> Chests(int item)
        {
            return ChestManager.associatedChests
                .Where(c => c.Key && c.Value && c.Value.GetType() == typeof(Chest) && c.Key.Items != null && c.Key.Items.Any(s => s.amount > 0 && s.item.ID() == item))
                .Select(c => c.Value).ToList();
        }

        static int Room(SlotItemData slot, int item)
        {
            var stack = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[item].stackSize;
            if (slot.item.ID() == item) return Math.Max(0, stack - slot.amount);
            return slot.item.ID() == 0 && slot.slot.ValidateItem(item) ? stack : 0;
        }

        // Returns how many didn't fit.
        static int Store(Item item, int amount)
        {
            var id = item.ID();
            foreach (var chest in Chests(id))
            {
                var here = amount;
                var slots = chest.sellingInventory.Items;
                foreach (var slot in slots.Where(s => s.item.ID() == id).Concat(slots.Where(s => s.item.ID() == 0)).ToList())
                {
                    var add = Math.Min(amount, Room(slot, id));
                    if (add <= 0) continue;
                    Add(slot, item, add);
                    amount -= add;
                    if (amount == 0) break;
                }
                if (here == amount) continue;
                chest.sellingInventory.NeedToRecalculateAmounts(id);
                chest.sellingInventory.UpdateInventory();
                chest.UpdateChestForMultiplayer();
                var info = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
                var text = LocalizeText.TranslateText(info.keyName, info.name) + " in " + chest.InteractionPoint.interactionText[0];
                KeyValuePair<int, int> known;
                stored.TryGetValue(text, out known);
                stored[text] = new KeyValuePair<int, int>(id, known.Value + here - amount);
                if (amount == 0) break;
            }
            return amount;
        }

        // Not the game's AddItem: it expects the chest to be open, with its icons on screen.
        static void Add(SlotItemData slot, Item item, int add)
        {
            var isNew = slot.item.ID() == 0;
            if (isNew) slot.item = item.DeepCloneItem();
            slot.id = item.ID();
            slot.amount += add;
            var icons = slot.slot.GetComponentsInChildren<ItemIcon>(true);
            foreach (var icon in icons)
                if (isNew) icon.Initialize(slot);
                else icon.UpdateAmount(slot.amount);
            if (icons.Length == 0) UnityEngine.Object.Instantiate(SingletonBehaviour<Prefabs>.Instance.ItemIcon, slot.slot.transform).Initialize(slot);
        }

        static void TellStored()
        {
            foreach (var line in stored)
                SingletonBehaviour<NotificationStack>.Instance.SendNotification(line.Key, line.Value.Key, line.Value.Value);
            stored.Clear();
        }
    }
}
