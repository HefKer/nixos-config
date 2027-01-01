using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Shared;
using Wish;

namespace MineKeysAnywhere
{
    // Keys lying in the player's chests, on any farm, open locked chests, mine gates and the mines of Nel'Vari as if they were in the bag.
    static class FromChests
    {
        const int Rusty = 1250;
        // What Wilt takes, in the order of his answers.
        static readonly int[] trips = { 1253, 1254, 1255 };
        static FieldInfo key, opening, hasKey;

        internal static void Start(Harmony harmony)
        {
            Farm.Read("chests.txt");
            Stock.Forget();
            key = Parts.Need(AccessTools.DeclaredField(typeof(OneTimeChest), "requiredKey"));
            opening = Parts.Need(AccessTools.DeclaredField(typeof(OneTimeChest), "opening"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(OneTimeChest), "CanOpen")), postfix: Parts.Patch(typeof(FromChests), "AfterCanOpen"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(OneTimeChest), "Interact")), Parts.Patch(typeof(FromChests), "BeforeChest"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(MineLock), "Interact")), Parts.Patch(typeof(FromChests), "BeforeGate"));
        }

        internal static void StartTrips(Harmony harmony)
        {
            hasKey = Parts.Need(AccessTools.DeclaredField(typeof(WiltMinesCutscene), "hasKeyType"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(WiltMinesCutscene), "CheckHasKey")), postfix: Parts.Patch(typeof(FromChests), "AfterAsked"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(WiltMinesCutscene), "DetermineMineSize")), Parts.Patch(typeof(FromChests), "BeforePaying"));
        }

        // His answer for a key stands in red while the bag has none.
        static void AfterAsked(WiltMinesCutscene __instance, int cost, string optionText, int item, int keyType, ref string __result)
        {
            if (!Plugin.Trips) return;
            try
            {
                var has = (bool[])hasKey.GetValue(__instance);
                if (has[keyType] || Stored(item) < cost) return;
                has[keyType] = true;
                // The game's own name for it, before it turned red.
                __result = optionText.Replace("<color=\"red\">", "");
            }
            catch (Exception e) { Plugin.NoTrips(e); }
        }

        // The game takes the key out of the bag next, and nothing where there is none.
        static void BeforePaying(int keyType)
        {
            if (!Plugin.Trips) return;
            try
            {
                var id = trips[keyType];
                if (!InBag(id) && Supply.FromChests(null, id, 1).Count > 0) Plugin.Say("Used the " + Plugin.ItemName(id) + " from your chests");
            }
            catch (Exception e) { Plugin.NoTrips(e); }
        }

        static bool InBag(int id, int amount = 1) { return Player.Instance.Inventory.HasEnough(id, amount); }
        static int Stored(int id) { return Stock.InChests(id).Sum(c => c.Value); }

        // The sign says "Open" instead of "Locked".
        static void AfterCanOpen(OneTimeChest __instance, ref bool __result)
        {
            if (__result || !Plugin.Stored) return;
            try { __result = HasKey(__instance); }
            catch (Exception e) { Plugin.NotStored(e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool HasKey(OneTimeChest chest)
        {
            var needs = (ItemData)key.GetValue(chest);
            return needs && Stored(needs.id) > 0;
        }

        // False when it was opened here: the game would look for the key in the bag.
        static bool BeforeChest(OneTimeChest __instance, int interactType)
        {
            if (interactType != 0 || !Plugin.Stored) return true;
            try { return !Open(__instance); }
            catch (Exception e)
            {
                Plugin.NotStored(e);
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Open(OneTimeChest chest)
        {
            var needs = (ItemData)key.GetValue(chest);
            if (!needs || InBag(needs.id)) return false;
            if ((bool)opening.GetValue(chest)) return true;
            var taken = Supply.FromChests(null, needs.id, 1);
            if (taken.Count == 0) return false;
            try { chest.Open(); }
            catch (Exception)
            {
                Supply.Land(taken);
                throw;
            }
            Plugin.Say("Used the " + Plugin.ItemName(needs.id) + " from your chests");
            return true;
        }

        static void BeforeGate(MineLock __instance, int interactType)
        {
            if (interactType != 0 || !Plugin.Stored) return;
            try { Fetch(__instance); }
            catch (Exception e) { Plugin.NotStored(e); }
        }

        // Into the bag, where the gate's own menu finds it. The lasting key where it would fit, else a rusty one.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Fetch(MineLock gate)
        {
            int id, count;
            if (!Plugin.Fits(gate, out id, out count) || InBag(id, count)) return;
            if (id != Rusty && Player.Instance.Inventory.GetAmount(id) + Stored(id) < count)
            {
                if (!Plugin.TakesRusty || InBag(Rusty)) return;
                id = Rusty;
                count = 1;
            }
            var lacks = count - Player.Instance.Inventory.GetAmount(id);
            // Without room it would end up on the floor, and the gate open for free.
            if (Stored(id) < lacks || Slots.Room(Supply.Bag, id, 0, Supply.BagEnd) < lacks) return;
            Supply.Land(Supply.FromChests(null, id, lacks));
        }
    }
}
