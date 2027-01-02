// Compiled into each mod: what a totem or scarecrow does for the crops around it, with what the player turned off in the game's settings left out.
using System.Collections.Generic;
using Wish;

namespace Shared
{
    internal static class Totems
    {
        static readonly Dictionary<int, string> always = new Dictionary<int, string>
        {
            { 10696, "2 gold for each day a crop stood near it" },
            { 10735, "a better chance of an extra crop" },
            { 10733, "2 farming experience for each crop harvested near it" },
            { 10732, "2 mining experience for each crop harvested near it" },
            { 10699, "2 combat experience for each crop harvested near it" },
            { 10692, "2 exploration experience for each crop harvested near it" },
            { 10731, "2 fishing experience for each crop harvested near it" },
            { 10694, "crops near it grow 15% faster" },
            { 10695, "a fifth of the crops near it stay watered overnight" },
        };
        // Against what one season brings, by that season.
        static readonly Dictionary<int, Season> pests = new Dictionary<int, Season> { { 10678, Season.Spring }, { 10729, Season.Summer }, { 10719, Season.Fall }, { 10730, Season.Winter } };
        static readonly Dictionary<int, Season> weather = new Dictionary<int, Season> { { 10736, Season.Summer }, { 10734, Season.Fall }, { 10737, Season.Winter } };

        // Best first.
        internal static IEnumerable<int> All { get { return new[] { 10695, 10694, 10735, 10696, 10733, 10732, 10699, 10692, 10731, 10678, 10729, 10719, 10730, 10736, 10734, 10737 }; } }

        // Null for nothing now.
        internal static string Does(int id)
        {
            string does;
            if (always.TryGetValue(id, out does)) return does;
            var now = SingletonBehaviour<DayCycle>.Instance.Season;
            Season season;
            if (pests.TryGetValue(id, out season)) return season == now && !Settings.DisableSeasonalPests ? "keeps pests off the crops near it" : null;
            if (weather.TryGetValue(id, out season) && season == now && !Settings.DisableSeasonalCropEffects) return "keeps most " + (now == Season.Summer ? "fire" : now == Season.Fall ? "vines" : "frost") + " off the crops near it";
            return null;
        }

        // Of no use in any season, as the player plays.
        internal static bool Useless(int id)
        {
            return pests.ContainsKey(id) && Settings.DisableSeasonalPests || weather.ContainsKey(id) && Settings.DisableSeasonalCropEffects;
        }
    }
}
