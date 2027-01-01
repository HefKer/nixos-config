using System;
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace QuestGuide
{
    // One line on how to get an item, to weigh whether it is worth it.
    public partial class Plugin
    {
        const string Good = "0", Luck = "1", No = "2";

        // For What To Do: how likely it is, 0 for can be done, 1 for takes luck, 2 for not now, and how. Crafting aside. Null when nothing is known.
        // `days` is how long there is, 0 for no end.
        public static string[] Hint(int item, int days)
        {
            if (parts.Off(Guiding) || !Player.Instance) return null;
            try { return Hints(item, days).OrderBy(h => h[0]).FirstOrDefault(); }
            catch (Exception e) { parts.TurnOff(Guiding, e); }
            return null;
        }

        static IEnumerable<string[]> Hints(int item, int days)
        {
            var season = (int)SingletonBehaviour<DayCycle>.Instance.Season;
            var shops = places.Shop(item, season);
            if (shops.Count > 0) yield return At(shops, "sold", Good);
            var lying = places.Source("find", item);
            if (lying.Count > 0) yield return At(lying, "lies around", Good);
            if (places.Facts("beach", item).Count > 0) yield return At(In("beachrevamp"), "washes up", Good);
            var trees = places.Source("tree", item);
            if (trees.Count > 0) yield return At(trees, "grows on trees", Good);
            foreach (var f in places.Facts("mine", item))
            {
                var best = Mines.Richest(item);
                if (best > 0) yield return new[] { Good, "mine it, most is on floor " + best };
                else yield return new[] { Mines.Known.Contains(item) ? No : Good, "mined on floors " + f[2] + " to " + f[3] + (Mines.Known.Contains(item) ? ", none open to you yet" : "") };
            }
            var waters = places.Facts("fish", item);
            if (waters.Count > 0)
            {
                var now = waters.Where(f => Seasons(f[3]).Contains(season)).Select(f => new Spot { Scene = f[2] }).ToList();
                yield return now.Count > 0 ? At(now, "fish for it", Good) : new[] { No, "a fish that bites only in " + Named(waters.SelectMany(f => Seasons(f[3]))) };
            }
            foreach (var f in places.Facts("grow", item)) yield return Growing(f, season, days);
            var rocks = places.Source("break", item);
            if (rocks.Count > 0) yield return At(rocks, "break things for it", Luck);
            foreach (var f in places.Facts("hint", item)) yield return new[] { Good, char.ToLowerInvariant(f[2][0]) + string.Join(" ", f, 2, f.Length - 2).Substring(1) };
            var animals = places.Facts("animal", item);
            if (animals.Count > 0) yield return new[] { Luck, "comes from farm animals: " + string.Join(", ", animals.Select(f => string.Join(" ", f, 2, f.Length - 2)).ToArray()) };
            var enemies = places.Source("enemy", item);
            if (enemies.Count > 0)
            {
                var near = enemies.Find(CanWalkTo);
                yield return At(enemies, "dropped by " + (near ?? enemies[0]).From, Luck);
            }
        }

        // f: grow ITEM SEED DAYS SEASONS FARM
        static string[] Growing(string[] f, int season, int days)
        {
            var seasons = Seasons(f[4]);
            if (!seasons.Contains(season)) return new[] { No, "grows only in " + Named(seasons) };
            var takes = "takes " + f[3] + " days to grow";
            if (days > 0 && int.Parse(f[3]) > days) return new[] { No, takes + ", too long for this" };
            var seed = int.Parse(f[2]);
            var from = Held(seed) > 0 ? null : Hints(seed, 0).OrderBy(h => h[0]).FirstOrDefault();
            return new[] { Good, takes + (Held(seed) > 0 ? ", and you have seeds" : from == null ? "" : ", seeds " + from[1]) };
        }

        // A place the player can't get to isn't named.
        static string[] At(List<Spot> spots, string how, string chance)
        {
            var spot = spots.Find(CanWalkTo);
            if (spot == null) return new[] { No, "comes from a place you can't walk to now" };
            if (spot.Npc != null) return new[] { chance, how + " by " + NpcName(spot.Npc) };
            string name;
            SceneName(spot.Scene);
            return new[] { chance, how + (sceneNames.TryGetValue(spot.Scene, out name) ? " in " + name : "") };
        }
    }
}
