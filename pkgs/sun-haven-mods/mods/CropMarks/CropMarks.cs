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
using Tree = Wish.Tree;

namespace CropMarks
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.cropmarks";
        public const string Name = "Crop Marks";
        public const string MarkName = "CropMark", EdgeName = "CropMarkEdge";

        const string Dry = "marking dry crops";
        const string Ripe = "marking ripe crops";
        const string Trees = "marking grown trees";
        const string Ores = "marking ores";
        const string Counting = "counting ores";
        const float LookEvery = 0.5f;
        const int Coal = 1106, ManaShard = 18015;
        // The game's ground is tilted: a step north is this much longer than one east.
        const float Tilt = 1.4142135f;
        // How far towards the camera the edge stands, past trees and houses in front.
        const float Before = 10f;
        // Positions count sixths of a tile.
        const int Tile = 6;

        static Parts parts;
        static ConfigEntry<bool> showDry, showRipe, showTrees, showOres, countOres;
        static Func<Tree, bool> grown;
        static FieldInfo drops, needs, strength, toolbar;
        static OreCount row;
        static Dictionary<Decoration, SpriteRenderer> marks;
        static string showing;
        static float nextLook, nextCount;
        static bool counting;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            marks = new Dictionary<Decoration, SpriteRenderer>();
            showing = null;
            nextLook = 0f;
            row = new OreCount();
            nextCount = 0f;
            counting = false;
            showDry = Config.Bind("Crops", "Mark dry ones", true, "With the watering can in hand, crops that still need water stand on blue.");
            showRipe = Config.Bind("Crops", "Mark ripe ones", true, "With a scythe in hand, crops ready to harvest stand on gold.");
            showTrees = Config.Bind("Trees", "Mark grown ones", true, "With an axe in hand, trees that are fully grown stand on gold.");
            showOres = Config.Bind("Rocks", "Mark ores", true, "With a pickaxe in hand, rocks that hold ore, gems, coal or mana shards stand on gold.");
            countOres = Config.Bind("Rocks", "Count ores", true, "With a pickaxe in hand, how many of each ore, gem, coal and mana shard are left here, above the toolbar. Faint ones need a better pickaxe.");
            parts.Start(Ripe, Field.Start);
            parts.Start(Trees, () => grown = (Func<Tree, bool>)Delegate.CreateDelegate(typeof(Func<Tree, bool>), Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(Tree), "FullyGrown"))));
            parts.Start(Ores, () => drops = Parts.Need(AccessTools.DeclaredField(typeof(Rock), "_itemData")));
            parts.Start(Counting, () =>
            {
                drops = Parts.Need(AccessTools.DeclaredField(typeof(Rock), "_itemData"));
                needs = Parts.Need(AccessTools.DeclaredField(typeof(Rock), "_requiredPower"));
                strength = Parts.Need(AccessTools.DeclaredField(typeof(Pickaxe), "_breakingPower"));
                toolbar = Parts.Need(AccessTools.DeclaredField(typeof(UIHandler), "_actionBar"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Dry, showDry.Value) + ", " + parts.State(Ripe, showRipe.Value) + ", " + parts.State(Trees, showTrees.Value) + ", " + parts.State(Ores, showOres.Value) + ", " + parts.State(Counting, countOres.Value));
        }

        void Update()
        {
            parts.Tell();
            if (Time.unscaledTime >= nextCount || Mining() != counting) Count();
            var part = Player.Instance ? Wanted() : null;
            if (part != showing)
            {
                Hide();
                showing = part;
                nextLook = 0f;
            }
            if (part == null) return;
            try { Look(part); }
            catch (Exception e)
            {
                parts.TurnOff(part, e);
                Hide();
            }
        }

        static bool Mining()
        {
            return Player.Instance && Player.Instance.UseItem is Pickaxe && !Cutscene.Active && countOres.Value && !parts.Off(Counting);
        }

        static void Count()
        {
            nextCount = Time.unscaledTime + LookEvery;
            counting = Mining();
            try { Tally(); }
            catch (Exception e)
            {
                parts.TurnOff(Counting, e);
                row.Hide();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Tally()
        {
            if (!counting)
            {
                row.Hide();
                return;
            }
            var power = (int)strength.GetValue(Player.Instance.UseItem);
            var kinds = new Dictionary<ItemData, KeyValuePair<int, bool>>();
            foreach (var rock in UnityEngine.Object.FindObjectsOfType<Rock>())
            {
                var drop = (ItemData)drops.GetValue(rock);
                if (rock.Dying || !Precious(drop)) continue;
                KeyValuePair<int, bool> so;
                kinds.TryGetValue(drop, out so);
                kinds[drop] = new KeyValuePair<int, bool>(so.Key + 1, so.Value || (float)needs.GetValue(rock) <= power);
            }
            // Only a mine is worth saying it's empty.
            if (kinds.Count == 0 && !MineGenerator2.Instance) row.Hide();
            else row.Show((RectTransform)toolbar.GetValue(UIHandler.Instance), kinds);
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
            if (held is Axe) return showTrees.Value && !parts.Off(Trees) ? Trees : null;
            if (held is Pickaxe) return showOres.Value && !parts.Off(Ores) ? Ores : null;
            var weapon = held as Weapon;
            return weapon && showRipe.Value && !parts.Off(Ripe) && Field.IsScythe(weapon) ? Ripe : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look(string part)
        {
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                foreach (var gone in marks.Keys.Where(c => !c).ToList()) marks.Remove(gone);
                foreach (var thing in part == Trees ? UnityEngine.Object.FindObjectsOfType<Tree>() : part == Ores ? UnityEngine.Object.FindObjectsOfType<Rock>() : (Decoration[])UnityEngine.Object.FindObjectsOfType<Crop>())
                    if (!marks.ContainsKey(thing)) marks[thing] = null;
            }
            foreach (var thing in marks.Keys.ToList())
            {
                var on = thing && Wants(part, thing);
                var mark = marks[thing];
                if (!mark && on) marks[thing] = mark = Draw(thing);
                if (!mark) continue;
                if (mark.gameObject.activeSelf != on) mark.gameObject.SetActive(on);
                if (!on) continue;
                mark.sprite = part == Dry ? Ground.Blue : thing is Crop ? Ground.Gold : Ground.Around(thing.Size.x * Ground.Tile / Tile, thing.Size.y * Ground.Tile / Tile);
                mark.transform.GetChild(0).GetComponent<SpriteRenderer>().sprite = Ground.Edge(mark.sprite);
            }
        }

        static bool Wants(string part, Decoration thing)
        {
            var tree = thing as Tree;
            if (tree) return part == Trees && tree.Axeable && !tree.Dying && tree.data != null && !tree.data.fallen && grown(tree);
            var rock = thing as Rock;
            if (rock) return part == Ores && !rock.Dying && Precious((ItemData)drops.GetValue(rock));
            var crop = thing as Crop;
            return crop && (part == Dry || part == Ripe) && crop.data != null && crop._seedItem && !crop.data.dead && (part == Dry ? Thirsty(crop) : Ready(crop));
        }

        // An item's `name` stays English in every language.
        static bool Precious(ItemData drop) { return drop && (drop.isGem || drop.id == Coal || drop.id == ManaShard || drop.name.EndsWith(" Ore", StringComparison.Ordinal)); }

        static bool Thirsty(Crop crop)
        {
            // Fire takes water too, ripe or not.
            return crop.data.onFire || !crop.CheckGrowth && SingletonBehaviour<TileManager>.Instance.IsWaterable(new Vector2Int(crop.Position.x / Tile, crop.Position.y / Tile));
        }

        // Ice, fire and vines have to go before it can be cut.
        static bool Ready(Crop crop)
        {
            return crop.CheckGrowth && !crop.data.frozen && !crop.data.onFire && !crop.data.entangled;
        }

        static SpriteRenderer Draw(Decoration on)
        {
            var mark = new GameObject(MarkName).AddComponent<SpriteRenderer>();
            var place = mark.transform;
            place.SetParent(on.transform, false);
            // Flat on the ground below plants, where the game draws its own placement grid.
            var center = on.RealCenter;
            var corner = on.transform.position;
            place.localPosition = new Vector3(center.x - corner.x, center.y - corner.y - Field.Above, center.z - corner.z - Field.Above);
            place.localScale = new Vector3(1f, Tilt, 1f);
            mark.sortingOrder = -1;
            // Its outline again over everything, moved along the camera's view so that it stays in place on screen.
            var edge = new GameObject(EdgeName).AddComponent<SpriteRenderer>();
            edge.transform.SetParent(place, false);
            var camera = Camera.main;
            var before = camera ? Math.Min(Before, (corner.z - camera.transform.position.z) / 2f) : 0f;
            edge.transform.localPosition = new Vector3(0f, -before / Tilt, -before);
            edge.sortingOrder = 100;
            return mark;
        }
    }
}
