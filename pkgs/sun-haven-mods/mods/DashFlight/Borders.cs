using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace DashFlight
{
    // While dashing, what stands between the ground and a pit lets the player through. The map's own walls don't.
    static class Borders
    {
        // Layers Default and Ground: cliffs, platform edges, props. What closes a map off is on another.
        const int Solid = 1 << 0 | 1 << 17;
        const int NoGround = 2;
        // The game's own measure of a pit, below its zone. A tile's height on the map.
        const float Deep = 0.3f, Row = 1.4142135f;
        // How far ahead and back it looks, how much of that must be on the map, in which steps, and how far beyond its zone a pit may reach.
        const float Ahead = 3f, Behind = 2f, Least = 1f, Step = 0.25f, Beyond = 12f;
        // Seconds on the ground to walk clear of what the player landed in.
        const float Clear = 0.5f;

        static readonly Collider2D[] hit = new Collider2D[1];
        static FieldInfo jumpPos;
        static List<KeyValuePair<Bounds, float>> zones;
        static int zonesOf;
        static Collider2D body;
        static LayerMask before;
        // Passing now, and having passed since leaving the ground.
        static bool open, passed;
        static Vector2 stood;
        static float landed;

        internal static void Start()
        {
            zones = null;
            body = null;
            open = passed = false;
            jumpPos = Parts.Need(AccessTools.DeclaredField(typeof(Player), "lastJumpPos"));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look(Player player, bool free)
        {
            if (!free)
            {
                Close();
                passed = false;
                return;
            }
            if (player.Grounded)
            {
                if (passed) Land(player);
                else stood = player.transform.position;
                return;
            }
            landed = 0f;
            var way = player.AirSkipsUsed > 0 && Near(player) ? Leads(player) : false;
            if (way) Open(player);
            // Never shut on the player.
            else if (open && body.OverlapCollider(Filter, hit) == 0) Close();
        }

        // A pit that the zones around it take care of, or its surroundings.
        internal static bool Near(Player player) { return Height(player) != null; }

        // Of the ground above the pit.
        static float? Height(Player player)
        {
            if (zones == null || zonesOf != ScenePortalManager.ActiveSceneIndex)
            {
                zonesOf = ScenePortalManager.ActiveSceneIndex;
                zones = Object.FindObjectsOfType<JumpZone>().Where(z => z.GetComponent<Collider2D>()).Select(z => new KeyValuePair<Bounds, float>(z.GetComponent<Collider2D>().bounds, z.transform.position.z)).ToList();
            }
            var at = player.transform.position;
            foreach (var zone in zones)
                if (zone.Key.SqrDistance(new Vector3(at.x, at.y, zone.Key.center.z)) <= Beyond * Beyond) return zone.Value;
            return null;
        }

        // Into a pit, over one or out of it, without leaving the map. Some edges stand a step inland.
        static bool Leads(Player player)
        {
            var to = player.rigidbody.velocity;
            var speed = Vector2.Distance(to, new Vector2(0f, 0f));
            if (speed < 0.5f) return false;
            var at = player.transform.position;
            var deep = Height(player).Value + Deep;
            var pit = false;
            for (var far = -Behind; far <= Ahead; far += Step)
            {
                var ground = Tile(new Vector2(at.x + to.x / speed * far, at.y + to.y / speed * far));
                if (ground == null && far < 0f) continue;
                if (ground == null) return false;
                if (ground > deep) pit = true;
                else if (pit && far >= Least) return true;
            }
            return pit;
        }

        // The game's look at the map, which doesn't tell ground at 0 from none.
        static float? Tile(Vector2 at)
        {
            float? highest = null;
            foreach (var map in SingletonBehaviour<GameManager>.Instance.TileMaps)
            {
                if (!map || map.gameObject.layer == NoGround) continue;
                var place = map.transform.position;
                if ((highest == null || place.z < highest) && map.HasTile(new Vector3Int((int)at.x, (int)((at.y - place.y) / Row), 0))) highest = place.z;
            }
            return highest;
        }

        static ContactFilter2D Filter { get { return new ContactFilter2D { useLayerMask = true, layerMask = Solid }; } }

        static void Open(Player player)
        {
            if (!passed) jumpPos.SetValue(player, stood);
            passed = true;
            if (open) return;
            body = player.GetComponent<Collider2D>();
            before = body.excludeLayers;
            body.excludeLayers = before | Solid;
            open = true;
        }

        internal static void Close()
        {
            if (open && body) body.excludeLayers = before;
            open = false;
        }

        // The game itself puts back who fell into a zone's pit; some pits reach further.
        static void Land(Player player)
        {
            var at = player.transform.position;
            var height = Height(player);
            var ground = SingletonBehaviour<GameManager>.Instance.Depth(at);
            landed += Time.deltaTime;
            var lost = height != null && ground > height + Deep || ground == 0f && Tile(at) == null;
            if (!lost && landed < Clear && open && body.OverlapCollider(Filter, hit) > 0) return;
            Close();
            passed = false;
            if (lost || Physics2D.OverlapPoint(player.GetComponent<Collider2D>().bounds.center, Filter, hit) > 0) Back(player);
        }

        static void Back(Player player)
        {
            player.transform.position = new Vector3(stood.x, stood.y, player.transform.position.z);
            player.rigidbody.velocity = new Vector2(0f, 0f);
        }
    }
}
