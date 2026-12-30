using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using PSS;
using Shared;
using UnityEngine;
using Wish;

namespace ItemMarks
{
    // One of the museum's displays: what each of its slots takes.
    class Display
    {
        internal struct Want { internal int Slot, Item, Count; }
        internal string Progress;
        internal readonly List<Want> Wants = new List<Want>();
    }

    static class Museum
    {
        const float LookEvery = 2f, AnswerWithin = 15f;

        static FieldInfo inventoryPanel;

        // By the item id the display is placed as. Null until a world is loaded.
        static Dictionary<int, Display> displays;
        static Queue<int> unread;
        static int asked;
        static float giveUp, nextLook;

        internal static void Start()
        {
            displays = null;
            unread = new Queue<int>();
            asked = 0;
            nextLook = 0f;
            inventoryPanel = Parts.Need(AccessTools.DeclaredField(typeof(Inventory), "_inventoryPanel"));
        }

        // What the museum still needs, null while that is unknown or was just looked up.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Dictionary<int, int> Look()
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            var world = save ? save.CurrentWorld : null;
            if (world == null || !Player.Instance || !SceneSettingsManager.Instance) return null;
            if (displays == null) FindDisplays();
            if (asked != 0 && Time.unscaledTime < giveUp) return null;
            asked = 0;
            if (unread.Count > 0)
            {
                Read(unread.Dequeue());
                return null;
            }
            if (Time.unscaledTime < nextLook) return null;
            nextLook = Time.unscaledTime + LookEvery;
            if (displays.Count == 0) throw new InvalidOperationException("no display found in the museum");
            return Needed(save, world);
        }

        static void FindDisplays()
        {
            displays = new Dictionary<int, Display>();
            var ids = new HashSet<int>();
            foreach (var scene in SceneSettingsManager.Instance.sceneDictionary)
                if (IsMuseum(scene.Key))
                    foreach (var spots in new[] { scene.Value.prePlacedDecorations, scene.Value.prePlacedDecorationsExtra, scene.Value.prePlacedDecorationsExtra2 })
                        if (spots != null)
                            foreach (var spot in spots)
                                if (spot.id > 0 && ids.Add(spot.id)) unread.Enqueue(spot.id);
        }

        static bool IsMuseum(int scene)
        {
            SceneSettings settings;
            if (!SceneSettingsManager.Instance.sceneDictionary.TryGetValue(scene, out settings) || !settings || settings.sceneName == null) return false;
            return settings.sceneName == "Aquarium" || settings.sceneName.IndexOf("Museum", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // One at a time: each loads a prefab from disk, and some never get an answer.
        static void Read(int id)
        {
            asked = id;
            giveUp = Time.unscaledTime + AnswerWithin;
            Database.GetData<ItemData>(id, item =>
            {
                if (asked == id) asked = 0;
                try { Add(id, item); }
                catch (Exception e) { Plugin.Fail(Plugin.Museum, e); }
            }, () =>
            {
                if (asked == id) asked = 0;
            });
        }

        static void Add(int id, ItemData item)
        {
            var placeable = item ? item.useItem as Placeable : null;
            var monster = placeable ? placeable.Decoration as HungryMonster : null;
            if (!monster || monster.bundleType != BundleType.MuseumBundle || !monster.progressTokenWhenFull) return;
            var display = new Display { Progress = monster.progressTokenWhenFull.progressID };
            var slots = ((Transform)inventoryPanel.GetValue(monster.sellingInventory)).GetComponentsInChildren<Slot>(true);
            for (var i = 0; i < slots.Length; i++)
            {
                var slot = slots[i];
                if (!slot.gameObject.activeSelf || !slot.onlyAcceptSpecificItem || slot.serializedItemToAccept == null) continue;
                display.Wants.Add(new Display.Want { Slot = i, Item = slot.serializedItemToAccept.id, Count = slot.onlyAcceptSingleItem ? 1 : slot.numberOfItemToAccept });
            }
            displays[id] = display;
        }

        internal static List<KeyValuePair<string, int[]>> Slots()
        {
            return displays.SelectMany(d => d.Value.Wants.Select(w => new KeyValuePair<string, int[]>(d.Value.Progress, new[] { d.Key, w.Slot, w.Item, w.Count }))).ToList();
        }

        // By item, how many are still to give.
        static Dictionary<int, int> Needed(GameSave save, WorldData world)
        {
            var given = new Dictionary<int, ChestData>();
            foreach (var scene in world.Decorations)
                if (IsMuseum(scene.Key))
                    foreach (var placed in scene.Value.Values)
                    {
                        if (!displays.ContainsKey(placed.id)) continue;
                        ChestData chest = null;
                        var saved = placed.meta != null && placed.meta.Length > 0;
                        // Null marks a display that can't be read: better no mark than a wrong one.
                        given[placed.id] = Decoration.DeserializeMeta(placed.meta, ref chest) || !saved ? chest : null;
                    }

            var wanted = new Dictionary<int, int>();
            foreach (var display in displays)
            {
                if (save.GetProgressBoolWorld(display.Value.Progress)) continue;
                ChestData chest;
                if (given.TryGetValue(display.Key, out chest) && chest == null) continue;
                foreach (var want in display.Value.Wants)
                {
                    var lacks = want.Count - Given(chest, want);
                    int others;
                    wanted.TryGetValue(want.Item, out others);
                    if (lacks > 0) wanted[want.Item] = others + lacks;
                }
            }
            return wanted;
        }

        static int Given(ChestData chest, Display.Want want)
        {
            InventoryItemData item;
            if (chest == null || chest.items == null || !chest.items.TryGetValue((short)want.Slot, out item)) return 0;
            return item != null && item.Item != null && item.Item.ID() == want.Item ? item.Amount : 0;
        }
    }
}
