using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using PSS;
using Shared;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace MuseumMarks
{
    // One of the museum's displays: what each of its slots takes.
    class Display
    {
        internal struct Want { internal int Slot, Item, Count; }
        internal string Progress;
        internal readonly List<Want> Wants = new List<Want>();
    }

    [BepInPlugin(Id, Name, "1.0.0")]
    // Loads after it, so its tooltip is there to change.
    [BepInDependency("com.hiccups.sunhaven.qolfixes", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.museummarks";
        public const string Name = "Museum Marks";
        public const string MarkName = "MuseumMark";

        const string Marking = "marking what the museum needs";
        const string Tooltip = "hiding Already donated";
        const float LookEvery = 2f, AnswerWithin = 15f;

        static Parts parts;
        static FieldInfo inventoryPanel;

        // By the item id the display is placed as. Null until a world is loaded.
        static Dictionary<int, Display> displays;
        static Queue<int> unread;
        static int asked;
        static float giveUp, nextLook;
        static HashSet<int> needed;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            displays = null;
            unread = new Queue<int>();
            asked = 0;
            nextLook = 0f;
            needed = new HashSet<int>();
            var harmony = new Harmony(Id);
            parts.Start(Marking, () =>
            {
                inventoryPanel = Parts.Need(AccessTools.DeclaredField(typeof(Inventory), "_inventoryPanel"));
                var initialize = AccessTools.DeclaredMethod(typeof(ItemIcon), "Initialize", new[] { typeof(Item), typeof(int), typeof(Slot), typeof(int) });
                harmony.Patch(Parts.Need(initialize), postfix: Parts.Patch(typeof(Plugin), "AfterInitialize"));
            });
            var other = AccessTools.TypeByName("HiccupsQOLFixes.Features.MuseumTooltip");
            if (other != null)
                parts.Start(Tooltip, () => harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(other, "Status")), postfix: Parts.Patch(typeof(Plugin), "AfterStatus")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Marking) + ", " + parts.State(Tooltip, other != null));
        }

        static void AfterStatus(ref string __result)
        {
            if (__result != null && __result.Contains("Already donated")) __result = "";
        }

        static void AfterInitialize(ItemIcon __instance)
        {
            if (parts.Off(Marking)) return;
            try { Mark(__instance); }
            catch (Exception e) { Fail(e); }
        }

        void Update()
        {
            parts.Tell();
            if (parts.Off(Marking)) return;
            try { Look(); }
            catch (Exception e) { Fail(e); }
        }

        static void Fail(Exception why)
        {
            parts.TurnOff(Marking, why);
            needed.Clear();
            try { MarkAll(); }
            catch (Exception) { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            var world = save ? save.CurrentWorld : null;
            if (world == null || !Player.Instance || !SceneSettingsManager.Instance) return;
            if (displays == null) FindDisplays();
            if (asked != 0 && Time.unscaledTime < giveUp) return;
            asked = 0;
            if (unread.Count > 0)
            {
                Read(unread.Dequeue());
                return;
            }
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            if (displays.Count == 0) throw new InvalidOperationException("no display found in the museum");
            var now = Needed(save, world);
            if (now.SetEquals(needed)) return;
            needed = now;
            MarkAll();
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
                catch (Exception e) { Fail(e); }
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

        static HashSet<int> Needed(GameSave save, WorldData world)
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

            var wanted = new HashSet<int>();
            foreach (var display in displays)
            {
                if (save.GetProgressBoolWorld(display.Value.Progress)) continue;
                ChestData chest;
                if (given.TryGetValue(display.Key, out chest) && chest == null) continue;
                foreach (var want in display.Value.Wants)
                    if (Given(chest, want) < want.Count) wanted.Add(want.Item);
            }
            return wanted;
        }

        static int Given(ChestData chest, Display.Want want)
        {
            InventoryItemData item;
            if (chest == null || chest.items == null || !chest.items.TryGetValue((short)want.Slot, out item)) return 0;
            return item != null && item.Item != null && item.Item.ID() == want.Item ? item.Amount : 0;
        }

        static void MarkAll()
        {
            foreach (var icon in UnityEngine.Object.FindObjectsOfType<ItemIcon>(true)) Mark(icon);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Mark(ItemIcon icon)
        {
            var on = icon.item != null && needed.Contains(icon.item.ID());
            var mark = icon.transform.Find(MarkName);
            if (mark) mark.gameObject.SetActive(on);
            else if (on) Draw(icon);
        }

        static void Draw(ItemIcon icon)
        {
            var mark = new GameObject(MarkName, typeof(RectTransform), typeof(Image));
            var place = mark.GetComponent<RectTransform>();
            place.SetParent(icon.transform, false);
            // Top left: the amount is at the bottom, the hotbar's number top right.
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0f, 1f);
            place.anchoredPosition = new Vector2(1f, -1f);
            place.sizeDelta = new Vector2(Badge.Width, Badge.Height);
            var image = mark.GetComponent<Image>();
            image.sprite = Badge.Sprite;
            // The icon under it keeps its clicks and tooltip.
            image.raycastTarget = false;
        }
    }
}
