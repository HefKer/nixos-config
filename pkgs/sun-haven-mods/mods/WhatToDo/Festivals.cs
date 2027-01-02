using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Shared;
using Wish;

namespace WhatToDo
{
    // Festivals: told of the evening before, and led to once they start.
    static class Festivals
    {
        // By the start of its quests' names: the day of the month, and the season unless it comes in each.
        class Festival
        {
            internal string Quest, Name, Takes = "gold";
            internal int Day, Opens = 12;
            internal Season? Season;
            // What its stalls take besides.
            internal int Token;
            // Only for who knows its town, which the game's own quest the day before tells.
            internal bool Invited;
            // What its stalls sell that makes stronger for good, and for how much. From the game's shop lists.
            internal string Foods = "";
        }

        const int Community = 18013, Shard = 18015, Evening = 18, Over = 23;
        static readonly Festival[] all =
        {
            new Festival { Quest = "GardenFestival", Name = "Garden Festival", Season = Season.Spring, Day = 14, Takes = "gold, and for a few things orbs or tickets", Foods = "30073:950,30074:850,30076:850,30077:700" },
            new Festival { Quest = "LanternFestival", Name = "Lantern Festival", Season = Season.Spring, Day = 28, Opens = 19, Foods = "3684:250,3685:750,3686:1000,3687:1000,3688:2000,11557:1500,11558:900,11559:500,11560:2000,11561:400,11562:1500,11563:2100,11565:1200,11566:800,11567:600,11568:500" },
            new Festival { Quest = "PetFestival", Name = "Pet Race", Season = Season.Summer, Day = 7, Foods = "30078:700,30079:900,30081:1000" },
            new Festival { Quest = "MusicFestival", Name = "Music Festival", Season = Season.Summer, Day = 14, Foods = "3927:1750,3928:1750,3929:2000,3930:2000" },
            new Festival { Quest = "SummerBBQ", Name = "Beach Barbecue", Season = Season.Summer, Day = 28, Token = Community, Foods = "3931:850,3932:850,3933:850,3934:850,3936:850,3935:1750,3938:1000,3939:1000,3940:1750,3941:1750,3942:2000,3943:2200" },
            new Festival { Quest = "Witherball", Name = "Witherball", Season = Season.Fall, Day = 7, Opens = 18, Takes = "tickets", Invited = true },
            new Festival { Quest = "MushroomFestival", Name = "Mushroom Festival", Season = Season.Fall, Day = 14, Token = Community, Foods = "30084:850,30086:1000,30089:700" },
            new Festival { Quest = "Halloween", Name = "Halloween Festival", Season = Season.Fall, Day = 28, Token = Community, Foods = "11534:1500,11535:2000,11536:1500,11541:2500,11542:1000,11543:1000,11545:1000,11547:1000,11548:1000" },
            new Festival { Quest = "SnaccoonFestival", Name = "Snaccoon Festival", Season = Season.Winter, Day = 7, Takes = "orbs", Token = Shard, Invited = true, Foods = "3043:40,30101:20,30103:30,30105:40" },
            new Festival { Quest = "SnowFest", Name = "Snowball Fight", Season = Season.Winter, Day = 14, Foods = "30090:750,30091:750,30093:700,30094:700" },
            new Festival { Quest = "WinterFestival", Name = "Winter Festival", Season = Season.Winter, Day = 28, Foods = "3684:250,3685:750,3686:1000,3687:1000,3688:2000,11500:1000,11501:1500,11502:1500,11503:1500,11504:2000,11505:2000,11506:1500,11529:1500,11530:1500,11531:1500,11557:1500,11558:900,11559:500,11560:2000,11561:400,11562:1500,11563:2100,11565:1200,11566:800,11567:600,11568:500" },
            new Festival { Quest = "FurnFest", Name = "Furniture Festival", Day = 21, Token = Community },
        };

        // The days it has been told and led on.
        static int told, led;
        static bool looked;
        static Func<string, bool> guide;
        static Func<string> shown;

        internal static void Start()
        {
            told = led = 0;
            looked = false;
        }

        static IEnumerable<Quest> Quests(Festival festival)
        {
            return Player.Instance.QuestList.questLog.Values.Select(b => b.quest).Where(q => !q.questAsset.hidden && q.name.StartsWith(festival.Quest, StringComparison.Ordinal));
        }

