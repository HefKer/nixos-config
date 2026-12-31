using System;
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace QuestGuide
{
    // Where the player gets an item from, for one no quest has its own place for.
    public partial class Plugin
    {
        // A thing made from things that are made themselves: this many steps are told at once.
        const int Deepest = 3;
        static readonly string[] seasonNames = { "Spring", "Summer", "Fall", "Winter" };

        static Trip walked;
        static string walkedFrom;
        static float walkedUntil;

        // The first way that can be walked to now, else the first there is. Null when none is known.
        static Stop Source(string quest, int item, int amount, int depth)
        {
            Stop first = null;
            foreach (var way in Ways(quest, item, amount, depth))
            {
                if (way.Spots.Count == 0 || way.Spots.Any(CanWalkTo)) return way;
                first = first ?? way;
            }
            return first;
        }

        static IEnumerable<Stop> Ways(string quest, int item, int amount, int depth)
        {
            var name = ItemName(item);
            var season = (int)SingletonBehaviour<DayCycle>.Instance.Season;
            Func<Spot, string> get = at => "Get " + name + (at.Npc == null ? "" : " from " + NpcName(at.Npc));

            var own = places.Item(quest, item);
            if (own.Count > 0) yield return new Stop(own, get);
            // Whichever is nearest of what takes no work.
            var easy = new List<Stop>();
            var shops = places.Shop(item, season);
            if (shops.Count > 0) easy.Add(new Stop(shops, get));
            var lying = places.Source("find", item);
            if (lying.Count > 0) easy.Add(new Stop(lying, "Pick up " + name));
            if (places.Facts("beach", item).Count > 0) easy.Add(new Stop(In("beachrevamp"), "Pick up " + name + " on the beach"));
            var trees = places.Source("tree", item);
            if (trees.Count > 0) easy.Add(new Stop(trees, "Pick " + name + " from a tree"));
            if (easy.Count > 0) yield return Any(easy);
            var rocks = places.Source("break", item);
            if (rocks.Count > 0) yield return new Stop(rocks, "Break something for " + name);

            var waters = places.Facts("fish", item);
            if (waters.Count > 0)
            {
                var now = waters.Where(f => Seasons(f[3]).Contains(season)).Select(f => new Spot { Scene = f[2] }).ToList();
                yield return now.Count > 0
                    ? new Stop(now, "Fish for " + name)
                    : new Stop("Fish for " + name + ", bites only in " + Named(waters.SelectMany(f => Seasons(f[3]))));
            }
            foreach (var f in places.Facts("grow", item)) yield return Grow(name, f, season, depth);
            foreach (var f in places.Facts("mine", item)) yield return Mine(name, item, int.Parse(f[2]), int.Parse(f[3]));
            foreach (var f in places.Facts("hint", item)) yield return new Stop("Get " + name + "\n" + string.Join(" ", f, 2, f.Length - 2));
            foreach (var f in places.Facts("craft", item))
            {
                var made = Craft(name, f, amount - Held(item), depth);
                if (made != null) yield return made;
            }
            var enemies = places.Source("enemy", item);
            if (enemies.Count > 0) yield return new Stop(enemies, at => "Get " + name + ", dropped by " + at.From);
            var animals = places.Facts("animal", item);
            if (animals.Count > 0) yield return new Stop("Get " + name + " from farm animals: " + string.Join(", ", animals.Select(f => string.Join(" ", f, 2, f.Length - 2)).ToArray()));
        }

        // f: grow ITEM SEED DAYS SEASONS FARM
        static Stop Grow(string name, string[] f, int season, int depth)
        {
            var seed = int.Parse(f[2]);
            var seasons = Seasons(f[4]);
            var plan = "Grow " + name + ": " + f[3] + " days" + (seasons.Count == 4 ? "" : ", only in " + Named(seasons));
            if (!seasons.Contains(season)) return new Stop(plan);
            if (Held(seed) > 0) return new Stop(In(f[5]), plan + "\nPlant your " + ItemName(seed));
            var from = depth < Deepest ? Source(null, seed, 1, depth + 1) : null;
            return Then(plan + "\nNone planted yet?", from, " ");
        }

        static Stop Mine(string name, int item, int first, int last)
        {
            var todo = "Mine " + name + ", floors " + first + " to " + last + " of the mines";
            var here = ScenePortalManager.ActiveSceneName ?? "";
            int floor, best = Mines.Richest(item);
            if (best > 0) todo += "\nOf those open to you, most is on floor " + best;
            var there = here.StartsWith("mines", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(here.Substring(5).TrimEnd('a', 'b'), out floor) && floor >= first && floor <= last;
            return there ? new Stop(todo + "\nIt is on this floor") : new Stop(In("quarry"), todo);
        }

        // f: craft ITEM IDxN,IDxN STATION. Null when something it takes has no known source.
        static Stop Craft(string name, string[] f, int amount, int depth)
        {
            var needs = f[2].Split(',').Select(n => Array.ConvertAll(n.Split('x'), int.Parse)).ToList();
            amount = Math.Max(1, amount);
            var plan = "Make " + name + " (" + string.Join(" ", f, 3, f.Length - 3) + "): "
                + string.Join(", ", needs.Select(n => n[1] * amount + " " + ItemName(n[0])).ToArray());
            var lacking = needs.FirstOrDefault(n => Held(n[0]) < n[1] * amount);
            if (lacking == null) return new Stop(plan + "\nYou have it all");
            if (depth >= Deepest) return new Stop(plan);
            var from = Source(null, lacking[0], lacking[1] * amount, depth + 1);
            return from == null && depth > 1 ? null : Then(plan, from, "\n");
        }

        static Stop Then(string plan, Stop next, string between)
        {
            return next == null ? new Stop(plan) : new Stop(next.Spots, at => plan + between + next.Todo(at));
        }

        static List<Spot> In(string scene) { return new List<Spot> { new Spot { Scene = scene } }; }
        static int Held(int item) { return Player.Instance.Inventory.GetAmount(item); }
        static List<int> Seasons(string list) { return list.Split(',').Select(int.Parse).ToList(); }
        static string Named(IEnumerable<int> seasons) { return string.Join(" and ", seasons.Distinct().OrderBy(s => s).Select(s => seasonNames[s]).ToArray()); }

        // The quest log asks this for every quest twice a second.
        static bool CanWalkTo(Spot spot)
        {
            var here = (ScenePortalManager.ActiveSceneName ?? "").ToLowerInvariant();
            if (walked == null || walkedFrom != here || UnityEngine.Time.unscaledTime >= walkedUntil)
            {
                walked = places.Walk(here, 0f, 0f, Unlocked);
                walkedFrom = here;
                walkedUntil = UnityEngine.Time.unscaledTime + 0.5f;
            }
            return Find(spot).Exists(s => walked.Reaches(s.Scene));
        }
    }
}
