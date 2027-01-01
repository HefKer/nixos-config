// Compiled into each mod: how long the season still lasts for something that grows, and what bites in it.
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace Shared
{
    internal static class Seasons
    {
        internal const int Month = 28;
        internal const int Over = -1;

        // The days left after today in which it still grows, seasons in a row counted together. Null for no end, Over out of season.
        internal static int? Left(ICollection<Season> grows)
        {
            Season house;
            // A greenhouse stays in its season.
            if (GreenhouseUtilities.TryGetGreenhouseSeason(ScenePortalManager.ActiveSceneName, out house)) return grows.Contains(house) ? (int?)null : Over;
            if (grows.Distinct().Count() >= 4) return null;
            var now = (int)SingletonBehaviour<DayCycle>.Instance.Season;
            if (!grows.Contains((Season)now)) return Over;
            var left = Month - DayCycle.MonthDay;
            for (var next = now + 1; grows.Contains((Season)(next % 4)); next++) left += Month;
            return left;
        }

        // From planting to ripe, watered every day.
        internal static int Growing(CropInfo crop) { return crop.cropStages[crop.cropStages.Length - 1]; }

        // What the game picks from there now.
        internal static RandomFishArray Today(FishSpawner spot)
        {
            if (!spot.hasSeasonalFish) return spot.fish;
            var season = SingletonBehaviour<DayCycle>.Instance.Season;
            return season == Season.Spring ? spot.fishSpring : season == Season.Summer ? spot.fishSummer : season == Season.Fall ? spot.fishFall : spot.fishWinter;
        }

        internal static string On(int daysAhead)
        {
            var day = DayCycle.MonthDay + daysAhead - 1;
            return (Season)(((int)SingletonBehaviour<DayCycle>.Instance.Season + day / Month) % 4) + " " + (day % Month + 1);
        }
    }
}
