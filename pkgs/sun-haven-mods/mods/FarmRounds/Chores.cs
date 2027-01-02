using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using UnityEngine;
using Wish;

namespace FarmRounds
{
    enum Kind { Ripe, Dry, Fruit, Machine, Craft, Hungry, Unpetted, Tree }

    struct Place { internal string Scene; internal float X, Y; }

    // One kind of work on one farm, and where the first of it is.
    class Job
    {
        static readonly string[] one = { "ripe crop", "dry crop", "tree with fruit", "full machine", "finished station", "hungry animal", "animal to pet", "full-grown tree" };
        static readonly string[] what = { "Harvest", "Water", "Pick the fruit", "Empty the machine", "Take what is finished", "Feed", "Pet", "Chop" };
        static readonly string[] many = { "ripe crops", "dry crops", "trees with fruit", "full machines", "finished stations", "hungry animals", "animals to pet", "full-grown trees" };

        internal Kind Kind;
        internal Farm Farm;
        internal int Amount;
        // One of them, for its picture.
        internal int Item;
        internal string Scene;
        internal float X, Y;
        // All of them.
        internal readonly List<Place> Places = new List<Place>();

        internal string Text { get { return Say(Kind, Amount); } }
        internal string ToDo { get { return what[(int)Kind] + (Amount > 1 ? ", " + Amount + " to go" : ""); } }
        internal string Heading { get { return Farm.Name + ": " + many[(int)Kind]; } }
        internal static string Say(Kind kind, int amount) { return amount + " " + (amount == 1 ? one : many)[(int)kind]; }
    }

    // Read from the save, which the game keeps up to date for the area around the player too.
    static class Chores
    {
        // Hardwood, Elven Hardwood and Hard Deadwood trees: fruit trees to the game's list, and nothing but wood.
        internal static readonly HashSet<int> Hardwood = new HashSet<int> { 16212, 16213, 16214 };
        // The last stage of a tree, one past its six pictures of growing.
        const int BeeBox = 9360, Collector = 10598;
        internal const int FullGrown = 7;
        // Things looked at in one go.
        const int AtOnce = 250;

        // A tree counts from `fruit` of its three on. Fills `jobs`, and by crop how many are in the ground and the days until the first is ripe. Stops now and then, so no frame takes long.
        internal static IEnumerable<bool> Count(List<Job> jobs, Dictionary<int, int[]> growing, int fruit)
        {
            var world = SingletonBehaviour<GameSave>.Instance.CurrentWorld;
            // The area around the player first, so the way there is the short one.
            foreach (var index in world.Decorations.Keys.OrderBy(i => i == ScenePortalManager.ActiveSceneIndex ? 0 : 1).ToList())
            {
                SceneSettings scene;
                Dictionary<DecorationKey, DecorationPositionData> places;
                if (!SceneSettingsManager.Instance.sceneDictionary.TryGetValue(index, out scene) || !scene || !world.Decorations.TryGetValue(index, out places)) continue;
                var farm = Farm.Of(scene.sceneName);
                // The woods around Nel'Vari and Withergate are named like their farms.
                if (farm == null || Forage.Wild(scene)) continue;
                foreach (var pause in Area(jobs, growing, fruit, farm, scene.sceneName, index, places.Values.ToList())) yield return pause;
            }
            foreach (var animal in SingletonBehaviour<NPCManager>.Instance.animals.Values)
            {
                if (!animal || animal.animalItem == null || animal.animalItem.animalData == null || animal.animalItem.animalData.temporary) continue;
                var farm = Farm.Of(animal.Scene);
                if (farm == null) continue;
                var at = animal.transform.position;
                if (animal.animalItem.animalData.Hungry) Add(jobs, Kind.Hungry, farm, animal.Scene, at.x, at.y);
                if (!animal.animalItem.animalData.hasPetted && !Content(world, animal)) Add(jobs, Kind.Unpetted, farm, animal.Scene, at.x, at.y);
            }
        }

        // Petting raises how much it likes the player and brings out what it gives: no use once the one is full and a collector in the same place takes the other.
        static bool Content(WorldData world, Animal animal)
        {
            var full = GameSave.Farming.GetNode("Farming9d") ? 20f : 10f;
            return animal.animalItem.animalData.relationship >= full && world.Decorations.Any(a =>
            {
                SceneSettings scene;
                return SceneSettingsManager.Instance.sceneDictionary.TryGetValue(a.Key, out scene) && scene && string.Equals(scene.sceneName, animal.Scene, StringComparison.OrdinalIgnoreCase) && a.Value.Values.Any(p => p.id == Collector);
            });
        }

