using System;
using System.Collections.Generic;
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

        class Bed { internal int Seed; internal Vector2Int At; internal short Scene; internal bool Wet; }

        static Parts parts;
        static ConfigEntry<bool> on;
        static List<Bed> beds;
        // What stayed empty, by message and seed, and since when nothing was added.
        static Dictionary<KeyValuePair<string, int>, int> empty;
        static float since;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            beds = new List<Bed>();
            empty = new Dictionary<KeyValuePair<string, int>, int>();
            on = Config.Bind("Harvest", "Plant again", true, "Harvesting a crop that gives only once plants the same seed again, from your bag or any chest, on ground as wet as before. Not when it would no longer ripen.");
            parts.Start(Whole, () =>
            {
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
            if (empty.Count > 0 && Time.unscaledTime - since >= Quiet) Try(Tell);
        }

        // A frame later, when the old plant is really gone, and all of a swing at once.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Plant()
        {
            var due = beds.Where(b => b.Scene == ScenePortalManager.ActiveSceneIndex).GroupBy(b => b.Seed).ToList();
            beds.Clear();
            if (!Player.Instance || GameManager.SceneTransitioning) return;
            foreach (var some in due)
            {
                var seed = some.Key;
                var here = some.ToList();
                if (!Ripens(seed))
                {
                    Empty("too late in the season", seed, here.Count);
                    continue;
                }
                // Once it is loaded the game plants without a wait.
                Database.GetData(seed, (ItemData item) => Try(() => Sow(seed, here)), () => { });
            }
        }

        static bool Ripens(int seed)
        {
            CropInfo crop;
            if (!SingletonBehaviour<ItemInfoDatabase>.Instance.cropInfos.TryGetValue(seed, out crop) || crop.cropStages.Length == 0) return false;
            var left = Seasons.Left(crop.seasons);
            return left == null || left >= Seasons.Growing(crop);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Sow(int seed, List<Bed> here)
        {
            here = here.Where(b => b.Scene == ScenePortalManager.ActiveSceneIndex).ToList();
            if (here.Count == 0) return;
            var seeds = Supply.Take(seed, here.Count);
            var left = Supply.Sum(seeds);
            if (left < here.Count) Empty("no seeds left", seed, here.Count - left);
            try
            {
                foreach (var bed in here.Take(left).ToList())
                    if (Sow(bed)) left--;
            }
            finally
            {
                if (left > 0) Supply.Land(seeds[0].item, left);
            }
        }

        static bool Sow(Bed bed)
        {
            var ground = SingletonBehaviour<TileManager>.Instance;
            var planted = false;
            ground.Hoe(bed.At, bed.Scene);
            SingletonBehaviour<GameManager>.Instance.SetDecorationSubTile(new Vector3Int(bed.At.x * Tile, bed.At.y * Tile, 0), bed.Seed, new byte[0], true, true, true, false, false, 0, plant =>
            {
                planted = true;
                plant.OnPlaced();
            });
            if (!planted) return false;
            if (bed.Wet) ground.Water(bed.At, bed.Scene);
            // Quests count what is planted.
            if (Seeds.onPlant != null) Seeds.onPlant(bed.Seed);
            return true;
        }

        static string Named(int id)
        {
            ItemSellInfo item;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item) ? LocalizeText.TranslateText(item.keyName, item.name) : "This crop";
        }

        static void Empty(string why, int seed, int beds)
        {
            var what = new KeyValuePair<string, int>(why, seed);
            int already;
            empty.TryGetValue(what, out already);
            empty[what] = already + beds;
            since = Time.unscaledTime;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Tell()
        {
            var all = empty.ToList();
            empty.Clear();
            foreach (var some in all) SingletonBehaviour<NotificationStack>.Instance.SendNotification("Not replanted, " + some.Key.Key + ": " + Named(some.Key.Value), some.Key.Value, some.Value);
        }
    }
}
