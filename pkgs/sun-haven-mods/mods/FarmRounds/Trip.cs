using System;
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace FarmRounds
{
    // To the water with the most fish still needed, and on to the next once it has no more of them.
    static class Trip
    {
        const float LookEvery = 2f;

        class Spot { internal string Scene, X, Y; internal List<int> Needed; }

        static List<Spot> spots;
        static float nextLook;
        static int day;
        static string to;

        internal static void Forget()
        {
            spots = new List<Spot>();
            nextLook = 0f;
            day = -1;
            to = null;
        }

        // `waters` are Quest Guide's: area, x, y and what bites there by season, commas between.
        static void Look(Func<List<string[]>> waters)
        {
            if (UnityEngine.Time.unscaledTime < nextLook && day == DayCycle.Day) return;
            nextLook = UnityEngine.Time.unscaledTime + LookEvery;
            day = DayCycle.Day;
            var season = (int)SingletonBehaviour<DayCycle>.Instance.Season;
            var needs = new Dictionary<int, bool>();
            spots = waters().Select(w => new Spot { Scene = w[0], X = w[1], Y = w[2], Needed = w[3 + season] == "-" ? new List<int>() : w[3 + season].Split(',').Select(int.Parse).Where(f =>
            {
                bool need;
                if (!needs.TryGetValue(f, out need)) needs[f] = need = LastChance.Why(f) != null;
                return need;
            }).ToList() }).Where(s => s.Needed.Count > 0).ToList();
        }

        // How many kinds, and which. Null for none.
        internal static string[] Sum(Func<List<string[]>> waters)
        {
            Look(waters);
            var all = spots.SelectMany(s => s.Needed).Distinct().ToList();
            return all.Count == 0 ? null : new[] { all.Count.ToString(), string.Join(", ", Water.Named(all).ToArray()) };
        }

        // One place at a time: text, person, area, x and y.
        internal static List<string[]> Stops(Func<List<string[]>> waters)
        {
            Look(waters);
            var here = ScenePortalManager.ActiveSceneName;
            var next = spots.FirstOrDefault(s => Key(s) == to)
                ?? spots.OrderBy(s => string.Equals(s.Scene, here, StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenByDescending(s => s.Needed.Count).FirstOrDefault();
            to = next == null ? null : Key(next);
            if (next == null) return new List<string[]>();
            return new List<string[]> { new[] { "Fish here: " + string.Join(", ", Water.Named(next.Needed).ToArray()), "", next.Scene, next.X, next.Y } };
        }

        static string Key(Spot spot) { return spot.Scene + " " + spot.X + " " + spot.Y; }
    }
}