        static IEnumerable<bool> Area(List<Job> jobs, Dictionary<int, int[]> growing, int fruit, Farm farm, string scene, short index, List<DecorationPositionData> places)
        {
            var known = SingletonBehaviour<ItemInfoDatabase>.Instance;
            var flowers = new List<DecorationPositionData>();
            var bees = false;
            var looked = 0;
            foreach (var place in places)
            {
                if (++looked % AtOnce == 0) yield return true;
                // A thing's other tiles.
                if (place.id <= 0) continue;
                Kind? kind = null;
                CropInfo crop;
                ItemSellInfo info;
                if (known.cropInfos.TryGetValue(place.id, out crop))
                {
                    kind = Look(place, crop, index);
                    Grows(growing, place, crop);
                    if (kind == Kind.Ripe && crop.isFlower)
                    {
                        flowers.Add(place);
                        continue;
                    }
                }
                else if (Recipes.Machines.Contains(place.id) || Recipes.Stations.ContainsKey(place.id))
                {
                    bees |= place.id == BeeBox;
                    if (Done(place)) kind = Recipes.Machines.Contains(place.id) ? Kind.Machine : Kind.Craft;
                }
                else if (known.allItemSellInfos.TryGetValue(place.id, out info) && info.decorationType == DecorationType.FruitTrees && !Hardwood.Contains(place.id))
                {
                    ForageTreeSaveData tree = null;
                    if (Decoration.DeserializeMeta(place.meta, ref tree) && new[] { tree.spot1, tree.spot2, tree.spot3 }.Count(s => s) >= fruit) kind = Kind.Fruit;
                }
                else if (info != null && info.decorationType == DecorationType.Trees)
                {
                    TreeSaveData tree = null;
                    if (Decoration.DeserializeMeta(place.meta, ref tree) && tree.stage >= FullGrown && !tree.fallen) kind = Kind.Tree;
                }
                if (kind != null) Add(jobs, kind.Value, farm, scene, place);
            }
            // Grown flowers beside bee boxes stay for the bees.
            if (!bees) foreach (var place in flowers) Add(jobs, Kind.Ripe, farm, scene, place);
            yield return true;
        }

        static void Add(List<Job> jobs, Kind kind, Farm farm, string scene, DecorationPositionData place) { Add(jobs, kind, farm, scene, place.x / 6f, place.y / 6f * 1.4142135f, place.id); }

        static void Add(List<Job> jobs, Kind kind, Farm farm, string scene, float x, float y, int item = 0)
        {
            var job = jobs.Find(j => j.Kind == kind && j.Farm == farm);
            if (job == null) jobs.Add(job = new Job { Kind = kind, Farm = farm, Scene = scene, X = x, Y = y, Item = item });
            job.Amount++;
            job.Places.Add(new Place { Scene = scene, X = x, Y = y });
        }

        static Kind? Look(DecorationPositionData place, CropInfo crop, short index)
        {
            CropSaveData data = null;
            // One planted a moment ago has nothing saved yet.
            var read = Decoration.DeserializeMeta(place.meta, ref data);
            if (read && (data.dead || data.stolen)) return null;
            if (read && Grown(data, crop)) return Kind.Ripe;
            if (crop.alwaysWatered || crop.neverWatered) return null;
            return SingletonBehaviour<GameSave>.Instance.GetFarmingInfo(new Vector2Int(place.x / 6, place.y / 6), index) == FarmingTileInfo.Hoed ? Kind.Dry : (Kind?)null;
        }

        static void Grows(Dictionary<int, int[]> growing, DecorationPositionData place, CropInfo crop)
        {
            CropSaveData data = null;
            Seed seed;
            var last = crop.cropStages.Length - 1;
            if (last < 1 || !Recipes.Seeds.TryGetValue(place.id, out seed) || !Decoration.DeserializeMeta(place.meta, ref data) || data.dead || data.stolen) return;
            var days = Grown(data, crop) ? 0 : (int)Math.Ceiling(crop.cropStages[last] / Speed(data)) - (DayCycle.Day - data.dayPlanted);
            int[] known;
            if (!growing.TryGetValue(seed.Crop, out known)) growing[seed.Crop] = known = new[] { 0, days };
            known[0]++;
            known[1] = Math.Min(known[1], days);
        }

        // The saved stage is from when the player was last there.
        static bool Grown(CropSaveData data, CropInfo crop)
        {
            var last = crop.cropStages.Length - 1;
            return last > 0 && (data.stage >= last || DayCycle.Day - data.dayPlanted >= Math.Ceiling(crop.cropStages[last] / Speed(data)));
        }

        // As the game has it.
        static float Speed(CropSaveData data)
        {
            var speed = 1f;
            if (data.scareCrowEffects != null) speed += data.scareCrowEffects.Count(e => e == ScareCrowEffect.Fire) * 0.15f;
            if (data.fertilizerType == FertilizerType.Fire1 || data.fertilizerType == FertilizerType.Magic1) speed += 0.3f;
            else if (data.fertilizerType == FertilizerType.Fire2 || data.fertilizerType == FertilizerType.Magic2) speed += 0.5f;
            return speed;
        }

        // What is under way finishes only when the player is there: until then the clock says so.
        static bool Done(DecorationPositionData place)
        {
            CraftingTableData data = null;
            if (!Decoration.DeserializeMeta(place.meta, ref data)) return false;
            if (data.completeItems != null && data.completeItems.Count > 0) return true;
            return data.items != null && data.items.Count > 0 && Minutes(SingletonBehaviour<DayCycle>.Instance.Time) - data.timeStart >= data.items[0].craftTime;
        }

        static float Minutes(DateTime time) { return time.Minute + time.Hour * 60 + time.Day * 24 * 60 + time.Second / 60f + time.Year * 28 * 24 * 60; }
    }
}
