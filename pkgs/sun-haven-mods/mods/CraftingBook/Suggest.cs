using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using UnityEngine;

namespace CraftingBook
{
    // Something useful a station with little left to do could be making.
    class Idea
    {
        internal Craft Craft;
        internal int Times;
        internal string Why, Station, Where;
        internal float Minutes;
        internal bool Idle;
    }

    // Chest Terminal says what is worth making, and the stations who has time for it.
    static class Suggest
    {
        const float LookEvery = 5f;
        // In game minutes: what counts as nearly done, and how much to give a station at once.
        const float Low = 120f, Fill = 12f * 60f;
        const int PerStation = 2;

        static Func<List<string[]>> ideas;
        static bool looked;
        static float nextLook;
        static List<Idea> known = new List<Idea>();
        // What one takes, once its station has told.
        static readonly Dictionary<string, float> minutes = new Dictionary<string, float>();

        internal static void Start()
        {
            looked = false;
            Forget();
        }

        internal static void Forget()
        {
            nextLook = 0f;
            known = new List<Idea>();
            minutes.Clear();
        }

        internal static List<Idea> All()
        {
            if (!looked) ideas = Others.Find<Func<List<string[]>>>("ChestTerminal.Plugin", "WorthMaking");
            looked = true;
            if (ideas == null || Time.unscaledTime < nextLook) return known;
            nextLook = Time.unscaledTime + LookEvery;
            known = new List<Idea>();
            var some = ideas();
            if (some.Count == 0) return known;
            Benches.Look();
            var recipes = Recipes.All.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First());
            var full = new Dictionary<string, int>();
            foreach (var one in some)
            {
                Craft craft;
                if (!recipes.TryGetValue(one[0], out craft)) continue;
                List<Bench> free;
                bool idle;
                if (!Benches.Free(craft, Low, out free, out idle)) continue;
                var station = Recipes.Stations[free[0].Id];
                int already;
                full.TryGetValue(station, out already);
                if (already == PerStation) continue;
                var most = int.Parse(one[1], System.Globalization.CultureInfo.InvariantCulture);
                var times = 0;
                Benches.Ask(craft, (table, recipe) =>
                {
                    var each = minutes[craft.Name] = Math.Max(1f, Benches.Minutes(table, recipe));
                    times = Math.Min(most, Math.Max(1, (int)(free.Count * Fill / each)));
                    while (times > 0 && !table.CanCraft(recipe, times)) times--;
                });
                // One the game has yet to load answers by the next look.
                if (times == 0) continue;
                full[station] = already + 1;
                known.Add(new Idea { Craft = craft, Times = times, Why = one[2], Station = station, Where = free[0].Where, Minutes = minutes[craft.Name] * times / free.Count, Idle = idle });
            }
            return known;
        }

        internal static string Detail(Idea idea)
        {
            var takes = idea.Craft.Needs.GroupBy(n => n.Key).Select(g => (g.Sum(idea.Craft.Takes) * idea.Times).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " " + Known.Name(g.Key));
            return idea.Why + ". " + idea.Station + (idea.Where == "" ? "" : " in " + idea.Where) + (idea.Idle ? " is idle" : " is nearly done") + ". Takes " + string.Join(", ", takes.ToArray()) + ", " + Span.Text(idea.Minutes) + ".";
        }
    }
}
