using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Shared;
using UnityEngine;
using Wish;

namespace FarmRounds
{
    // What lies, hangs and washes up outside the farms today, in every area the player can walk to. The save holds it all, and the game keeps it up to date.
    static class Forage
    {
        const float LookEvery = 2f, Near = 12f;
        // In seconds: that long beside a thing without taking it, and it can't be had today.
        const float Patience = 20f;
        const int MostKinds = 4, Chest = -1, Tree = -2;
        // What lies there under another number than what it gives: berries, mana tomes, mushrooms, fire, earth and water crystals.
        static readonly Dictionary<int, int> gives = new Dictionary<int, int> { { 16400, 16500 }, { 16404, 18003 }, { 16407, 3001 }, { 16408, 1110 }, { 16409, 1111 }, { 16420, 1112 }, { 2108, 3002 } };
        // Sand dollar, starfish, shell and seaweed: gone from the beach once picked up. And the chest found there.
        static readonly HashSet<int> beach = new HashSet<int> { 2102, 2103, 2104, 2108 };
        const int BeachChest = 2105;
        // Claude's own tree, for friends only.
        const int Private = 16201;

        class Find { internal string Scene; internal float X, Y; internal int Kind; internal string Key { get { return Scene + " " + X + " " + Y; } } }

        static List<Find> there;
        static float nextLook, since, lastCall;
        static string waiting;
        static Vector3 stood;
        static readonly HashSet<string> skipped = new HashSet<string>();
        static int day;

        internal static void Forget()
        {
            there = new List<Find>();
            nextLook = 0f;
            waiting = null;
            skipped.Clear();
            day = -1;
        }

        static List<Find> Look(HashSet<string> reach)
        {
            if (day != DayCycle.Day) skipped.Clear();
            if (Time.unscaledTime >= nextLook || day != DayCycle.Day)
            {
                nextLook = Time.unscaledTime + LookEvery;
                day = DayCycle.Day;
                there = All().ToList();
            }
            return there.Where(f => reach.Contains(f.Scene.ToLowerInvariant()) && !skipped.Contains(f.Key)).ToList();
        }

        // Towns, forests and beaches. Farms have rounds of their own, and mines are for mining.
        internal static bool Wild(SceneSettings scene) { return !scene.playerMap && (scene.mapType == MapType.Normal || scene.mapType == MapType.Forest); }

        static IEnumerable<Find> All()
        {
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                SceneSettings scene;
                if (!SceneSettingsManager.Instance.sceneDictionary.TryGetValue(area.Key, out scene) || !scene || !Wild(scene)) continue;
                foreach (var place in area.Value.Values)
                {
                    var kind = Kind(place);
                    if (kind != 0) yield return new Find { Scene = scene.sceneName, X = place.x / 6f, Y = place.y / 6f * 1.4142135f, Kind = kind };
                }
            }
        }

        // The item it gives, a tree, a chest, or 0 for nothing to take today.
        static int Kind(DecorationPositionData place)
        {
            if (beach.Contains(place.id)) return Gives(place.id);
            var known = SingletonBehaviour<ItemInfoDatabase>.Instance;
            ItemSellInfo info;
            if (place.id <= 0 || !known.allItemSellInfos.TryGetValue(place.id, out info)) return 0;
            if (info.decorationType == DecorationType.FruitTrees)
            {
                ForageTreeSaveData tree = null;
                return place.id != Private && !Chores.Hardwood.Contains(place.id) && Decoration.DeserializeMeta(place.meta, ref tree) && (tree.spot1 || tree.spot2 || tree.spot3) ? Tree : 0;
            }
            ForageableInfo forage;
            var isForage = known.forageableInfos.TryGetValue(place.id, out forage);
            if (!isForage && place.id != BeachChest || isForage && forage.collectionType == ForageCollectType.Breakable) return 0;
            ForageableSaveData data = null;
            if (!Decoration.DeserializeMeta(place.meta, ref data) || !data.active) return 0;
            return !isForage || forage.collectionType == ForageCollectType.Chest ? Chest : Gives(place.id);
        }

        static int Gives(int id)
        {
            int item;
            return gives.TryGetValue(id, out item) ? item : id;
        }

        static string Name(int item)
        {
            ItemSellInfo info;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(item, out info) ? LocalizeText.TranslateText(info.keyName, info.name) : "something";
        }

        static string ToDo(int kind) { return kind == Tree ? "Shake the fruit tree" : kind == Chest ? "Open the chest" : "Pick up: " + Name(kind); }

        // How many things, and "9 trees with fruit, 4 Berry, 1 chest and more, in 12 areas". Null for none.
        internal static string[] Sum(HashSet<string> reach)
        {
            var all = Look(reach);
            if (all.Count == 0) return null;
            var kinds = all.GroupBy(f => f.Kind).OrderByDescending(g => g.Count()).Select(g => g.Count() + " " + (g.Key == Tree ? g.Count() == 1 ? "tree with fruit" : "trees with fruit" : g.Key == Chest ? g.Count() == 1 ? "chest" : "chests" : Name(g.Key))).ToList();
            var areas = all.Select(f => f.Scene).Distinct().Count();
            return new[] { all.Count.ToString(CultureInfo.InvariantCulture), string.Join(", ", kinds.Take(MostKinds).ToArray()) + (kinds.Count > MostKinds ? " and more" : "") + ", in " + areas + (areas == 1 ? " area" : " areas") };
        }

        // Text, person, area, x and y. `skip` is told what is left out.
        internal static List<string[]> Stops(HashSet<string> reach, Action<string> skip)
        {
            var all = Look(reach);
            var stuck = Stuck(all);
            if (stuck != null)
            {
                skipped.Add(stuck.Key);
                all.Remove(stuck);
                skip(ToDo(stuck.Kind));
            }
            var here = ScenePortalManager.ActiveSceneName;
            var around = all.Count(f => Same(f.Scene, here));
            var left = around > 0 ? around + " here, " + all.Count + " in all" : all.Count + " to go";
            return all.Select(f => new[] { ToDo(f.Kind) + "\n" + left, "", f.Scene, f.X.ToString(CultureInfo.InvariantCulture), f.Y.ToString(CultureInfo.InvariantCulture) }).ToList();
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        // The nearest thing, once the player has walked about beside it for long: behind a fence, or no room for it in the bag.
        static Find Stuck(List<Find> all)
        {
            var at = Player.Instance.transform.position;
            var nearest = all.Where(f => Same(f.Scene, ScenePortalManager.ActiveSceneName)).OrderBy(f => Far(f, at)).FirstOrDefault();
            var now = Time.unscaledTime;
            if (nearest == null || Far(nearest, at) > Near * Near) waiting = null;
            else if (nearest.Key != waiting)
            {
                waiting = nearest.Key;
                since = now;
            }
            // Standing still is a pause, not a try.
            else if (Math.Abs(at.x - stood.x) + Math.Abs(at.y - stood.y) < 0.1f) since += now - lastCall;
            stood = at;
            lastCall = now;
            if (waiting == null || now - since < Patience) return null;
            waiting = null;
            return nearest;
        }

        static float Far(Find find, Vector3 at)
        {
            float x = find.X - at.x, y = (find.Y - at.y) / 1.4142135f;
            return x * x + y * y;
        }
    }
}