        static Festival On(int day)
        {
            var season = SingletonBehaviour<DayCycle>.Instance.Season;
            return all.FirstOrDefault(f => f.Day == day && (f.Season ?? season) == season);
        }

        static Festival Tomorrow()
        {
            var next = On(DayCycle.MonthDay + 1);
            return next == null || next.Invited && !Quests(next).Any() ? null : next;
        }

        static string Clock(int hour) { return hour == 12 ? "noon" : hour - 12 + " pm"; }

        static string Bring(Festival festival)
        {
            var tokens = festival.Token == 0 ? "" : " and " + Tasks.ItemName(festival.Token) + " (you have " + Tasks.Owned(festival.Token) + ")";
            return "Its stalls take " + festival.Takes + tokens + "." + Foods(festival);
        }

        // How much to have for the foods there still worth eating, besides what the player has of them.
        static string Foods(Festival festival)
        {
            int kinds = 0, first = 0, all = 0;
            foreach (var food in festival.Foods.Split(',').Where(f => f != "").Select(f => f.Split(':').Select(int.Parse).ToArray()))
            {
                var bites = Recipes.Bites(food[0]) - Tasks.Owned(food[0]);
                if (bites <= 0) continue;
                all += bites * food[1];
                if (!Recipes.Uneaten(food[0]) || Tasks.Owned(food[0]) > 0) continue;
                kinds++;
                first += food[1];
            }
            if (all == 0) return "";
            var orbs = festival.Takes == "orbs";
            Func<int, string> sum = n => n.ToString("N0", CultureInfo.InvariantCulture);
            var have = "you have " + sum(orbs ? GameSave.Orbs : GameSave.Coins) + ").";
            var coin = orbs ? " orbs" : " gold";
            if (kinds == 0) return " Have " + sum(all) + coin + " ready for more of the food there that makes you stronger for good (" + have;
            return " Have " + sum(first) + coin + " ready for " + (kinds == 1 ? "a new food" : kinds + " new foods") + " there that " + (kinds == 1 ? "makes" : "make") + " you stronger for good (" + (all > first ? sum(all) + " for every bite that counts, " : "") + have;
        }

        internal static void List(List<Task> tasks)
        {
            var today = On(DayCycle.MonthDay);
            if (today != null)
                foreach (var quest in Quests(today))
                    tasks.Add(new Task { Section = Tasks.Now, Title = quest.questAsset.LocalizedQuestName, Detail = "A festival, today only, from " + Clock(today.Opens) + ". " + Bring(today), Quest = quest.name });
            var next = Tomorrow();
            if (next != null) tasks.Add(new Task { Section = Tasks.Now, Title = "Tomorrow: " + next.Name, Detail = "From " + Clock(next.Opens) + ". " + Bring(next) });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Tick(bool remind, bool lead)
        {
            if (Cutscene.Active || Player.Instance.pause || DayCycle.Day == told && DayCycle.Day == led) return;
            var hour = SingletonBehaviour<DayCycle>.Instance.Time.Hour;
            if (remind && told != DayCycle.Day && hour >= Evening)
            {
                told = DayCycle.Day;
                var next = Tomorrow();
                if (next != null) Plugin.Say("Tomorrow from " + Clock(next.Opens) + ": " + next.Name + ". " + Bring(next));
            }
            var today = lead && led != DayCycle.Day ? On(DayCycle.MonthDay) : null;
            if (today == null || hour < today.Opens || hour >= Over) return;
            led = DayCycle.Day;
            var quest = Quests(today).FirstOrDefault();
            // None once the player has been there.
            if (quest == null || !SingletonBehaviour<DayCycle>.Instance.IncrementTime) return;
            if (!looked)
            {
                looked = true;
                guide = Others.Find<Func<string, bool>>("QuestGuide.Plugin", "Guide");
                shown = Others.Find<Func<string>>("QuestGuide.Plugin", "get_Shown");
            }
            // Whatever the player follows already stays.
            var leads = guide != null && shown != null && shown() == null && guide(quest.name);
            Plugin.Say("The " + today.Name + " has started, until " + Clock(Over) + (leads ? ". Follow the arrow" : ""));
        }
    }
}
