using System;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using Shared;
using UnityEngine;
using Wish;

namespace WalkByWatering
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.walkbywatering";
        public const string Name = "Walk-By Watering";

        const string Watering = "watering as you pass";
        // A tile of soil has this many places for decorations along each side.
        const int Tile = 6;

        static Parts parts;
        static ConfigEntry<bool> on;
        // Told that the can is empty, until there is water again.
        static bool told;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            told = false;
            on = Config.Bind("Water", "Water as you pass", true, "Dry or burning crops right beside you are watered as you walk by, from the watering can anywhere in your bag, until it is empty.");
            Logger.LogInfo(Name + " loaded: " + parts.State(Watering, on.Value));
        }

        void Update()
        {
            parts.Tell();
            if (!on.Value || parts.Off(Watering)) return;
            try { Look(); }
            catch (Exception e) { parts.TurnOff(Watering, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            if (!Player.Instance || GameManager.SceneTransitioning || Cutscene.Active || Player.Instance.pause || !SingletonBehaviour<TileManager>.Instance) return;
            var at = Player.Instance.ExactPosition;
            int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y);
            for (var i = x - 1; i <= x + 1; i++)
                for (var j = y - 1; j <= y + 1; j++)
                    if (Thirsty(new Vector2Int(i, j)) && !Water(new Vector2Int(i, j))) return;
        }

        static bool Thirsty(Vector2Int tile)
        {
            Crop crop;
            if (!SingletonBehaviour<GameManager>.Instance.TryGetObjectSubTile(new Vector3Int(tile.x * Tile, tile.y * Tile, 0), out crop) || crop.data == null || crop.data.dead) return false;
            return crop.data.onFire || !crop.CheckGrowth && SingletonBehaviour<TileManager>.Instance.IsWaterable(tile);
        }

        // As the game's can does it. False without water.
        static bool Water(Vector2Int tile)
        {
            var cans = Supply.Bag.Items.Take(Supply.BagEnd).Select(s => s.item as WateringCanItem).Where(c => c != null).ToList();
            var can = cans.FirstOrDefault(c => c.WaterAmount > 0);
            if (can == null)
            {
                if (cans.Count > 0 && !told) SingletonBehaviour<NotificationStack>.Instance.SendNotification("Your watering can is empty");
                told = true;
                return false;
            }
            told = false;
            can.WaterAmount--;
            can.UpdateItem();
            int crop;
            if (!SingletonBehaviour<TileManager>.Instance.Water(tile, ScenePortalManager.ActiveSceneIndex, out crop)) return true;
            Player.Instance.AddEXP(ProfessionType.Farming, 1f);
            if (WateringCan.onWater != null) WateringCan.onWater(crop);
            return true;
        }
    }
}
