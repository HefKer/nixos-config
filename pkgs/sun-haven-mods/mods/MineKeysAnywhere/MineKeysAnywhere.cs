using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace MineKeysAnywhere
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.minekeysanywhere";
        public const string Name = "Mine Keys Anywhere";

        const string Keys = "using mine keys from the bag";
        const string More = "more rusty keys";
        const string Kept = "keeping rusty keys";
        const string Far = "using keys from your chests";
        const string Elves = "paying for the Nel'Vari mines from your chests";
        const int Rusty = 1250;
        // Copper up to glorite. The next id is the king's key, for a gate outside the floors.
        const int LastKey = 1256;

        static Parts parts;
        static ConfigEntry<bool> more, keep, stored;
        static FieldInfo rocks;
        static FieldInfo requiredKey, requiredKeys, kingsLostKey, mineGate, nextPortal;
        static MethodInfo useRusty, useReal;
        static bool leaving, arriving;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            leaving = arriving = false;
            more = Config.Bind("Rusty keys", "More than one per floor", true,
                "A floor goes on dropping rusty keys, each as rare as the first. Off: one per floor, as in the game.");
            keep = Config.Bind("Rusty keys", "Keep them", true,
                "Rusty keys stay in your bag until you use them. Off: the game takes them in every new area, the next mine floor included.");
            stored = Config.Bind("Keys", "From your chests", true,
                "A locked chest, a mine gate or Wilt at the Nel'Vari mines takes its key out of your chests, on any farm, when you have none with you. Off: only keys in the bag count, as in the game.");
            parts.Start(Far, () => FromChests.Start(new Harmony(Id)));
            parts.Start(Elves, () => FromChests.StartTrips(new Harmony(Id)));
            parts.Start(Kept, () =>
            {
                var harmony = new Harmony(Id);
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Inventory), "RemoveAll", new[] { typeof(int) })), Parts.Patch(typeof(Plugin), "BeforeRemoveAll"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Player), "Initialize")), Parts.Patch(typeof(Plugin), "BeforeArriving"), finalizer: Parts.Patch(typeof(Plugin), "AfterArriving"));
            });
            parts.Start(More, () =>
            {
                rocks = Parts.Need(AccessTools.DeclaredField(typeof(MineGenerator2), "rustykeyAttempts"));
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(MineGenerator2), "SpawnRustyKey")), postfix: Parts.Patch(typeof(Plugin), "AfterRustyKey"));
            });
            parts.Start(Keys, () =>
            {
                requiredKey = Parts.Need(AccessTools.DeclaredField(typeof(MineLock), "requiredKey"));
                requiredKeys = Parts.Need(AccessTools.DeclaredField(typeof(MineLock), "requiredKeys"));
                kingsLostKey = Parts.Need(AccessTools.DeclaredField(typeof(MineLock), "kingsLostKey"));
                mineGate = Parts.Need(AccessTools.DeclaredField(typeof(MineLock), "mineGate"));
                nextPortal = Parts.Need(AccessTools.DeclaredField(typeof(Cart), "nextScenePortal"));
                useRusty = Parts.Need(AccessTools.DeclaredMethod(typeof(MineLock), "UnlockWithRustyKey"));
                useReal = Parts.Need(AccessTools.DeclaredMethod(typeof(MineLock), "UnlockWithActualKey"));
                var harmony = new Harmony(Id);
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(MineGate), "Open")), prefix: Parts.Patch(typeof(Plugin), "BeforeGateOpens"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(ItemIcon), "ClickIcon")), prefix: Parts.Patch(typeof(Plugin), "BeforeClick"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Keys) + ", " + parts.State(More, more.Value) + ", " + parts.State(Kept, keep.Value) + ", " + parts.State(Far, stored.Value) + ", " + parts.State(Elves, Trips));
        }

        void Update() { parts.Tell(); }

        internal static bool Stored { get { return stored.Value && !parts.Off(Far); } }
        internal static bool Trips { get { return Stored && !parts.Off(Elves); } }
        internal static void NoTrips(Exception e) { parts.TurnOff(Elves, e); }
        internal static void NotStored(Exception e) { parts.TurnOff(Far, e); }
        internal static void Say(string text) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(text); }

        static void BeforeArriving() { arriving = true; }
        static void AfterArriving() { arriving = false; }
        static bool BeforeRemoveAll(int id) { return !arriving || id != Rusty || !keep.Value; }

        // The game counts rocks up to a key, better odds with each, and stops at a floor's first.
        static void AfterRustyKey(MineGenerator2 __instance)
        {
            if (parts.Off(More) || !more.Value) return;
            try { Again(__instance); }
            catch (Exception e) { parts.TurnOff(More, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Again(MineGenerator2 floor)
        {
            rocks.SetValue(floor, 0f);
            SingletonBehaviour<GameSave>.Instance.SetProgressBoolCharacter("droppedRustyKey" + floor.tier, false);
        }

        // The gate's opening runs for seconds and would outlive the floor being left. Next time it is simply open.
        static bool BeforeGateOpens() { return !leaving; }

        // False replaces what the game does on a right click: picking one up.
        static bool BeforeClick(ItemIcon __instance, UIMoveType uiMoveType)
        {
            if (parts.Off(Keys) || uiMoveType != UIMoveType.Open) return true;
            try { return !Use(__instance); }
            catch (Exception e)
            {
                parts.TurnOff(Keys, e);
                return true;
            }
        }

        // True when the click was for the gate, even if the key doesn't fit it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Use(ItemIcon icon)
        {
            var player = Player.Instance;
            if (icon.droppedItemThisFrame || !icon.itemData || icon.itemData.id < Rusty || icon.itemData.id > LastKey) return false;
            // Shift moves the key, and with a chest open or an item in hand the click is about sorting.
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Inventory.CurrentItemIcon || ItemIcon.ExternalInventory) return false;
            if (!player || !icon.slot || !ReferenceEquals(icon.slot.inventory, player.Inventory)) return false;
            var floor = MineGenerator2.Instance;
            var gate = floor ? Lock() : null;
            if (!gate) return false;
            // The game drops a second click in the same frame by this too.
            icon.droppedItemThisFrame = true;
            if (GameManager.SceneTransitioning || Cutscene.Active || player.InMineCart) return true;

            if (!Unlocked(floor.Tier) && !Unlocked("Temp" + floor.Tier))
            {
                var refusal = Refusal(icon.itemData.id, gate, floor);
                if (refusal != null)
                {
                    SingletonBehaviour<NotificationStack>.Instance.SendNotification(refusal, 0, 0, false, true);
                    return true;
                }
                leaving = true;
                try { (icon.itemData.id == Rusty ? useRusty : useReal).Invoke(gate, null); }
                finally { leaving = false; }
            }
            if (!Ride(floor)) ((MineGate)mineGate.GetValue(gate)).Open();
            return true;
        }

        internal static bool TakesRusty { get { return MineGenerator2.Instance && MineGenerator2.Instance.canDropRustyKey; } }

        // The key a closed gate of the floors takes now, and how many. A rusty one where the lasting key has to wait for the floor above.
        internal static bool Fits(MineLock gate, out int key, out int count)
        {
            key = count = 0;
            var floor = MineGenerator2.Instance;
            if (parts.Off(Keys) || !floor || (bool)kingsLostKey.GetValue(gate) || Unlocked(floor.Tier) || Unlocked("Temp" + floor.Tier)) return false;
            key = Waits(floor) == 0 ? (int)requiredKey.GetValue(gate) : Rusty;
            count = key == Rusty ? 1 : (int)requiredKeys.GetValue(gate);
            return key != Rusty || TakesRusty;
        }

        static MineLock Lock()
        {
            foreach (var gate in UnityEngine.Object.FindObjectsOfType<MineLock>())
                if (!(bool)kingsLostKey.GetValue(gate) && (MineGate)mineGate.GetValue(gate)) return gate;
            return null;
        }

        static bool Unlocked(string floor)
        {
            return SingletonBehaviour<GameSave>.Instance.GetProgressBoolWorld("minesUnlock" + floor);
        }

        // The gate's own rules, null when the key opens it.
        static string Refusal(int key, MineLock gate, MineGenerator2 floor)
        {
            var fits = (int)requiredKey.GetValue(gate);
            if (key == Rusty) return floor.canDropRustyKey ? null : "Rusty keys don't open this gate. It takes: " + ItemName(fits);
            if (key != fits) return "This gate takes: " + ItemName(fits);
            var count = (int)requiredKeys.GetValue(gate);
            if (!Player.Instance.Inventory.HasEnough(fits, count)) return "This gate takes " + count + "x " + ItemName(fits);
            var above = Waits(floor);
            return above == 0 ? null : "Open floor " + (above > 50 ? above - 50 : above) + " with its own key first, rusty keys last a day";
        }

        // A lasting key works only below a floor that is open for good: the one to open first, 0 for none.
        static int Waits(MineGenerator2 floor)
        {
            if (floor.tier == 1 || floor.tier == 51) return 0;
            var above = string.IsNullOrWhiteSpace(floor.room) ? floor.tier - 1 : floor.tier;
            return Unlocked(above.ToString()) ? 0 : above;
        }

        internal static string ItemName(int id)
        {
            var item = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
            return LocalizeText.TranslateText(item.keyName, item.name);
        }

        // Sends the player off in the floor's cart, as its own menu does. False when there is no ride.
        static bool Ride(MineGenerator2 floor)
        {
            Cart cart = null;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Cart>())
                if ((ScenePortalSpot)nextPortal.GetValue(c)) cart = c;
            if (!cart) return false;

            var deep = floor.tier > 50;
            var number = deep ? floor.tier - 50 : floor.tier;
            var treasure = !deep && number % 10 == 0 && string.IsNullOrWhiteSpace(floor.room);
            var room = Cart.currentRoom;
            if (UIHandler.InventoryOpen) UIHandler.Instance.CloseInventory();
            Player.Instance.UnMount();
            if (treasure && number == 50) cart.StartRideNorth("MineBoss");
            else if (treasure) cart.StartRideNorth("Mines" + number + "A", number);
            else cart.StartRideNorth((deep ? "Glorite" : "") + "Mines" + (number + 1), floor.tier + 1);
            if (Player.Instance.InMineCart || GameManager.SceneTransitioning) return true;
            Cart.currentRoom = room;
            return false;
        }
    }
}
