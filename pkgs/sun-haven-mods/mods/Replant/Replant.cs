using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using PSS;
using Shared;
using UnityEngine;
using Wish;

namespace Replant
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.replant";
        public const string Name = "Replant";

        // It takes seeds out of the save's chests, so it stands or falls as a whole.
        const string Whole = "replanting";
        // Positions count sixths of a tile.
        const int Tile = 6;
        // Seconds after the last cut: the harvest fills the same corner of the screen with what it gave.
        const float Quiet = 2f;

        // Seed is what stood there, 0 for nothing.
        class Bed { internal int Seed; internal Vector2Int At; internal short Scene; internal bool Wet; }

        static Parts parts;
        static ConfigEntry<bool> on, buy, needed, earning;
        static List<Bed> beds;
        // What stayed empty, by message and seed, and since when nothing was added.
        static Dictionary<KeyValuePair<string, int>, int> empty;
        static float since;
        // What went in instead of the same, by why and seed.
        static Dictionary<KeyValuePair<string, int>, int> changed;
        // What was bought for it, by seed.
        static Dictionary<int, Bill> bills;

        class Bill { internal int Seeds, Coins, Orbs, Tickets; }

        void Awake()
        {
            parts = new Parts(Name, Logger);
            beds = new List<Bed>();
            empty = new Dictionary<KeyValuePair<string, int>, int>();
            bills = new Dictionary<int, Bill>();
            changed = new Dictionary<KeyValuePair<string, int>, int>();
            offered = -1;
            on = Config.Bind("Harvest", "Plant again", true, "Harvesting a crop that gives only once plants again, from your bag or any chest, on ground as wet as before. Not when it would no longer ripen.");
            buy = Config.Bind("Harvest", "Buy missing seeds", true, "Seeds you don't have are bought at the price of the shop that sells them, as far as your money goes.");
            needed = Config.Bind("Harvest", "Plant what is needed first", true, "What goes in is what your quests, the museum or a dish you haven't eaten still lack, as much as isn't growing yet. Flowers stay flowers.");
            earning = Config.Bind("Harvest", "Then plant what earns most", true, "With nothing needed, what goes in earns the most a day, as it is or crafted at your stations. Off: the same crop again.");
            parts.Start(Whole, () =>
            {
                Choice.Start();
                Farm.Read("chests.txt");
                Stock.Forget();
                var harmony = new Harmony(Id);
                foreach (var way in new[] { "ReceiveDamage", "Interact" })
                    harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Crop), way)), Parts.Patch(typeof(Plugin), "BeforeHarvest"), Parts.Patch(typeof(Plugin), "AfterHarvest"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Whole, on.Value));
        }

        static void Try(Action action)
        {
            if (parts.Off(Whole)) return;
            try { action(); }
            catch (Exception e)
            {
                parts.TurnOff(Whole, e);
                beds.Clear();
            }
        }

        static void BeforeHarvest(Crop __instance, out Bed __state)
        {
            Bed bed = null;
            Try(() => bed = on.Value ? Look(__instance) : null);
            __state = bed;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Bed Look(Crop crop)
        {
            var at = new Vector2Int(crop.Position.x / Tile, crop.Position.y / Tile);
            var ground = SingletonBehaviour<TileManager>.Instance;
            return crop._seedItem && ground.IsHoedOrWatered(at) ? new Bed { Seed = crop._seedItem.id, At = at, Scene = ScenePortalManager.ActiveSceneIndex, Wet = ground.IsWatered(at) } : null;
        }

        // The game turns the soil back only under a crop that is gone.
        static void AfterHarvest(Bed __state)
        {
            if (__state != null) Try(() => Remember(__state));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Remember(Bed bed)
        {
            if (!SingletonBehaviour<TileManager>.Instance.IsHoedOrWatered(bed.At)) beds.Add(bed);
        }

        void Update()
        {
            parts.Tell();
            if (beds.Count > 0) Try(Plant);
            if (empty.Count + bills.Count + changed.Count > 0 && Time.unscaledTime - since >= Quiet) Try(Tell);
        }

        // A frame later, when the old plant is really gone, and all of a swing at once.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Plant()
        {
            var due = beds.Where(b => b.Scene == ScenePortalManager.ActiveSceneIndex).GroupBy(b => b.Seed).ToList();
            beds.Clear();
            if (!Player.Instance || GameManager.SceneTransitioning) return;
            if (due.Count > 0 && (needed.Value || earning.Value)) Choice.Look();
            foreach (var some in due)
            {
                var here = some.ToList();
                foreach (var pick in needed.Value || earning.Value ? Choice.For(some.Key, here.Count, needed.Value, earning.Value) : new List<Pick> { new Pick { Seed = some.Key, Beds = here.Count } })
                {
                    Plant(pick.Seed, here.Take(pick.Beds).ToList(), pick.Why);
                    here = here.Skip(pick.Beds).ToList();
                }
            }
        }

        // Tilled beds of the farm around the player with nothing on them, from the top down.
        static List<Bed> Free()
        {
            if (!Player.Instance || GameManager.SceneTransitioning || Farm.Of(ScenePortalManager.ActiveSceneName) == null) return new List<Bed>();
            var ground = SingletonBehaviour<TileManager>.Instance;
            var things = SingletonBehaviour<GameManager>.Instance;
            return ground.farmingData.Keys.Where(at => ground.IsHoedOrWatered(at) && !things.HasObjectSubTile(new Vector3Int(at.x * Tile, at.y * Tile, 0))).OrderByDescending(at => at.y).ThenBy(at => at.x)
                .Select(at => new Bed { At = at, Scene = ScenePortalManager.ActiveSceneIndex, Wet = ground.IsWatered(at) }).ToList();
        }

        const float AskEvery = 10f;
        static string[] offer;
        static int offered;
        static float offeredAt;

        // What To Do looks these two up by name: how many free beds, what would go in, what its seeds cost, and the first of them. Null without any, or with nothing to plant.
        public static string[] FreeBeds()
        {
            string[] found = null;
            Try(() => found = Look());
            return found;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string[] Look()
        {
            var beds = Free().Count;
            if (beds == offered && Time.unscaledTime - offeredAt < AskEvery && Time.unscaledTime >= offeredAt) return offer;
            offered = beds;
            offeredAt = Time.unscaledTime;
            offer = null;
            if (beds == 0) return null;
            Choice.Look();
            var picks = Choice.Fill(beds, needed.Value);
            if (picks.Count == 0) return null;
            var bill = new Bill();
            foreach (var pick in picks.GroupBy(p => p.Seed))
            {
                var missing = pick.Sum(p => p.Beds) - Player.Instance.Inventory.GetAmount(pick.Key) - Stock.InChests(pick.Key).Sum(c => c.Value);
                var from = missing > 0 && buy.Value ? Offer(pick.Key) : null;
                if (from == null) continue;
                var times = (missing + from.amount - 1) / from.amount;
                bill.Coins += from.price * times;
                bill.Orbs += from.orbs * times;
                bill.Tickets += from.tickets * times;
            }
            return offer = new[] { picks.Sum(p => p.Beds).ToString(), string.Join(", ", picks.Select(p => p.Beds + " " + Named(p.Seed) + " " + p.Why).ToArray()), Cost(bill), picks[0].Seed.ToString() };
        }

        public static void PlantFree() { Try(Fill); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Fill()
        {
            offeredAt = float.MinValue;
            offered = -1;
            var here = Free();
            if (here.Count == 0) return;
            Choice.Look();
            foreach (var pick in Choice.Fill(here.Count, needed.Value))
            {
                Plant(pick.Seed, here.Take(pick.Beds).ToList(), pick.Why);
                here = here.Skip(pick.Beds).ToList();
            }
        }

        static void Plant(int seed, List<Bed> here, string why)
        {
            if (!Ripens(seed))
            {
                Empty("too late in the season", seed, here.Count);
                return;
            }
            // Once it is loaded the game plants without a wait.
            Database.GetData(seed, (ItemData item) => Try(() => Sow(seed, item, here, why)), () => { });
        }

        internal static bool Ripens(int seed)
        {
            CropInfo crop;
            if (!SingletonBehaviour<ItemInfoDatabase>.Instance.cropInfos.TryGetValue(seed, out crop) || crop.cropStages.Length == 0) return false;
            var left = Seasons.Left(crop.seasons);
            return left == null || left >= Seasons.Growing(crop);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Sow(int seed, ItemData data, List<Bed> here, string why)
        {
            here = here.Where(b => b.Scene == ScenePortalManager.ActiveSceneIndex).ToList();
            if (here.Count == 0) return;
            var seeds = Supply.Take(seed, here.Count);
            if (buy.Value && Supply.Sum(seeds) < here.Count)
            {
                var bought = Buy(seed, here.Count - Supply.Sum(seeds));
                if (bought > 0) seeds.Add(new ItemAmount { item = data.GenerateItemFromShop(), amount = bought });
            }
            var left = Supply.Sum(seeds);
            // What can't be had after all makes way for the same again.
            if (left < here.Count && why != null && here[0].Seed != 0) Plant(here[0].Seed, here.Skip(left).ToList(), null);
            else if (left < here.Count) Empty("no seeds left", seed, here.Count - left);
            var sown = 0;
            try
            {
                foreach (var bed in here.Take(left).ToList())
                    if (Sow(bed, seed))
                    {
                        left--;
                        sown++;
                    }
            }
            finally
            {
                if (left > 0) Supply.Land(seeds[0].item, left);
            }
            if (why != null && sown > 0) Count(changed, why, seed, sown);
        }

        // At the cheapest price a shop has it at today, paid as at its counter. How many it bought.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Buy(int seed, int missing)
        {
            var offer = Offer(seed);
            if (offer == null) return 0;
            var times = (missing + offer.amount - 1) / offer.amount;
            times = Math.Min(times, Affords(offer));
            if (times <= 0) return 0;
            Player.Instance.AddMoneyAndRegisterSource(-offer.price * times, 60101, 1, MoneySource.Exploration);
            Player.Instance.AddOrbsAndRegisterSource(-offer.orbs * times, 60001, 1, MoneySource.Exploration);
            Player.Instance.AddTicketsAndRegisterSource(-offer.tickets * times, 60002, 1, MoneySource.Exploration);
            Bill bill;
            if (!bills.TryGetValue(seed, out bill)) bills[seed] = bill = new Bill();
            bill.Seeds += offer.amount * times;
            bill.Coins += offer.price * times;
            bill.Orbs += offer.orbs * times;
            bill.Tickets += offer.tickets * times;
            since = Time.unscaledTime;
            return offer.amount * times;
        }

        static ShopItemInfo2 Offer(int seed, string table = "")
        {
            var sale = SingletonBehaviour<SaleManager>.Instance;
            return !sale ? null : sale.merchantTables.Where(t => t && InSeason(t.name) && t.name.StartsWith(table, StringComparison.Ordinal)).SelectMany(t => t.startingItems2).Where(i => i.id == seed && Sold(i)).OrderBy(i => (i.price + i.orbs + i.tickets) / (float)i.amount).FirstOrDefault();
        }

        static int Affords(ShopItemInfo2 offer)
        {
            var times = int.MaxValue;
            if (offer.price > 0) times = Math.Min(times, GameSave.Coins / offer.price);
            if (offer.orbs > 0) times = Math.Min(times, GameSave.Orbs / offer.orbs);
            if (offer.tickets > 0) times = Math.Min(times, GameSave.Tickets / offer.tickets);
            return times;
        }

        static bool InStock(int seed) { return Player.Instance.Inventory.GetAmount(seed) > 0 || Stock.InChests(seed).Count > 0; }

        internal static bool AtFarmingStore(int seed) { return Offer(seed, Store) != null; }

        // From the bag, a chest or a shop.
        internal static bool Gets(int seed)
        {
            if (InStock(seed)) return true;
            var offer = buy.Value ? Offer(seed) : null;
            return offer != null && Affords(offer) > 0;
        }

        // What a seed takes of gold, orbs or tickets: bought, or what one at hand would sell for. Below 0 when it is paid in something else.
        internal static float Cost(int seed, int money)
        {
            var offer = InStock(seed) || !buy.Value ? null : Offer(seed);
            if (offer == null) return -1f;
            var cost = new[] { offer.price, offer.orbs, offer.tickets };
            return cost.Where((c, i) => i != money && c > 0).Any() ? -1f : cost[money] / (float)offer.amount;
        }

        // The farming store has a list for each season.
        const string Store = "FarmingStore_";
        static bool InSeason(string table) { return !table.StartsWith(Store, StringComparison.Ordinal) || table.Contains("_" + SingletonBehaviour<DayCycle>.Instance.Season); }

        // For plain money, to this player, as often as they like.
        static bool Sold(ShopItemInfo2 item)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            return !item.isLimited && item.amount > 0 && item.price + item.orbs + item.tickets > 0 && !item.requiredQuest && !item.itemToUseAsCurrency && !item.hasRelationshipRequirement
                && item.characterProgressIDs.All(p => save.GetProgressBoolCharacter(p.progressID)) && item.worldProgressIDs.All(p => save.GetProgressBoolWorld(p.progressID));
        }

        static bool Sow(Bed bed, int seed)
        {
            var ground = SingletonBehaviour<TileManager>.Instance;
            var planted = false;
            ground.Hoe(bed.At, bed.Scene);
            SingletonBehaviour<GameManager>.Instance.SetDecorationSubTile(new Vector3Int(bed.At.x * Tile, bed.At.y * Tile, 0), seed, new byte[0], true, true, true, false, false, 0, plant =>
            {
                planted = true;
                plant.OnPlaced();
            });
            if (!planted) return false;
            if (bed.Wet) ground.Water(bed.At, bed.Scene);
            // Quests count what is planted.
            if (Seeds.onPlant != null) Seeds.onPlant(seed);
            return true;
        }

        internal static string Named(int id)
        {
            ItemSellInfo item;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item) ? LocalizeText.TranslateText(item.keyName, item.name) : "This crop";
        }

        static void Empty(string why, int seed, int beds) { Count(empty, why, seed, beds); }

        static void Count(Dictionary<KeyValuePair<string, int>, int> told, string why, int seed, int beds)
        {
            var what = new KeyValuePair<string, int>(why, seed);
            int already;
            told.TryGetValue(what, out already);
            told[what] = already + beds;
            since = Time.unscaledTime;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Tell()
        {
            var all = empty.ToList();
            empty.Clear();
            var other = changed.ToList();
            changed.Clear();
            var paid = bills.ToList();
            bills.Clear();
            foreach (var one in paid)
            {
                SingletonBehaviour<NotificationStack>.Instance.SendNotification("Bought to plant, " + Cost(one.Value) + ": " + Named(one.Key), one.Key, one.Value.Seeds);
            }
            foreach (var some in other) SingletonBehaviour<NotificationStack>.Instance.SendNotification("Planted " + some.Key.Key + ": " + Named(some.Key.Value), some.Key.Value, some.Value);
            foreach (var some in all) SingletonBehaviour<NotificationStack>.Instance.SendNotification("Not planted, " + some.Key.Key + ": " + Named(some.Key.Value), some.Key.Value, some.Value);
        }

        static string Cost(Bill bill) { return string.Join(", ", new[] { Cost(bill.Coins, "gold"), Cost(bill.Orbs, "orbs"), Cost(bill.Tickets, "tickets") }.Where(c => c != null).ToArray()); }
        static string Cost(int amount, string money) { return amount == 0 ? null : amount.ToString("N0", CultureInfo.InvariantCulture) + " " + money; }
    }
}
