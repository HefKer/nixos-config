using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using UnityEngine;
using Wish;

namespace Replant
{
    // What goes into some of the beds, and why: null for the same as before.
    class Pick { internal int Seed, Beds; internal string Why; }

    // Which crop is of most use now: what is still needed first, then what earns the most.
    static class Choice
    {
        const int FirstMoney = 60000;
        // Less than this over what stood there isn't worth a change.
        const float Better = 1.05f;

        class Sale { internal float Each; internal Craft Craft; }

        // By what they take, the recipes that take nothing else.
        static Dictionary<int, List<Craft>> made;
        static Func<Dictionary<int, int>> museum, feeding;
        static bool looked;

        // As things are for one swing: everything on the farms by kind, prices, and hours the stations have work for.
        static Dictionary<int, int> ground;
        static Dictionary<int, float[]> prices;
        // What each seed costs, which goes through every shop.
        static Dictionary<int, float> costs;
        static Dictionary<int, Sale> sales;
        static Dictionary<int, float> busy;
        static HashSet<int> sown;

        internal static void Start()
        {
            Recipes.Read("recipes.txt");
            looked = false;
            made = Recipes.All.Where(c => !c.Drains && c.Amount > 0 && c.Needs.Count > 0 && c.Needs.All(n => n.Key == c.Needs[0].Key && n.Key < FirstMoney)).GroupBy(c => c.Needs[0].Key).ToDictionary(g => g.Key, g => g.ToList());
        }

