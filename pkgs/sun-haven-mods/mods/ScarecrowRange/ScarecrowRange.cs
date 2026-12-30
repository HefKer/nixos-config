using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using Shared;
using UnityEngine;
using Wish;

namespace ScarecrowRange
{
    public enum When { Always, WhileFarming }

    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.scarecrowrange";
        public const string Name = "Scarecrow Range";
        public const string AreaName = "ScarecrowRange";

        const string Showing = "showing scarecrow ranges";
        const float LookEvery = 0.5f;
        // The game's ground is tilted: a step north is this much longer than one east.
        const float Tilt = 1.4142135f;

        static Parts parts;
        static ConfigEntry<When> show;
        static List<SpriteRenderer> areas;
        static float nextLook;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            areas = new List<SpriteRenderer>();
            nextLook = 0f;
            show = Config.Bind("Scarecrows", "Show", When.Always,
                "Always: a thin outline around the ground each scarecrow covers, filled in while you hold a scarecrow, seeds or a hoe. WhileFarming: only while you hold one of those.");
            Logger.LogInfo(Name + " loaded: " + parts.State(Showing) + ", " + show.Value);
        }

        void Update()
        {
            parts.Tell();
            if (parts.Off(Showing)) return;
            try { Look(); }
            catch (Exception e)
            {
                parts.TurnOff(Showing, e);
                foreach (var area in areas)
                    if (area) area.gameObject.SetActive(false);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            if (!Player.Instance) return;
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                areas.RemoveAll(a => !a);
                foreach (var scarecrow in UnityEngine.Object.FindObjectsOfType<Scarecrow>())
                    if (!scarecrow.transform.Find(AreaName)) areas.Add(Draw(scarecrow));
            }
            var farming = Farming(Player.Instance.UseItem);
            var on = (farming || show.Value == When.Always) && !Cutscene.Active && !(UIHandler.Instance && UIHandler.Instance.IsUIHidden);
            var look = farming ? Square.Filled : Square.Outline;
            foreach (var area in areas)
            {
                if (!area) continue;
                if (area.gameObject.activeSelf != on) area.gameObject.SetActive(on);
                if (!ReferenceEquals(area.sprite, look)) area.sprite = look;
            }
        }

        static bool Farming(UseItem held)
        {
            var placeable = held as Placeable;
            return held is Seeds || held is Hoe || placeable && placeable.Decoration is Scarecrow;
        }

        static SpriteRenderer Draw(Scarecrow scarecrow)
        {
            var area = new GameObject(AreaName).AddComponent<SpriteRenderer>();
            var place = area.transform;
            place.SetParent(scarecrow.transform, false);
            // Flat on the ground below plants, where the game draws its own placement grid.
            var center = scarecrow.RealCenter;
            var corner = scarecrow.transform.position;
            place.localPosition = new Vector3(center.x - corner.x, center.y - corner.y - Field.Above, center.z - corner.z - Field.Above);
            place.localScale = new Vector3(1f, Tilt, 1f);
            area.sortingOrder = -1;
            area.sprite = Square.Outline;
            area.drawMode = SpriteDrawMode.Sliced;
            var tiles = scarecrow.range * 2 + 1;
            area.size = new Vector2(tiles, tiles);
            return area;
        }
    }
}
