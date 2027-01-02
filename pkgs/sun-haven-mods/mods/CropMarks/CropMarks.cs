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
        const string Fishes = "marking fish";
        const float LookEvery = 0.5f, AskEvery = 3f;
        // The game's ground is tilted: a step north is this much longer than one east.
        const float Tilt = 1.4142135f;
        // How far towards the camera the edge stands, past trees and houses in front.
        const float Before = 10f;
        // Positions count sixths of a tile.
        const int Tile = 6;

        static Parts parts;
        static ConfigEntry<bool> showDry, showRipe, showTrees, showOres, countOres, showFish;
        static Func<Tree, bool> grown;
        static FieldInfo drops, needs, strength, toolbar;
        static OreCount row;
        static Dictionary<Entity, SpriteRenderer> marks;
        // What a fish is still needed for, by Farm Rounds.
        static Func<int, string> fishNeed;
        static bool lookedForOthers;
        // The answers for a while, as each goes through every chest.
        static readonly Dictionary<int, bool> needed = new Dictionary<int, bool>();
        static float askAgain;
        static string showing;
        static float nextLook, nextCount;
        static bool counting;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            marks = new Dictionary<Entity, SpriteRenderer>();
            lookedForOthers = false;
            showing = null;
            nextLook = 0f;
            row = new OreCount();
            nextCount = 0f;
            counting = false;
            showDry = Config.Bind("Crops", "Mark dry ones", true, "With the watering can in hand, crops that still need water stand on blue.");
            showRipe = Config.Bind("Crops", "Mark ripe ones", true, "With a scythe in hand, crops ready to harvest stand on gold.");
            showTrees = Config.Bind("Trees", "Mark grown ones", true, "With an axe in hand, trees that are fully grown stand on gold.");
            showOres = Config.Bind("Rocks", "Mark ores", true, "With a pickaxe in hand, rocks that hold ore, gems, candy corn or anything else but stone stand on gold.");
            countOres = Config.Bind("Rocks", "Count ores", true, "With a pickaxe in hand, how many of each ore, gem and anything else but stone are left here, above the toolbar. Faint ones need a better pickaxe.");
            showFish = Config.Bind("Water", "Mark fish", true, "With a fishing rod in hand, fish in the water show on blue, and on gold when the museum, a quest or a dish you haven't eaten still needs them. No marks, no fish.");
            parts.Start(Fishes, () => { });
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
            Logger.LogInfo(Name + " loaded: " + parts.State(Dry, showDry.Value) + ", " + parts.State(Ripe, showRipe.Value) + ", " + parts.State(Trees, showTrees.Value) + ", " + parts.State(Ores, showOres.Value) + ", " + parts.State(Counting, countOres.Value) + ", " + parts.State(Fishes, showFish.Value));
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
            foreach (var rock in Present.All<Rock>())
            {
                var drop = (ItemData)drops.GetValue(rock);
                if (rock.Dying || Field.Plain(drop)) continue;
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
            if (held is FishingRod) return showFish.Value && !parts.Off(Fishes) ? Fishes : null;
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
                foreach (var thing in part == Trees ? Present.All<Tree>() : part == Ores ? Present.All<Rock>() : part == Fishes ? Present.All<Fish>() : (Entity[])Present.All<Crop>())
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
                mark.sprite = Under(part, thing);
                mark.transform.GetChild(0).GetComponent<SpriteRenderer>().sprite = Ground.Edge(mark.sprite);
            }
        }

        static Sprite Under(string part, Entity thing)
        {
            var fish = thing as Fish;
            if (fish) return fish.fishData && Needed(fish.fishData.id) ? Ground.Gold : Ground.Blue;
            if (thing is Crop) return part == Dry ? Ground.Blue : Ground.Gold;
            var wide = ((Decoration)thing).Size;
            return Ground.Around(wide.x * Ground.Tile / Tile, wide.y * Ground.Tile / Tile);
        }

        static bool Needed(int fish)
        {
            if (!lookedForOthers) fishNeed = Others.Find<Func<int, string>>("FarmRounds.Plugin", "FishNeed");
            lookedForOthers = true;
            if (Time.unscaledTime >= askAgain || Time.unscaledTime < askAgain - AskEvery) needed.Clear();
            bool so;
            if (needed.TryGetValue(fish, out so)) return so;
            if (needed.Count == 0) askAgain = Time.unscaledTime + AskEvery;
            return needed[fish] = fishNeed != null && fishNeed(fish) != null;
        }

        static bool Wants(string part, Entity thing)
        {
            var fish = thing as Fish;
            if (fish) return part == Fishes && !fish.Caught;
            var tree = thing as Tree;
            if (tree) return part == Trees && tree.Axeable && !tree.Dying && tree.data != null && !tree.data.fallen && grown(tree);
            var rock = thing as Rock;
            if (rock) return part == Ores && !rock.Dying && !Field.Plain((ItemData)drops.GetValue(rock));
            var crop = thing as Crop;
            return crop && (part == Dry || part == Ripe) && crop.data != null && crop._seedItem && !crop.data.dead && (part == Dry ? Thirsty(crop) : Ready(crop));
        }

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

        static SpriteRenderer Draw(Entity on)
        {
            var mark = new GameObject(MarkName).AddComponent<SpriteRenderer>();
            var place = mark.transform;
            place.SetParent(on.transform, false);
            // Flat on the ground below plants, where the game draws its own placement grid.
            var thing = on as Decoration;
            // A fish is where it stands.
            var center = thing ? thing.RealCenter : on.transform.position;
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
