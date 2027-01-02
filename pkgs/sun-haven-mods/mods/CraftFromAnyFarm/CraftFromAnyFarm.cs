using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using PSS;
using Shared;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace CraftFromAnyFarm
{
    // A farm's far chests as one more inventory for a crafting table to count and take from.
    public class FarInventory : Inventory
    {
        internal Farm Farm;

        internal void Fill(Dictionary<int, int> held)
        {
            Items = held.Select((h, i) => new SlotItemData(new NormalItem(h.Key), h.Value, i, null)).ToList();
            maxSlots = Items.Count;
        }

        public override List<ItemAmount> RemoveItem(int id, int amount, int slot = 0)
        {
            var taken = Plugin.Take(Farm, id, amount);
            foreach (var item in Items.Where(i => i.id == id)) item.amount -= taken.Sum(t => t.amount);
            NeedToRecalculateAmounts(id);
            return taken;
        }
    }

    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.craftfromanyfarm";
        public const string Name = "Craft From Any Farm";

        const string Prefix = "CraftFromAnyFarm ";
        const string Far = "crafting from other farms";
        // Any table will do: its window has the switch pictures a chest's window lacks.
        const int SomeTable = 10684;

        static Parts parts;
        static readonly Dictionary<Farm, ConfigEntry<bool>> use = new Dictionary<Farm, ConfigEntry<bool>>();
        static readonly List<FarInventory> far = new List<FarInventory>();
        static ConfigEntry<bool> pay;
        static FieldInfo tableUi, chestUi;
        static float lookAgain;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            use.Clear();
            far.Clear();
            lookAgain = 0f;
            foreach (var farm in Farm.All)
                use[farm] = Config.Bind("Crafting", farm.Name.Replace("'", "") + " chests", true, "Crafting anywhere takes from this farm's chests too, and so do repairs, shops and the griffon. The switches in crafting and chest windows change this.");
            pay = Config.Bind("Repairs and shops", "Take from chests", true, "Repairs, shops that take tokens, tickets, bottle caps or other items instead of gold, Gerald's mines and the griffon's berries use the chests around you and of the farms above for what your bag lacks.");
            // It writes to the save, so it stands or falls as a whole.
            parts.Start(Far, () =>
            {
                Farm.Read("chests.txt");
                tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
                chestUi = Parts.Need(AccessTools.DeclaredField(typeof(Chest), "ui"));
                var inventories = Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(CraftingTable), "allInventories"));
                var craft = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "Craft"));
                var open = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "OpenUI"));
                var chest = Parts.Need(AccessTools.DeclaredMethod(typeof(Chest), "Interact"));
                var harmony = new Harmony(Id);
                Paying.Start(harmony);
                harmony.Patch(open, prefix: Parts.Patch(typeof(Plugin), "BeforeCraft"), postfix: Parts.Patch(typeof(Plugin), "AfterOpen"));
                harmony.Patch(craft, prefix: Parts.Patch(typeof(Plugin), "BeforeCraft"));
                harmony.Patch(chest, postfix: Parts.Patch(typeof(Plugin), "AfterChest"));
                harmony.Patch(inventories, postfix: Parts.Patch(typeof(Plugin), "AfterInventories"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Far) + ", " + parts.State("repairs and shops from chests", pay.Value && !parts.Off(Far)));
        }

        void Update() { parts.Tell(); }

        internal static bool Pays { get { return pay.Value && !parts.Off(Far); } }

        internal static void Try(Action action)
        {
            if (parts.Off(Far)) return;
            try { action(); }
            catch (Exception e)
            {
                parts.TurnOff(Far, e);
                far.Clear();
            }
        }

        internal static IEnumerable<Inventory> FarChests { get { return far.Where(f => f && use[f.Farm].Value).Cast<Inventory>(); } }

        static void AfterInventories(List<Inventory> __result) { __result.AddRange(FarChests); }

        // How many of an item a repair can use. For Track Anything, which looks it up by name.
        public static int Reach(int id)
        {
            Recount();
            return Player.Instance.Inventory.GetAmount(id) + Paying.Elsewhere(id);
        }

        // For what asks all the time: far chests don't change while the player is elsewhere.
        internal static void Recount()
        {
            if (Time.unscaledTime >= lookAgain) Try(Look);
        }

        // For Crafting Book, which asks the stations what they could take without opening one.
        public static void Refresh() { Try(Look); }

        // For Item Marks: what a shop would take out of chests besides the bag.
        public static int Stored(int id)
        {
            var more = 0;
            Try(() =>
            {
                Recount();
                more = Paying.Elsewhere(id);
            });
            return more;
        }

        static void BeforeCraft() { Try(Look); }

        // Counts every farm's chests anew.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look()
        {
            lookAgain = Time.unscaledTime + 5f;
            foreach (var old in far.Where(f => f)) UnityEngine.Object.Destroy(old.gameObject);
            far.Clear();
            // Online, others may be at those chests.
            if (GameManager.Multiplayer) return;
            foreach (var farm in Farm.All)
            {
                var held = farm.Count();
                if (held == null) continue;
                var box = new GameObject(Name);
                // Off, so the game's own start of an inventory never runs on it.
                box.SetActive(false);
                var inventory = box.AddComponent<FarInventory>();
                inventory.Farm = farm;
                inventory.Fill(held);
                far.Add(inventory);
            }
        }

        internal static List<ItemAmount> Take(Farm farm, int id, int amount)
        {
            var taken = new List<ItemAmount>();
            Try(() => farm.Take(id, amount, taken));
            return taken;
        }

        static void AfterOpen(CraftingTable __instance)
        {
            Try(() =>
            {
                var like = ((CraftingUI)tableUi.GetValue(__instance)).sortUseNearbyChests;
                // The note's free lines, below its last switch.
                Show(like, like.transform.parent, 13f, " chests", (i, n) => new Vector2(-49.5f, -86f - 15f * i), () => __instance.Initialize(false));
            });
        }

        static void AfterChest(Chest __instance)
        {
            // Its kin (hoppers, feeders, Snaccoons) have other windows.
            if (__instance.GetType() != typeof(Chest)) return;
            Try(() =>
            {
                var ui = (GameObject)chestUi.GetValue(__instance);
                if (!ui || !ui.activeInHierarchy) return;
                Database.GetData(SomeTable, (ItemData item) => Try(() =>
                {
                    var table = ui && item.useItem is Placeable ? ((Placeable)item.useItem).Decoration as CraftingTable : null;
                    if (!table) return;
                    var like = ((CraftingUI)tableUi.GetValue(table)).sortUseNearbyChests;
                    // Along the chest's lower red strip.
                    Show(like, ui.transform, 10f, "", (i, n) => new Vector2(-330f + 250f / n * i, -131f), () => { });
                }), () => { });
            });
        }

        // One switch per farm that has chests elsewhere, so no farm shows before the player has it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Show(Toggle like, Transform parent, float fontSize, string after, Func<int, int, Vector2> at, Action changed)
        {
            var farms = GameManager.Multiplayer ? new List<Farm>() : Farm.All.Where(f => f.HasChests).ToList();
            foreach (var farm in Farm.All)
            {
                var found = parent.Find(Prefix + farm.Name);
                var place = farms.IndexOf(farm);
                if (found) found.gameObject.SetActive(place >= 0);
                if (place < 0) continue;
                var one = farm;
                var toggle = found ? found.GetComponent<Toggle>() : Switches.Add(Prefix + farm.Name, farm.Name + after, like, parent, fontSize, on => Try(() =>
                {
                    use[one].Value = on;
                    changed();
                }));
                toggle.GetComponent<RectTransform>().anchoredPosition = at(place, farms.Count);
                toggle.SetIsOnWithoutNotify(use[farm].Value);
            }
        }
    }
}