        // Before the beds of one swing are shared out.
        internal static void Look()
        {
            if (!looked) museum = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "MuseumWants");
            if (!looked) feeding = Others.Find<Func<Dictionary<int, int>>>("TrackAnything.Plugin", "Feeding");
            looked = true;
            ground = new Dictionary<int, int>();
            prices = new Dictionary<int, float[]>();
            costs = new Dictionary<int, float>();
            sales = new Dictionary<int, Sale>();
            busy = null;
            var scenes = SceneSettingsManager.Instance.sceneDictionary;
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                SceneSettings scene;
                if (!scenes.TryGetValue(area.Key, out scene) || !scene || Farm.Of(scene.sceneName) == null) continue;
                foreach (var place in area.Value.Values)
                    if (place.id > 0) Add(place.id, 1);
            }
            sown = new HashSet<int>(Recipes.Seeds.Where(s => Ground(s.Key) > 0).Select(s => s.Value.Crop));
        }

        static int Ground(int id)
        {
            int n;
            return ground.TryGetValue(id, out n) ? n : 0;
        }

        static void Add(int id, int beds) { ground[id] = Ground(id) + beds; }

        internal static List<Pick> For(int old, int beds, bool needed, bool earning)
        {
            var picks = new List<Pick>();
            CropInfo stood;
            // Flowers are there for the bees or for looks.
            if ((needed || earning) && Crops.TryGetValue(old, out stood) && !stood.isFlower && Recipes.Seeds.ContainsKey(old))
            {
                var can = Recipes.Seeds.Where(s => s.Key == old ? Plugin.Ripens(old) && Plugin.Gets(old) : Fits(s.Key, stood)).ToDictionary(s => s.Key, s => s.Value);
                if (needed)
                    foreach (var want in Wants(can))
                    {
                        if (beds == 0) break;
                        var take = Math.Min(beds, want.Beds);
                        picks.Add(new Pick { Seed = want.Seed, Beds = take, Why = want.Why });
                        Add(want.Seed, take);
                        beds -= take;
                    }
                if (earning && beds > 0)
                {
                    var best = Best(old, can);
                    if (best != null)
                    {
                        best.Beds = beds;
                        picks.Add(best);
                        Add(best.Seed, beds);
                        beds = 0;
                    }
                }
            }
            if (beds > 0)
            {
                picks.Add(new Pick { Seed = old, Beds = beds });
                Add(old, beds);
            }
            // Nothing to tell where nothing changes.
            foreach (var same in picks.Where(p => p.Seed == old)) same.Why = null;
            return picks;
        }

        // For beds with nothing on them: what is needed, then what earns most, a few beds at a time as the stations fill up with work.
        internal static List<Pick> Fill(int beds, bool needed)
        {
            const int few = 12;
            var picks = new List<Pick>();
            var can = Recipes.Seeds.Where(s => Fits(s.Key, null)).ToDictionary(s => s.Key, s => s.Value);
            foreach (var want in needed ? Wants(can) : new List<Pick>())
            {
                if (beds == 0) break;
                want.Beds = Math.Min(beds, want.Beds);
                picks.Add(want);
                Add(want.Seed, want.Beds);
                beds -= want.Beds;
            }
            // In the money of the land, if anything here sells for it.
            var local = TileManager.farmType == FarmType.Nelvari ? 1 : TileManager.farmType == FarmType.Withergate ? 2 : 0;
            var money = new[] { local, 0, 1, 2 }.FirstOrDefault(m => can.Keys.Any(s => Money(Recipes.Seeds[s].Crop) == m));
            while (beds > 0)
            {
                var best = Most(can.Keys.Where(s => Money(Recipes.Seeds[s].Crop) == money), money, 0f);
                if (best == null) break;
                best.Beds = Math.Min(beds, few);
                var same = picks.Find(p => p.Seed == best.Seed && p.Why == best.Why);
                if (same == null) picks.Add(best);
                else same.Beds += best.Beds;
                Add(best.Seed, best.Beds);
                beds -= best.Beds;
            }
            return picks;
        }

        static Dictionary<int, CropInfo> Crops { get { return SingletonBehaviour<ItemInfoDatabase>.Instance.cropInfos; } }

        // Grows here, ripens in time, can be had, and is nothing new to the player.
        static bool Fits(int seed, CropInfo stood)
        {
            CropInfo crop;
            if (!Crops.TryGetValue(seed, out crop) || crop.isFlower || crop.manaInfusable) return false;
            if (crop.farmType != FarmType.Any && crop.farmType != TileManager.farmType && (stood == null || crop.farmType != stood.farmType)) return false;
            return Plugin.Ripens(seed) && Known(seed) && Plugin.Gets(seed);
        }

        static bool Known(int seed)
        {
            var had = SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Encylopdeia;
            return had.ContainsKey((short)seed) || had.ContainsKey((short)Recipes.Seeds[seed].Crop) || Plugin.AtFarmingStore(seed);
        }

        static readonly string[] Order = { "for a quest", "for a Snaccoon", "for the museum", "for a dish you haven't eaten" };

        static int Have(int id) { return Player.Instance.Inventory.GetAmount(id) + Stock.InChests(id).Sum(c => c.Value); }

        // Beds still missing, quests first, then the museum, then dishes never eaten.
        static List<Pick> Wants(Dictionary<int, Seed> can)
        {
            var wants = new List<Pick>();
            var shown = museum == null ? null : museum();
            var quests = Player.Instance.QuestList.questLog.Values.Select(b => b.quest).Where(q => !q.questAsset.hidden).ToList();
            var hungry = feeding == null ? null : feeding();
            var placed = new HashSet<int>(ground.Keys);
            var dishes = Recipes.All.Where(c => c.IsFood && c.Needs.Any(n => n.Key < FirstMoney) && Recipes.Uneaten(c.Output) && c.Stations.Any(placed.Contains) && c.Unlocked).ToList();
            foreach (var crop in can.GroupBy(s => s.Value.Crop))
            {
                var seed = crop.OrderBy(s => Seasons.Growing(Crops[s.Key])).First();
                var days = Seasons.Growing(Crops[seed.Key]);
                int museumWants = 0;
                int fed = 0;
                if (shown != null) shown.TryGetValue(crop.Key, out museumWants);
                if (hungry != null) hungry.TryGetValue(crop.Key, out fed);
                var asked = new[]
                {
                    // Not for a quest that is over before it is ripe.
                    new KeyValuePair<string, int>("for a quest", quests.Where(q => q.questAsset.daysToDo <= 0 || q.questAsset.daysToDo - (int)q.GetProgress("Days") >= days).SelectMany(q => q.questAsset.itemRequirements).SelectMany(r => r.items2).Where(i => i.id == crop.Key).Sum(i => i.amount)),
                    new KeyValuePair<string, int>("for a Snaccoon", fed),
                    new KeyValuePair<string, int>("for the museum", museumWants),
                    new KeyValuePair<string, int>("for a dish you haven't eaten", dishes.SelectMany(d => d.Needs.Where(n => n.Key == crop.Key).Select(d.Takes)).Sum()),
                };
                if (asked.All(a => a.Value == 0)) continue;
                var there = Have(crop.Key) + crop.Sum(s => Ground(s.Key) * s.Value.Yield);
                foreach (var one in asked)
                {
                    var missing = one.Value - there;
                    there = Math.Max(0f, there - one.Value);
                    if (missing > 0f) wants.Add(new Pick { Seed = seed.Key, Beds = (int)Math.Ceiling(missing / Math.Max(0.1f, seed.Value.Yield)), Why = one.Key });
                }
            }
            return wants.OrderBy(w => Array.IndexOf(Order, w.Why)).ToList();
        }

        // Null to stay with what stood there.
        static Pick Best(int old, Dictionary<int, Seed> can)
        {
            var money = Money(Recipes.Seeds[old].Crop);
            if (money < 0) return null;
            var before = can.ContainsKey(old) ? PerDay(old, money) : 0f;
            return Most(can.Keys.Where(s => s != old && Money(Recipes.Seeds[s].Crop) == money), money, Math.Max(0f, before * Better));
        }

        // The one that earns more than that a day, and the most.
        static Pick Most(IEnumerable<int> seeds, int money, float most)
        {
            Pick best = null;
            foreach (var seed in seeds)
            {
                var earns = PerDay(seed, money);
                if (earns <= most) continue;
                most = earns;
                var craft = Sells(seed, money).Craft;
                best = new Pick { Seed = seed, Why = craft == null ? "to sell" : "to sell as " + Plugin.Named(craft.Output) };
            }
            return best;
        }

        // Gold, orbs or tickets: what it sells for, -1 for nothing.
        static int Money(int item) { return Array.FindIndex(Price(item), p => p > 0f); }

        static float PerDay(int id, int money)
        {
            var seed = Recipes.Seeds[id];
            var crop = Crops[id];
            var days = Math.Max(1, Seasons.Growing(crop));
            var left = Seasons.Left(crop.seasons) ?? Math.Max(Seasons.Month, days);
            var again = seed.Regrow > 0 ? (left - days) / seed.Regrow : 0;
            float cost;
            if (!costs.TryGetValue(id, out cost)) costs[id] = cost = Plugin.Cost(id, money);
            // Paid for in other money, it can't be compared.
            if (cost < 0f) cost = Price(id)[money];
            return (Sells(id, money).Each * seed.Yield * (1 + again) - cost) / (days + again * seed.Regrow);
        }

        // One of the crop as it is, or as what it is made into while a station has the hours for it.
        static Sale Sells(int seed, int money)
        {
            var item = Recipes.Seeds[seed].Crop;
            var best = Made(item, money);
            if (best.Craft != null && Hours(best.Craft) >= Seasons.Growing(Crops[seed]) * 24f * best.Craft.Stations.Sum(s => Ground(s))) return new Sale { Each = Price(item)[money] };
            return best;
        }

        static Sale Made(int item, int money)
        {
            Sale best;
            if (sales.TryGetValue(item, out best)) return best;
            best = new Sale { Each = Price(item)[money] };
            List<Craft> crafts;
            if (made.TryGetValue(item, out crafts))
                foreach (var craft in crafts.Where(c => c.Stations.Any(s => Ground(s) > 0) && c.Unlocked))
                {
                    var each = Price(craft.Output)[money] * craft.Amount / Math.Max(1, craft.Needs.Sum(n => craft.Takes(n)));
                    if (each > best.Each) best = new Sale { Each = each, Craft = craft };
                }
            return sales[item] = best;
        }

        // Of work its stations already have coming, from what grows and lies in chests.
        static float Hours(Craft craft)
        {
            if (busy == null) busy = new Dictionary<int, float>();
            var station = craft.Stations.First(s => Ground(s) > 0);
            float stocked;
            if (!busy.TryGetValue(station, out stocked))
                busy[station] = stocked = sown.Sum(c => Work(c, station, Have(c)));
            return stocked + Recipes.Seeds.Where(s => Ground(s.Key) > 0).Sum(s => Work(s.Value.Crop, station, Ground(s.Key) * s.Value.Yield));
        }

        static float Work(int crop, int station, float amount)
        {
            var money = Money(crop);
            if (money < 0) return 0f;
            var craft = Made(crop, money).Craft;
            return craft == null || !craft.Stations.Contains(station) ? 0f : amount / Math.Max(1, craft.Needs.Sum(n => craft.Takes(n))) * craft.Hours;
        }

        // With the skills that raise it.
        static float[] Price(int id)
        {
            const int many = 100;
            float[] known;
            if (prices.TryGetValue(id, out known)) return known;
            ItemSellInfo info;
            if (!SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out info)) return prices[id] = new float[3];
            var item = info.itemType == ItemType.Food ? new FoodItem(id) : info.itemType == ItemType.Crop ? (Item)new CropItem(id) : new NormalItem(id);
            return prices[id] = new[] { item.SellPrice(many) / (float)many, item.OrbSellPrice(many) / (float)many, item.TicketSellPrice(many) / (float)many };
        }
    }
}
