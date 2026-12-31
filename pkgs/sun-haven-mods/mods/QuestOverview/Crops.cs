using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace QuestOverview
{
    // Under a crop a quest still wants: how far those in the ground are, else how long one takes from today.
    static class Crops
    {
        const string White = "#FFFFFF", Late = "#FFB0A0";

        static Func<Dictionary<int, int[]>> growing;
        static bool looked;

        internal static void Start()
        {
            Recipes.Read("recipes.txt");
            looked = false;
        }

        // `left`: the quest's days after today, null for no end.
        internal static string Lines(ItemCollectionQuestRequirement wants, int? left)
        {
            if (!looked) growing = Others.Find<Func<Dictionary<int, int[]>>>("FarmRounds.Plugin", "Growing");
            looked = true;
            var planted = growing == null ? null : growing();
            var lines = "";
            foreach (var item in wants.items2)
            {
                if (Player.Instance.Inventory.GetAmount(item.id) >= item.amount) continue;
                bool late;
                var says = Say(item.id, planted, left, out late);
                if (says != null) lines += "<color=" + (late ? Late : White) + ">   " + (wants.items2.Count > 1 ? Name(item.id) + ": " : "") + says + "</color>\n";
            }
            return lines;
        }

        static string Say(int item, Dictionary<int, int[]> planted, int? left, out bool late)
        {
            late = false;
            int[] there;
            if (planted != null && planted.TryGetValue(item, out there))
            {
                late = there[1] > left;
                return there[0] + " planted, " + (there[1] == 0 ? "ripe now" : "ripe in " + Days(there[1])) + (late ? ", too late" : "");
            }
            var known = SingletonBehaviour<ItemInfoDatabase>.Instance.cropInfos;
            var crops = Recipes.Seeds.Where(s => s.Value.Crop == item && known.ContainsKey(s.Key) && known[s.Key].cropStages != null && known[s.Key].cropStages.Length > 0).Select(s => known[s.Key]).ToList();
            if (crops.Count == 0) return null;
            var crop = crops.OrderBy(Seasons.Growing).First();
            var days = Seasons.Growing(crop);
            late = days > left;
            var now = Seasons.Left(crop.seasons) != Seasons.Over;
            return Days(days) + " to grow" + (now ? "" : ", only in " + string.Join(" and ", crop.seasons.Select(s => s.ToString()).ToArray())) + (late ? ", too late" : "");
        }

        static string Days(int days) { return days + (days == 1 ? " day" : " days"); }

        static string Name(int id)
        {
            var item = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[id];
            return LocalizeText.TranslateText(item.keyName, item.name);
        }
    }
}
