using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Shared;
using UnityEngine.Events;
using Wish;

namespace CraftFromAnyFarm
{
    // While the game looks at or takes a price in items, the bag counts as the bag and every chest in reach.
    static class Paying
    {
        // From here on ids are money and kinds of fish, which no chest holds, but for bottle caps and doubloons.
        const int NotItems = 60000, FirstCoin = 60013, LastCoin = 60015;

        static FieldInfo chestData;
        static int prices;
        static bool asking;

        internal static void Start(Harmony harmony)
        {
            prices = 0;
            asking = false;
            chestData = Parts.Need(AccessTools.DeclaredField(typeof(Chest), "data"));
            var priced = new[]
            {
                AccessTools.DeclaredMethod(typeof(RepairSign), "CanRepair"),
                AccessTools.DeclaredMethod(typeof(RepairSign), "UnlockBuilding"),
                AccessTools.DeclaredMethod(typeof(Shop), "BuyItem", new[] { typeof(ShopItemInfo2), typeof(int) }),
                AccessTools.DeclaredMethod(typeof(BuyableItem), "LateUpdate"),
                AccessTools.DeclaredMethod(typeof(CustomCurrencyMoneyUI), "LateUpdate"),
                AccessTools.DeclaredMethod(typeof(CommunityTokenMoneyUI), "LateUpdate"),
                AccessTools.DeclaredMethod(typeof(CarnivalShopMoneyUI), "LateUpdate"),
                // Gerald's tickets into the Withergate mines.
                AccessTools.DeclaredMethod(typeof(GeraldMinesCutscene), "CheckHasKey"),
                AccessTools.DeclaredMethod(typeof(GeraldMinesCutscene), "DetermineMineSize"),
            }.Select(m => Parts.Need(m)).ToList();
            var sign = Parts.Need(AccessTools.DeclaredMethod(typeof(RepairSign), "Interact"));
            var griffon = Parts.Need(AccessTools.DeclaredMethod(typeof(Griffon), "Interact"));
            var talk = Parts.Need(AccessTools.DeclaredMethod(typeof(DialogueController), "PushDialogue", new[] { typeof(DialogueNode), typeof(UnityAction), typeof(bool), typeof(bool) }));
            var amount = Parts.Need(AccessTools.DeclaredMethod(typeof(Inventory), "GetAmount", new[] { typeof(int) }));
            var remove = Parts.Need(AccessTools.DeclaredMethod(typeof(Inventory), "RemoveItem", new[] { typeof(int), typeof(int), typeof(int) }));
            foreach (var method in priced) harmony.Patch(method, Parts.Patch(typeof(Paying), "BeforePrice"), finalizer: Parts.Patch(typeof(Paying), "AfterPrice"));
            harmony.Patch(sign, Parts.Patch(typeof(Paying), "BeforeSign"));
            harmony.Patch(griffon, Parts.Patch(typeof(Paying), "BeforeGriffon"), finalizer: Parts.Patch(typeof(Paying), "AfterGriffon"));
            harmony.Patch(talk, Parts.Patch(typeof(Paying), "BeforeTalk"));
            harmony.Patch(amount, postfix: Parts.Patch(typeof(Paying), "AfterAmount"));
            harmony.Patch(remove, Parts.Patch(typeof(Paying), "BeforeRemove"));
        }

        static void BeforeSign() { Plugin.Try(Plugin.Look); }
        static void BeforePrice() { prices++; }
        static void AfterPrice() { prices--; }

        static void BeforeGriffon()
        {
            Plugin.Try(Plugin.Look);
            asking = true;
            prices++;
        }

        static void AfterGriffon()
        {
            asking = false;
            prices--;
        }

        // It takes its berry only once an answer is picked.
        static void BeforeTalk(DialogueNode dialogue)
        {
            if (!asking || dialogue == null || dialogue.responses == null) return;
            foreach (var response in dialogue.responses.Values.Where(r => r.action != null))
            {
                var fly = response.action;
                response.action = () =>
                {
                    prices++;
                    try { fly(); }
                    finally { prices--; }
                };
            }
        }

        static bool Storable(int id) { return id < NotItems || id >= FirstCoin && id <= LastCoin; }

        static bool Counts(Inventory inventory, int id)
        {
            return prices > 0 && Storable(id) && Plugin.Pays && Player.Instance && ReferenceEquals(inventory, Player.Instance.Inventory);
        }

        static void AfterAmount(Inventory __instance, int id, ref int __result)
        {
            if (!Counts(__instance, id)) return;
            var more = 0;
            Plugin.Try(() =>
            {
                Plugin.Recount();
                more = Elsewhere(id);
            });
            __result += more;
        }

        // The bag gives what it has afterwards, as ever.
        static void BeforeRemove(Inventory __instance, int id, int amount)
        {
            if (!Counts(__instance, id)) return;
            Plugin.Try(() =>
            {
                var outer = prices;
                prices = 0;
                try { Take(id, amount - __instance.GetAmount(id)); }
                finally { prices = outer; }
            });
        }

        static void Take(int id, int lacking)
        {
            foreach (var chest in Chests().ToList())
            {
                if (lacking <= 0) return;
                var taken = chest.RemoveItem(id, lacking).Sum(t => t.amount);
                lacking -= taken;
                Chest live;
                if (taken > 0 && GameManager.Multiplayer && ChestManager.associatedChests.TryGetValue(chest, out live)) live.UpdateChestForMultiplayer();
            }
        }

        internal static int Elsewhere(int id) { return Storable(id) && Plugin.Pays ? Chests().Sum(c => c.GetAmount(id)) : 0; }

        static IEnumerable<Inventory> Chests() { return ChestManager.inventories.Where(Usable).Concat(Plugin.FarChests); }

        static bool Usable(Inventory inventory)
        {
            Chest chest;
            var data = inventory && ChestManager.associatedChests.TryGetValue(inventory, out chest) ? (ChestData)chestData.GetValue(chest) : null;
            // A chest just placed or loading has no slots yet.
            return inventory && inventory.Items != null && (data == null || data.name == null || !data.name.EndsWith(Farm.Excluded, StringComparison.Ordinal));
        }
    }
}
