using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace FarmRounds
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.farmrounds";
        public const string Name = "Farm Rounds";

        const string Rounds = "showing what the farms need", Last = "showing what goes out of season", Bedtime = "reminding before bed", Fishing = "showing what bites here";
        const string Foraging = "the foraging round", ForageTitle = "Foraging", Trips = "fishing trips", TripTitle = "Fishing trip";
        const string RoundOf = "Round: ";
        const float CountEvery = 15f, CountOnRound = 3f;
        const int MostStops = 40, TreesWorthATrip = 10, MostFish = 5, MostJobs = 8, MostLast = 5, MostBedtime = 5;

        static Parts parts;
        static ConfigEntry<bool> rounds, last, bedtime, fishing, trips;
        static ConfigEntry<int> fruit;
        static FieldInfo trackingPanel;
        static Card farms, season, fish;
        static List<Job> jobs;
        static Dictionary<int, int[]> growing, planted;
        static IEnumerator<bool> counting;
        static List<Job> counted;
        static List<string> leaving;
        static float nextCount, countedAt;
        static int countedIn, countedOn;
        static bool asking;
        // Quest Guide's arrow, and where it leads now.
        static Func<string, string, string, string, float, float, bool> lead;
        static Func<string> leading;
        static Func<string, Func<List<string[]>>, bool> tour;
        static Func<HashSet<string>> reach;
        static Func<List<string[]>> waters;
        static Func<List<string>> birthdays, regrets;
        static bool lookedForOthers, known;
        static Func<List<string>> chosen;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            jobs = new List<Job>();
            growing = new Dictionary<int, int[]>();
            leaving = new List<string>();
            farms = new Card("Farm Rounds");
            season = new Card("Farm Rounds Season");
            fish = new Card("Farm Rounds Fish");
            Water.Forget();
            counting = null;
            nextCount = 0f;
            countedIn = countedOn = -1;
            trackingPanel = null;
            LastChance.Forget();
            Forage.Forget();
            Trip.Forget();
            asking = lookedForOthers = known = false;
            rounds = Config.Bind("Card", "Show what the farms need", true,
                "A card among your tracked quests lists ripe and dry crops, fruit, full machines and animals on every farm. Click a line to be led there.");
            fruit = Config.Bind("Card", "Fruit on a tree", 3, new ConfigDescription("A fruit tree is listed once it bears this many. It holds 3, and they stay on it until picked.", new AcceptableValueRange<int>(1, 3)));
            last = Config.Bind("Card", "Show what goes out of season", true,
                "In a season's last week, a card lists fish and crops you have had before that the museum, a quest or a dish not eaten yet still needs.");
            bedtime = Config.Bind("Bed", "Remind before bed", true,
                "Going to bed first shows what you would miss: a quest's last day, a birthday without a gift, something needed in the shipping portal, dry crops and hungry animals.");
            fishing = Config.Bind("Card", "Show fish to catch here", true,
                "Near water, or with a fishing rod in hand, a card lists what bites there today and the museum, a quest or a dish not eaten yet still needs. Fish you never caught aren't named.");
            var harmony = new Harmony(Id);
            Stock.Forget();
            parts.Start(Rounds, () =>
            {
                Recipes.Read("recipes.txt");
                Tracker(harmony);
            });
            parts.Start(Foraging, () => { });
            trips = Config.Bind("Card", "Offer fishing trips", true, "What To Do offers to lead you to the water with the most fish that the museum, a quest or a dish not eaten yet still needs.");
            parts.Start(Trips, () => Farm.Read("chests.txt"));
            parts.Start(Last, () =>
            {
                Farm.Read("chests.txt");
                Recipes.Read("recipes.txt");
                Tracker(harmony);
            });
            parts.Start(Fishing, () =>
            {
                Farm.Read("chests.txt");
                Tracker(harmony);
            });
            parts.Start(Bedtime, () =>
            {
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Player), "RequestSleep")), Parts.Patch(typeof(Plugin), "BeforeSleep"), finalizer: Parts.Patch(typeof(Plugin), "AfterSleep"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(DialogueController), "PushDialogue")), Parts.Patch(typeof(Plugin), "BeforeDialogue"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Rounds, rounds.Value) + ", " + parts.State(Last, last.Value) + ", " + parts.State(Fishing, fishing.Value) + ", " + parts.State(Bedtime, bedtime.Value) + ", " + parts.State(Foraging) + ", " + parts.State(Trips, trips.Value));
        }

        static void Tracker(Harmony harmony)
        {
            if (trackingPanel != null) return;
            trackingPanel = Parts.Need(AccessTools.DeclaredField(typeof(QuestList), "questTrackingPanel"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "ResizeQuestTrackingPanel")), postfix: Parts.Patch(typeof(Plugin), "AfterTracker"));
        }

        void Update()
        {
            parts.Tell();
            Try(Rounds, Count);
            if (fishing.Value) Try(Fishing, Water.Look);
        }

        static void Try(string part, Action work)
        {
            if (parts.Off(part)) return;
            try { work(); }
            catch (Exception e) { parts.TurnOff(part, e); }
        }

        // One area a frame: a farm holds thousands of things.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Count()
        {
            if (!Player.Instance || GameManager.SceneTransitioning || ScenePortalManager.ActiveSceneIndex < 0)
            {
                counting = null;
                return;
            }
            if (counting == null)
            {
                // On a round, what is done has to leave the list soon.
                if (OnRound() != null) nextCount = Math.Min(nextCount, countedAt + CountOnRound);
                if (Time.unscaledTime < nextCount && countedIn == ScenePortalManager.ActiveSceneIndex && countedOn == DayCycle.Day) return;
                countedAt = Time.unscaledTime;
                nextCount = countedAt + CountEvery;
                countedIn = ScenePortalManager.ActiveSceneIndex;
                countedOn = DayCycle.Day;
                counted = new List<Job>();
                planted = new Dictionary<int, int[]>();
                counting = Chores.Count(counted, planted, fruit.Value).GetEnumerator();
                Try(Last, () => leaving = last.Value ? LastChance.Look() : new List<string>());
            }
            if (counting.MoveNext()) return;
            counting = null;
            known = true;
            growing = planted;
            var here = Farm.Of(ScenePortalManager.ActiveSceneName);
            jobs = counted.OrderBy(j => j.Farm == here ? 0 : 1).ThenBy(j => Array.IndexOf(Farm.All, j.Farm)).ThenBy(j => j.Kind).ToList();
        }

        static void LookForOthers()
        {
            if (lookedForOthers) return;
            lead = Others.Find<Func<string, string, string, string, float, float, bool>>("QuestGuide.Plugin", "Lead");
            leading = Others.Find<Func<string>>("QuestGuide.Plugin", "Leading");
            tour = Others.Find<Func<string, Func<List<string[]>>, bool>>("QuestGuide.Plugin", "Tour");
            reach = Others.Find<Func<HashSet<string>>>("QuestGuide.Plugin", "OnFoot");
            waters = Others.Find<Func<List<string[]>>>("QuestGuide.Plugin", "Waters");
            birthdays = Others.Find<Func<List<string>>>("GiftNotes.Plugin", "Birthdays");
            regrets = Others.Find<Func<List<string>>>("ChestTerminal.Plugin", "Regrets");
            chosen = Others.Find<Func<List<string>>>("TrackAnything.Plugin", "Chosen");
            lookedForOthers = true;
        }

        static void AfterTracker(QuestList __instance)
        {
            Try(Rounds, () => ShowJobs(__instance));
            Try(Last, () => season.Show(__instance, (Transform)trackingPanel.GetValue(__instance), "Last days of " + SingletonBehaviour<DayCycle>.Instance.Season,
                last.Value ? Cut(leaving, MostLast) : new List<string>(), null));
            Try(Fishing, () => fish.Show(__instance, (Transform)trackingPanel.GetValue(__instance), "Fish to catch here", fishing.Value ? Cut(Water.Lines, MostFish) : new List<string>(), null));
            if (parts.Off(Fishing)) fish.Remove();
            if (parts.Off(Rounds)) farms.Remove();
            if (parts.Off(Last)) season.Remove();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowJobs(QuestList log)
        {
            LookForOthers();
            var here = Farm.Of(ScenePortalManager.ActiveSceneName);
            var now = leading == null ? null : leading();
            // What the player put among the quests has a card there.
            var quests = chosen == null ? new List<string>() : chosen();
            var shown = rounds.Value ? jobs.Where(j => !Waits(j.Kind) && !quests.Contains("todo farm " + j.Heading)).ToList() : new List<Job>();
            var lines = Cut(shown.Select(j =>
            {
                var line = j.Text + (j.Farm == here ? "" : ", " + j.Farm.Name);
                return now == j.Heading ? "<color=" + Vanilla.Green + ">" + line + "</color>" : line;
            }).ToList(), MostJobs);
            var all = here != null && tour != null && shown.Count(j => j.Farm == here) > 1 ? lines.Count : -1;
            if (all > 0) lines = lines.Concat(new[] { OnRound() == here.Name ? "<color=" + Vanilla.Green + ">Do them all, on the way</color>" : "Do them all, nearest first" }).ToList();
            farms.Show(log, (Transform)trackingPanel.GetValue(log), "Farm rounds", lines, lead == null ? (Action<int>)null : i =>
            {
                if (i == all) StartRound(here.Name);
                if (i == all || i >= shown.Count) return;
                var job = shown[i];
                Try(Rounds, () => lead(job.Heading, job.Text, null, job.Scene, job.X, job.Y));
            });
        }

        // For What To Do: heading, text, farm, area, x, y, an item to show and the kind of work, null before the first count. And what goes out of season.
        public static List<string[]> Jobs()
        {
            if (parts.Off(Rounds) || !known) return null;
            return jobs.Where(j => j.Kind != Kind.Tree || j.Amount >= TreesWorthATrip).Select(j => new[] { j.Heading, j.Text, j.Farm.Name, j.Scene, j.X.ToString(CultureInfo.InvariantCulture), j.Y.ToString(CultureInfo.InvariantCulture), j.Item.ToString(), j.Kind.ToString() }).ToList();
        }

        // Not worth a trip: trees can stand, and Crafting Book empties a station from anywhere.
        static bool Waits(Kind kind) { return kind == Kind.Tree || kind == Kind.Craft; }

        // The farm whose round the player is on, null for none.
        static string OnRound()
        {
            var now = leading == null ? null : leading();
            return now != null && now.StartsWith(RoundOf, StringComparison.Ordinal) ? now.Substring(RoundOf.Length) : null;
        }

        // For What To Do, by farm with more than one thing to do: name, what there is and "on" while the player is led round. Null without Quest Guide.
        public static List<string[]> FarmsToDo()
        {
            List<string[]> all = null;
            Try(Rounds, () =>
            {
                LookForOthers();
                if (tour == null || !known) return;
                all = jobs.Where(j => !Waits(j.Kind)).GroupBy(j => j.Farm).Where(g => g.Sum(j => j.Amount) > 1)
                    .Select(g => new[] { g.Key.Name, string.Join(", ", g.Select(j => j.Text).ToArray()), OnRound() == g.Key.Name ? "on" : "" }).ToList();
            });
            return all;
        }

        // For What To Do: how many things there are to forage on foot, which, and "on" while the player is led to them. Null for none or without Quest Guide.
        public static string[] ForageRound()
        {
            string[] round = null;
            Try(Foraging, () =>
            {
                LookForOthers();
                var sum = tour == null || reach == null ? null : Forage.Sum(reach());
                if (sum != null) round = new[] { sum[0], sum[1], leading != null && leading() == ForageTitle ? "on" : "" };
            });
            return round;
        }

        // To the nearest, and on to the next until all is taken. False when there is nothing to show it on.
        public static bool StartForage() { return StartForageOf(null, null); }

        // For What To Do, each sort of thing to forage by itself: what it goes by, its name, how many, "chop", "shake", "open" or "pick", where, an item for its picture, and "on" while the player is led to them.
        public static List<string[]> ForageSorts()
        {
            var sorts = new List<string[]>();
            Try(Foraging, () =>
            {
                LookForOthers();
                if (tour == null || reach == null) return;
                var now = leading == null ? null : leading();
                sorts = Forage.Sorts(reach()).Select(s => s.Concat(new[] { now == ForageTitle + ": " + s[1] ? "on" : "" }).ToArray()).ToList();
            });
            return sorts;
        }

        // One sort by what it goes by and its name, or all but the wood.
        public static bool StartForageOf(string sort, string name)
        {
            var shows = false;
            Try(Foraging, () =>
            {
                LookForOthers();
                shows = tour != null && reach != null && tour(ForageTitle + (sort == null ? "" : ": " + name), () =>
                {
                    var stops = new List<string[]>();
                    Try(Foraging, () => stops = Forage.Stops(reach(), sort, what => SingletonBehaviour<NotificationStack>.Instance.SendNotification("Left out for today: " + what)));
                    return stops;
                });
            });
            return shows;
        }

        // For Easy Fishing: what a fish is still needed for, null for nothing.
        public static string FishNeed(int fish) { return LastChance.Why(fish); }

        // For What To Do: how many kinds of fish are needed from water to be reached on foot, which, and "on" while the player is led there. Null for none or without Quest Guide.
        public static string[] FishTrip()
        {
            string[] trip = null;
            Try(Trips, () =>
            {
                LookForOthers();
                var sum = !trips.Value || tour == null || waters == null ? null : Trip.Sum(waters);
                if (sum != null) trip = new[] { sum[0], sum[1], leading != null && leading() == TripTitle ? "on" : "" };
            });
            return trip;
        }

        // False when there is nothing to show it on.
        public static bool StartFishing()
        {
            var shows = false;
            Try(Trips, () =>
            {
                LookForOthers();
                shows = tour != null && waters != null && tour(TripTitle, () =>
                {
                    var stops = new List<string[]>();
                    Try(Trips, () => stops = Trip.Stops(waters));
                    return stops;
                });
            });
            return shows;
        }

        // From one chore of a farm to the next, or the end of it. False when there is nothing to show it on.
        public static bool StartRound(string farm)
        {
            var shows = false;
            Try(Rounds, () =>
            {
                LookForOthers();
                shows = tour != null && tour(RoundOf + farm, () => Stops(farm));
            });
            return shows;
        }

        // Text, person, area, x and y, those around the player first.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<string[]> Stops(string farm)
        {
            if (parts.Off(Rounds)) return new List<string[]>();
            var here = ScenePortalManager.ActiveSceneName;
            var at = Player.Instance.transform.position;
            return jobs.Where(j => j.Farm.Name == farm && !Waits(j.Kind)).SelectMany(j => j.Places.Select(p => new { Job = j, Place = p }))
                .OrderBy(s => string.Equals(s.Place.Scene, here, StringComparison.OrdinalIgnoreCase) ? (s.Place.X - at.x) * (s.Place.X - at.x) + (s.Place.Y - at.y) * (s.Place.Y - at.y) / 2f : float.MaxValue).Take(MostStops)
                .Select(s => new[] { s.Job.ToDo, "", s.Place.Scene, s.Place.X.ToString(CultureInfo.InvariantCulture), s.Place.Y.ToString(CultureInfo.InvariantCulture) }).ToList();
        }

        // For Quest Overview: by crop, how many are in the ground and the days until the first is ripe.
        public static Dictionary<int, int[]> Growing() { return parts.Off(Rounds) ? new Dictionary<int, int[]>() : growing; }

        public static List<string> Leaving() { return parts.Off(Last) ? new List<string>() : new List<string>(leaving); }

        static List<string> Cut(List<string> lines, int most)
        {
            return lines.Count <= most ? lines : lines.Take(most - 1).Concat(new[] { "and " + (lines.Count - most + 1) + " more" }).ToList();
        }

        static void BeforeSleep() { asking = true; }
        static void AfterSleep() { asking = false; }

        // The question comes last, so its answers stay with it.
        static void BeforeDialogue(DialogueNode dialogue)
        {
            if (!asking) return;
            asking = false;
            // Too early in the day the game only says so.
            if (!bedtime.Value || dialogue.responses == null || dialogue.responses.Count == 0) return;
            Try(Bedtime, () =>
            {
                var lines = Missed();
                if (lines.Count > 0) dialogue.dialogueText.Insert(0, "Before you sleep:\n" + string.Join("\n", Cut(lines, MostBedtime).ToArray()));
            });
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<string> Missed()
        {
            LookForOthers();
            var lines = new List<string>();
            foreach (var quest in Player.Instance.QuestList.questLog.Values.Select(q => q.quest))
                if (quest.questAsset.daysToDo > 0 && quest.questAsset.daysToDo - (int)quest.GetProgress("Days") <= 0)
                    lines.Add("Last day for " + quest.questAsset.LocalizedQuestName);
            if (birthdays != null) lines.AddRange(birthdays().Select(n => n + "'s birthday, no gift yet"));
            var needed = regrets == null ? new List<string>() : regrets();
            if (needed.Count > 0) lines.Add("Still needed, but in the portal: " + string.Join(", ", Cut(needed, 3).ToArray()));
            if (!parts.Off(Rounds))
            {
                // What was done since the last count is off the list.
                var now = new List<Job>();
                foreach (var _ in Chores.Count(now, new Dictionary<int, int[]>(), fruit.Value)) { }
                foreach (var kind in new[] { Kind.Dry, Kind.Hungry })
                {
                    var some = now.Where(j => j.Kind == kind).ToList();
                    if (some.Count > 0) lines.Add(Job.Say(kind, some.Sum(j => j.Amount)) + ": " + string.Join(", ", some.Select(j => j.Farm.Name).ToArray()));
                }
            }
            return lines;
        }
    }
}
