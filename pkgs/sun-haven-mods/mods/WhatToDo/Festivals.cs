using System;
using System.Collections.Generic;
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
        }

        const int Community = 18013, Shard = 18015, Evening = 18, Over = 23;
        static readonly Festival[] all =
        {
            new Festival { Quest = "GardenFestival", Name = "Garden Festival", Season = Season.Spring, Day = 14, Takes = "gold, and for a few things orbs or tickets" },
            new Festival { Quest = "LanternFestival", Name = "Lantern Festival", Season = Season.Spring, Day = 28, Opens = 19 },
            new Festival { Quest = "PetFestival", Name = "Pet Race", Season = Season.Summer, Day = 7 },
            new Festival { Quest = "MusicFestival", Name = "Music Festival", Season = Season.Summer, Day = 14 },
            new Festival { Quest = "SummerBBQ", Name = "Beach Barbecue", Season = Season.Summer, Day = 28, Token = Community },
            new Festival { Quest = "Witherball", Name = "Witherball", Season = Season.Fall, Day = 7, Opens = 18, Takes = "tickets", Invited = true },
            new Festival { Quest = "MushroomFestival", Name = "Mushroom Festival", Season = Season.Fall, Day = 14, Token = Community },
            new Festival { Quest = "Halloween", Name = "Halloween Festival", Season = Season.Fall, Day = 28, Token = Community },
            new Festival { Quest = "SnaccoonFestival", Name = "Snaccoon Festival", Season = Season.Winter, Day = 7, Takes = "orbs", Token = Shard, Invited = true },
            new Festival { Quest = "SnowFest", Name = "Snowball Fight", Season = Season.Winter, Day = 14 },
            new Festival { Quest = "WinterFestival", Name = "Winter Festival", Season = Season.Winter, Day = 28 },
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
            return "Its stalls take " + festival.Takes + tokens + ".";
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
