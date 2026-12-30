using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace CropMarks
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.cropmarks";
        public const string Name = "Crop Marks";
        public const string MarkName = "CropMark";

        const string Dry = "marking dry crops";
        const string Ripe = "marking ripe crops";
        const float LookEvery = 0.5f;
        // The game's ground is tilted: a step north is this much longer than one east.
        const float Tilt = 1.4142135f;
        // Positions count sixths of a tile.
        const int Tile = 6;

        static Parts parts;
        static ConfigEntry<bool> showDry, showRipe;
        static FieldInfo weaponType;
        static Dictionary<Crop, SpriteRenderer> marks;
        static string showing;
        static float nextLook;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            marks = new Dictionary<Crop, SpriteRenderer>();
            showing = null;
            nextLook = 0f;
            showDry = Config.Bind("Crops", "Mark dry ones", true, "With the watering can in hand, crops that still need water stand on blue.");
            showRipe = Config.Bind("Crops", "Mark ripe ones", true, "With a scythe in hand, crops ready to harvest stand on gold.");
            parts.Start(Ripe, () => weaponType = Parts.Need(AccessTools.DeclaredField(typeof(Weapon), "_weaponType")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Dry, showDry.Value) + ", " + parts.State(Ripe, showRipe.Value));
        }

        void Update()
        {
            parts.Tell();
            var part = Player.Instance ? Wanted() : null;
            if (part != showing)
            {
                Hide();
                showing = part;
                nextLook = 0f;
            }
            if (part == null) return;
            try { Look(part == Dry); }
            catch (Exception e)
            {
                parts.TurnOff(part, e);
                Hide();
            }
        }

        static void Hide()
        {
            foreach (var mark in marks.Values)
                if (mark) mark.gameObject.SetActive(false);
        }

        static string Wanted()
        {
            if (Cutscene.Active || UIHandler.Instance && UIHandler.Instance.IsUIHidden) return null;
            var held = Player.Instance.UseItem;
            if (held is WateringCan) return showDry.Value && !parts.Off(Dry) ? Dry : null;
            return held is Weapon && showRipe.Value && !parts.Off(Ripe) && (WeaponType)weaponType.GetValue(held) == WeaponType.Scythe ? Ripe : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look(bool dry)
        {
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                foreach (var gone in marks.Keys.Where(c => !c).ToList()) marks.Remove(gone);
                foreach (var crop in UnityEngine.Object.FindObjectsOfType<Crop>())
                    if (!marks.ContainsKey(crop)) marks[crop] = null;
            }
            foreach (var crop in marks.Keys.ToList())
            {
                var on = crop && crop.data != null && crop._seedItem && !crop.data.dead && (dry ? Thirsty(crop) : Ready(crop));
                var mark = marks[crop];
                if (!mark && on) marks[crop] = mark = Draw(crop);
                if (!mark) continue;
                if (mark.gameObject.activeSelf != on) mark.gameObject.SetActive(on);
                if (on) mark.sprite = dry ? Ground.Blue : Ground.Gold;
            }
        }

        // Soil never dries, so this is a crop not watered since it was planted.
        static bool Thirsty(Crop crop)
        {
            return !crop.CheckGrowth && SingletonBehaviour<TileManager>.Instance.IsWaterable(new Vector2Int(crop.Position.x / Tile, crop.Position.y / Tile));
        }

        // Ice, fire and vines have to go before it can be cut.
        static bool Ready(Crop crop)
        {
            return crop.CheckGrowth && !crop.data.frozen && !crop.data.onFire && !crop.data.entangled;
        }

        static SpriteRenderer Draw(Crop crop)
        {
            var mark = new GameObject(MarkName).AddComponent<SpriteRenderer>();
            var place = mark.transform;
            place.SetParent(crop.transform, false);
            // Flat on the ground below plants, where the game draws its own placement grid.
            var center = crop.RealCenter;
            var corner = crop.transform.position;
            place.localPosition = new Vector3(center.x - corner.x, center.y - corner.y - 0.015f, center.z - corner.z - 0.015f);
            place.localScale = new Vector3(1f, Tilt, 1f);
            mark.sortingOrder = -1;
            return mark;
        }
    }
}
