using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace FarmRounds
{
    // What is still needed and can't be had once the season ends. Only what the player has had before: the rest would be a spoiler.
    static class LastChance
    {
        const int Week = 7;

        static Func<Dictionary<int, int>> museumWants;
        static Func<Dictionary<int, string>> questWants;
        static Func<int, string> dishLine;
        static bool lookedForOthers;

        internal static void Forget() { lookedForOthers = false; }

        static void LookForOthers()
        {
            if (lookedForOthers) return;
            museumWants = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "MuseumWants");
            questWants = Others.Find<Func<Dictionary<int, string>>>("ItemMarks.Plugin", "QuestWants");
            dishLine = Others.Find<Func<int, string>>("ChestTerminal.Plugin", "DishLine");
            lookedForOthers = true;
        }

        internal static List<string> Look()
        {
            var lines = new List<string>();
            var left = Seasons.Month - DayCycle.MonthDay;
            if (left >= Week) return lines;
            var season = SingletonBehaviour<DayCycle>.Instance.Season;
            var had = SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Encylopdeia;
            foreach (var fish in Recipes.Seasonal.Where(f => f.Value == season && had.ContainsKey((short)f.Key)))
            {
                var why = Why(fish.Key);
                if (why != null) lines.Add("Catch " + Name(fish.Key) + " (" + why + ")");
            }
            foreach (var seed in Recipes.Seeds.Where(s => had.ContainsKey((short)s.Value.Crop)))
            {
                CropInfo crop;
                if (!SingletonBehaviour<ItemInfoDatabase>.Instance.cropInfos.TryGetValue(seed.Key, out crop) || crop.cropStages.Length == 0) continue;
                if (!crop.seasons.Contains(season) || crop.seasons.Contains((Season)(((int)season + 1) % 4))) continue;
                var spare = left - Seasons.Growing(crop);
                var why = spare < 0 ? null : Why(seed.Value.Crop);
                if (why != null) lines.Add("Plant " + Name(seed.Value.Crop) + (spare == 0 ? " today" : " by day " + (DayCycle.MonthDay + spare)) + " (" + why + ")");
            }
            return lines;
        }

        // Null when it isn't needed, or there is enough.
        internal static string Why(int id)
        {
            LookForOthers();
            var museum = museumWants == null ? null : museumWants();
            var quests = questWants == null ? null : questWants();
            int wanted;
            var owned = Player.Instance.Inventory.GetAmount(id) + Stock.InChests(id).Sum(c => c.Value);
            if (museum != null && museum.TryGetValue(id, out wanted) && owned < wanted) return "museum";
            if (owned > 0) return null;
            if (quests != null && quests.ContainsKey(id)) return "quest";
            return dishLine != null && dishLine(id) != null ? "new dish" : null;
        }

        internal static string Name(int id)
        {
            var info = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
            return LocalizeText.TranslateText(info.keyName, info.name);
        }
    }
}
