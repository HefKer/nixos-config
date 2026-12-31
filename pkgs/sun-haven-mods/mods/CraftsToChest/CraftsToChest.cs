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

        const string Putting = "putting finished crafts away", Emptying = "emptying bee boxes and nets";
        // How long after collecting a skill's bonus copy may still come out of the table.
        const float BonusWithin = 10f;

        // The game's own names in each kind of thing that hands out goods.
        class Maker
        {
            internal readonly string Part;
            internal readonly FieldInfo Data, Opening;
            internal readonly MethodInfo Open, Bubble;

            internal Maker(Type type, string part)
            {
                Part = part;
                Data = Parts.Need(AccessTools.DeclaredField(type, "craftingData"));
                Opening = Parts.Need(AccessTools.DeclaredField(type, "opening"));
                Open = Parts.Need(AccessTools.DeclaredMethod(type, "OpenRoutine"));
                Bubble = Parts.Need(AccessTools.DeclaredMethod(type, "SetNotificationBubble"));
            }
        }

        // Without a table: from a machine, whose goods land at the player's feet.
        class Collected { internal Decoration Table; internal int Item; internal float Until; internal int Dropped; }

        static Parts parts;
        static ConfigEntry<bool> on, machinesOn;
        static FieldInfo chestData;
        static Maker tables, machines, nets;
        static readonly Dictionary<Decoration, Maker> full = new Dictionary<Decoration, Maker>();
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
            machinesOn = Config.Bind("Machines", "Empty bee boxes and nets", true,
                "Bee boxes, fishing nets and other machines put what they made into a chest in the same area: one that holds it, else one named Storage that takes it. Off: it waits, as in the game.");
            var harmony = new Harmony(Id);
            var dropped = false;
            Action drops = () =>
            {
                if (dropped) return;
                var spawn = Parts.Need(AccessTools.DeclaredMethod(typeof(Pickup), "Spawn", new[]
                {
                    typeof(float), typeof(float), typeof(float), typeof(Item), typeof(int), typeof(bool), typeof(float),
                    typeof(Pickup.BounceAnimation), typeof(float), typeof(float), typeof(bool)
                }));
                harmony.Patch(spawn, prefix: Parts.Patch(typeof(Plugin), "BeforeDrop"));
                dropped = true;
            };
            parts.Start(Putting, () =>
            {
                tables = new Maker(typeof(CraftingTable), Putting);
                drops();
                harmony.Patch(tables.Bubble, postfix: Parts.Patch(typeof(Plugin), "AfterBubble"));
            });
            parts.Start(Emptying, () =>
            {
                machines = new Maker(typeof(CraftingMachine), Emptying);
                nets = new Maker(typeof(FishingNet), Emptying);
                chestData = Parts.Need(AccessTools.DeclaredField(typeof(Chest), "data"));
                Recipes.Read("recipes.txt");
                drops();
                harmony.Patch(machines.Bubble, postfix: Parts.Patch(typeof(Plugin), "AfterMachine"));
                harmony.Patch(nets.Bubble, postfix: Parts.Patch(typeof(Plugin), "AfterNet"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Putting, on.Value) + ", " + parts.State(Emptying, machinesOn.Value));
        }

        // The bubble over a table: shown when a craft finishes, and for finished ones when an area loads.
        static void AfterBubble(CraftingTable __instance) { full[__instance] = tables; }
        static void AfterMachine(CraftingMachine __instance) { full[__instance] = machines; }
        static void AfterNet(FishingNet __instance) { full[__instance] = nets; }

        // What a collected table drops goes to the chests; only what doesn't fit lands on the ground.
        static bool BeforeDrop(float x, float y, float z, Item item, ref int amount)
        {
            if (collected.Count == 0) return true;
            var part = Putting;
            try
            {
                var from = collected.Find(c => c.Item == item.ID() && (ReferenceEquals(c.Table, null) || !parts.Off(Putting) && Time.unscaledTime <= c.Until && At(c.Table, x, y, z)));
                if (from == null) return true;
                if (ReferenceEquals(from.Table, null)) part = Emptying;
                from.Dropped++;
                amount = Store(item, amount, part == Emptying);
                return amount > 0;
            }
            catch (Exception e)
            {
                parts.TurnOff(part, e);
                return true;
            }
        }

        static bool At(Decoration table, float x, float y, float z)
        {
            if (!table) return false;
            var at = table.transform.position;
            return at.y == y && at.z == z && Math.Abs(at.x - x) < 3f;
        }

        void Update()
        {
            parts.Tell();
            foreach (var part in new[] { Putting, Emptying })
            {
                if (parts.Off(part)) continue;
                try { Look(part); }
                catch (Exception e) { parts.TurnOff(part, e); }
            }
            if (Time.unscaledTime >= nextLook) nextLook = Time.unscaledTime + 0.5f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look(string part)
        {
            if (stored.Count > 0) TellStored();
            if (full.Count == 0 || !(part == Putting ? on : machinesOn).Value || Time.unscaledTime < nextLook) return;
            if (!Player.Instance || GameManager.SceneTransitioning) return;
            // Two players' games would each put the same craft away.
            if (GameManager.Multiplayer && !GameManager.Host) return;
            collected.RemoveAll(c => !c.Table || Time.unscaledTime > c.Until);
            foreach (var one in full.Where(f => f.Value.Part == part).ToList())
            {
                var table = one.Key;
                var data = table ? (CraftingTableData)one.Value.Data.GetValue(table) : null;
                if (data == null || data.completeItems == null || data.completeItems.Count == 0) full.Remove(table);
                // A net starts anew each time it is emptied: done while it still works, it would catch ever more.
                else if (part == Emptying && (data.items != null && data.items.Count > 0 || (bool)one.Value.Opening.GetValue(table))) continue;
                else Collect(table, one.Value, data.completeItems);
            }
        }

        static void Collect(Decoration table, Maker maker, IList<ItemAmount> done)
        {
            var machine = maker.Part == Emptying;
            var fits = new HashSet<int>(done.GroupBy(i => i.item.ID()).Where(g => Fits(g, machine)).Select(g => g.Key));
            if (fits.Count == 0) return;
            var take = done.Where(i => fits.Contains(i.item.ID())).ToList();
            var stay = done.Where(i => !fits.Contains(i.item.ID())).ToList();
            var from = fits.ToDictionary(id => id, id => new Collected { Table = machine ? null : table, Item = id, Until = Time.unscaledTime + BonusWithin });
            collected.AddRange(from.Values);
            done.Clear();
            foreach (var item in take) done.Add(item);

            var next = 0;
            var before = 0;
            try
            {
                // The game's own collecting, with its bonuses. In one go: leaving the area halfway would lose the rest.
                var game = (IEnumerator)maker.Open.Invoke(table, null);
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
                maker.Opening.SetValue(table, false);
                throw;
            }
            finally
            {
                // Machines drop nothing later, and other things land at the player's feet too.
                if (machine) collected.RemoveAll(c => from.ContainsValue(c));
                foreach (var item in stay) done.Add(item);
                table.SaveMeta();
                table.SendNewMeta(table.meta);
                foreach (var item in stay) maker.Bubble.Invoke(table, new object[] { item.item, item.amount });
            }
        }

        // With room to spare for the bonuses: a skill can double a craft, two others add one each.
        static bool Fits(IGrouping<int, ItemAmount> crafts, bool machine)
        {
            var most = crafts.Sum(c => machine ? c.amount : 2 * c.amount + 2);
            var room = Chests(crafts.Key, machine).Sum(c => Slots.Room(c.sellingInventory, crafts.Key));
            return room >= most;
        }

        // Plain chests that already hold it, then with `storage` those whose name takes it. A chest someone has open isn't in the game's list.
        static List<Chest> Chests(int item, bool storage)
        {
            var all = ChestManager.associatedChests.Where(c => c.Key && c.Value && c.Value.GetType() == typeof(Chest)).Select(c => c.Value).ToList();
            var chests = all.Where(c => Slots.Holds(c.sellingInventory, item) && (chestData == null || !Storage.Refuses(Title(c), item)));
            if (storage) chests = chests.Concat(all.Where(c => Storage.TakesKind(Title(c), item))).Concat(all.Where(c => Storage.TakesAll(Title(c), item))).Distinct();
            return chests.ToList();
        }

        static string Title(Chest chest)
        {
            var data = (ChestData)chestData.GetValue(chest);
            return data == null ? null : data.name;
        }

        // Returns how many didn't fit.
        static int Store(Item item, int amount, bool storage)
        {
            var id = item.ID();
            foreach (var chest in Chests(id, storage))
            {
                var here = amount;
                Slots.Add(chest.sellingInventory, item, ref amount);
                if (here == amount) continue;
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

        static void TellStored()
        {
            foreach (var line in stored)
                SingletonBehaviour<NotificationStack>.Instance.SendNotification(line.Key, line.Value.Key, line.Value.Value);
            stored.Clear();
        }
    }
}
