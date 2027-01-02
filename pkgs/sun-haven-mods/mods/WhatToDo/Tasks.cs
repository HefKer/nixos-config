using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace WhatToDo
{
    // One thing the player could do now.
    class Task
    {
        // `Id` is the same for as long as it is the same thing to do.
        internal string Id, Section, Title, Detail = "";
        // What Quest Guide calls it, for a title that counts.
        string heading;
        internal string Heading { get { return heading ?? Title; } set { heading = value; } }
        internal int Item;
        // Where Quest Guide leads, or the quest it follows.
        internal string Npc, Scene, Quest;
        internal float X, Y;
        // What can be done from here at once.
        internal string Do;
        internal Action Act;
        // How it gets among the quests, null for what can't.
        internal Action Toggle;
        // Out of the way for good, null for what can't.
        internal Action Ignore;

        internal bool HasPlace { get { return Quest != null || Npc != null || !string.IsNullOrEmpty(Scene); } }
    }

    // What there is to do, gathered from the game and our other mods. A mod that isn't there leaves its lines out.
    static class Tasks
    {
        internal const string Now = "Today", HandIn = "Hand in", Eat = "Food for good", Hunt = "Bounties", New = "New quests", Farms = "Farms", Forage = "Foraging", Fish = "Fishing", Gifts = "Gifts", Repairs = "Repairs", Gear = "Better gear", Grow = "Farm upgrades", Rest = "Collections", Idle = "Idle stations", Money = "Money", Ignored = "Ignored quests";
        internal static readonly string[] Sections = { Now, HandIn, Eat, Hunt, New, Farms, Grow, Forage, Fish, Idle, Gifts, Repairs, Gear, Rest, Money };
        const string Own = "todo ", Ignore = "ignored ";
        const int MostNames = 3;

        static MethodInfo offered;
        static bool looked;
        static Func<List<string>> ready, upgrades, leaving, chosen;
        static Func<List<string[]>> jobs, today, broken, ideas, farmRounds;
        static Func<string, bool> startFarm;
        static Func<string[]> giftRound, forageRound, fishTrip;
        static Func<bool> startGifts, startForage, startFishing;
        static Func<List<string[]>> forageSorts;
        static Func<string, string, bool> startSort;
        static Func<Dictionary<int, int>> museum;
        static Func<int, int> spare;
        static Func<string, bool> staysOpen;
        static Action<string> handInNew;
        static Action<string> handIn, toggleRepair, drop, showRecipe;
        static Func<string[]> earnings;
        static Action<string, int> makeIdea;
        static Func<string[]> finished;
        static Func<string[]> freeBeds;
        static Action takeFinished, makeIdeas, plantFree;
        static Action<string, string, Dictionary<int, int>, string, string, float, float> trackRecipe;
        static Action<string, string, string, string, string, string, float, float, Dictionary<int, int>> put;

        internal static void Start()
        {
            offered = Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(NPCAI), "currentQuest"));
            looked = false;
            lastPlace = null;
        }

        static void LookForOthers()
        {
            if (looked) return;
            looked = true;
            ready = Others.Find<Func<List<string>>>("HandInAnywhere.Plugin", "Ready");
            handIn = Others.Find<Action<string>>("HandInAnywhere.Plugin", "HandInQuest");
            staysOpen = Others.Find<Func<string, bool>>("HandInAnywhere.Plugin", "StaysOpen");
            handInNew = Others.Find<Action<string>>("HandInAnywhere.Plugin", "Accepted");
            Hints.LookForOthers();
            jobs = Others.Find<Func<List<string[]>>>("FarmRounds.Plugin", "Jobs");
            leaving = Others.Find<Func<List<string>>>("FarmRounds.Plugin", "Leaving");
            today = Others.Find<Func<List<string[]>>>("GiftNotes.Plugin", "Today");
            upgrades = Others.Find<Func<List<string>>>("ChestTerminal.Plugin", "Upgrades");
            spare = Others.Find<Func<int, int>>("ChestTerminal.Plugin", "Spare");
            museum = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "MuseumWants");
            finished = Others.Find<Func<string[]>>("CraftingBook.Plugin", "Finished");
            takeFinished = Others.Find<Action>("CraftingBook.Plugin", "TakeFinished");
            showRecipe = Others.Find<Action<string>>("CraftingBook.Plugin", "ShowParts");
            farmRounds = Others.Find<Func<List<string[]>>>("FarmRounds.Plugin", "FarmsToDo");
            startFarm = Others.Find<Func<string, bool>>("FarmRounds.Plugin", "StartRound");
            freeBeds = Others.Find<Func<string[]>>("Replant.Plugin", "FreeBeds");
            plantFree = Others.Find<Action>("Replant.Plugin", "PlantFree");
            giftRound = Others.Find<Func<string[]>>("GiftNotes.Plugin", "GiftRound");
            startGifts = Others.Find<Func<bool>>("GiftNotes.Plugin", "StartRound");
            forageRound = Others.Find<Func<string[]>>("FarmRounds.Plugin", "ForageRound");
            forageSorts = Others.Find<Func<List<string[]>>>("FarmRounds.Plugin", "ForageSorts");
            startSort = Others.Find<Func<string, string, bool>>("FarmRounds.Plugin", "StartForageOf");
            startForage = Others.Find<Func<bool>>("FarmRounds.Plugin", "StartForage");
            fishTrip = Others.Find<Func<string[]>>("FarmRounds.Plugin", "FishTrip");
            startFishing = Others.Find<Func<bool>>("FarmRounds.Plugin", "StartFishing");
            ideas = Others.Find<Func<List<string[]>>>("CraftingBook.Plugin", "Ideas");
            makeIdea = Others.Find<Action<string, int>>("CraftingBook.Plugin", "MakeIdea");
            makeIdeas = Others.Find<Action>("CraftingBook.Plugin", "MakeIdeas");
            earnings = Others.Find<Func<string[]>>("ChestTerminal.Plugin", "Earnings");
            broken = Others.Find<Func<List<string[]>>>("TrackAnything.Plugin", "Broken");
            toggleRepair = Others.Find<Action<string>>("TrackAnything.Plugin", "ToggleRepair");
            trackRecipe = Others.Find<Action<string, string, Dictionary<int, int>, string, string, float, float>>("TrackAnything.Plugin", "Track");
            chosen = Others.Find<Func<List<string>>>("TrackAnything.Plugin", "Chosen");
            put = Others.Find<Action<string, string, string, string, string, string, float, float, Dictionary<int, int>>>("TrackAnything.Plugin", "Put");
            drop = Others.Find<Action<string>>("TrackAnything.Plugin", "Drop");
        }

        internal static HashSet<string> Chosen()
        {
            LookForOthers();
            return new HashSet<string>(chosen == null ? new List<string>() : chosen());
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Task> All()
        {
            LookForOthers();
            var all = new List<Task>();
            Urgent(all);
            Timed(all);
            Finished(all);
            Hunting(all);
            Boards(all);
            People(all);
            Farm(all);
            Growth.List(all);
            Foraging(all);
            Fishing(all);
            Stations(all);
            Giving(all);
            Broken(all);
            Better(all);
            Collecting(all);
            Earned(all);
            return all;
        }

        // Brings what is among the quests up to date, and takes off what is done.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Check()
        {
            var own = Chosen().Where(i => i.StartsWith(Own, StringComparison.Ordinal)).ToList();
            if (own.Count == 0 || drop == null || put == null) return;
            var all = All().Where(t => t.Id != null).GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var id in own)
            {
                Task task;
                if (all.TryGetValue(id, out task)) Put(task);
                else if (Known(id))
                {
                    drop(id);
                    Plugin.Say("Done, off your quests");
                }
            }
        }

        // Not when its mod hasn't counted yet.
        static bool Known(string id)
        {
            if (id.StartsWith(Own + "farm ", StringComparison.Ordinal)) return jobs == null || jobs() != null;
            return !id.StartsWith(Own + "museum", StringComparison.Ordinal) || museum == null || museum() != null;
        }

        static void Put(Task task) { put(task.Id, task.Title, task.Detail, task.Detail == "" ? task.Title : task.Detail, task.Npc, task.Scene, task.X, task.Y, new Dictionary<int, int>()); }

        // Something whose end this mod sees itself.
        internal static Task Mine(string id, string section, string title, string detail, int item = 0)
        {
            var task = new Task { Id = Own + id, Section = section, Title = title, Detail = detail, Item = item };
            if (put != null) task.Toggle = () =>
            {
                if (Chosen().Contains(task.Id)) drop(task.Id);
                else Put(task);
            };
            return task;
        }

        static CharacterData Save { get { return SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData; } }

        static void Urgent(List<Task> all)
        {
            // The game keeps some quests to itself, and so does this page.
            foreach (var quest in Player.Instance.QuestList.questLog.Values.Select(q => q.quest).Where(q => !q.questAsset.hidden))
                if (quest.questAsset.daysToDo > 0 && quest.questAsset.daysToDo - (int)quest.GetProgress("Days") <= 0)
                    all.Add(new Task { Section = Now, Title = quest.questAsset.LocalizedQuestName, Detail = "Last day for this quest!" + Left(quest) + Thank(quest.questAsset, " Then see "), Quest = quest.name, Item = Asks(quest.questAsset) });
            if (Save.Mail.Count > 0) all.Add(Mine("mail", Now, "Read your mail", Save.Mail.Count + (Save.Mail.Count == 1 ? " letter waits" : " letters wait") + " in the mailbox on your farm."));
            // Empty until the game has set its skills up.
            var skills = Skills.skillPointsUsed.Keys.Where(Skills.AvailableSkillPoint).Select(s => s.ToString()).ToArray();
            if (skills.Length > 0) all.Add(new Task { Section = Now, Title = "Spend your skill points", Detail = "You have some left in " + string.Join(", ", skills) + ". Spend them in the skills tab." });
        }

        // What is there only on some days. Each from when the player has been there once.
        const string Arena = "Arena", Boss = "MineBoss", Well = "WishingWell", Been = "been ";
        static readonly string[] places = { Arena, Boss, Well };
        static string lastPlace;

        internal static void Visit(string scene)
        {
            if (scene == lastPlace) return;
            lastPlace = scene;
            var place = places.FirstOrDefault(p => p.Equals(scene, StringComparison.OrdinalIgnoreCase));
            if (place != null) Plugin.Note(Been + place, true);
        }

        static void Timed(List<Task> all)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            Festivals.List(all);
            // Tuesdays and Saturdays, as its sign says.
            if ((DayCycle.Weekday == 2 || DayCycle.Weekday == 6) && !save.GetProgressBoolWorld("CompleteArenaBoss") && (Plugin.Notes.Contains(Been + Arena) || save.GetProgressBoolCharacter("QuarryCutscene1")))
                all.Add(At(Mine("arena", Now, "Fight in the arena", "Open today, on Tuesdays and Saturdays only."), Arena, 149.42f, 252.38f));
            foreach (var boss in new[] { "Weedil", "Krusty", "Herman" })
                // The morning's scene has told the player.
                if (save.GetProgressBoolCharacter(boss + "MorningCutscene") && save.GetProgressBoolWorld(boss + "CanSpawn") && !save.GetProgressBoolWorld(boss + "Defeated"))
                    all.Add(Mine("boss " + boss, Now, "Defeat " + boss, "Here for a few days only."));
            if (Plugin.Notes.Contains(Been + Boss) && save.GetProgressBoolWorld("DizzyCanSpawn") && !save.GetProgressBoolWorld("DizzyDefeated"))
                all.Add(At(Mine("dizzy", Now, "Defeat Dizzy in the mine", "Comes back once a week."), Boss, 153.5f, 30f));
            if (Plugin.Notes.Contains(Been + Well) && !save.GetProgressBoolCharacter("UsedWishingwell"))
                all.Add(At(Mine("well", Now, "Make a wish at the wishing well", "Once a week, and worth 5 more mana for good."), Well, 54.25f, 64.49f));
        }

        internal static Task At(Task task, string scene, float x, float y)
        {
            task.Scene = scene;
            task.X = x;
            task.Y = y;
            return task;
        }

        static int Asks(QuestAsset quest) { return quest.itemRequirements.SelectMany(r => r.items2).Select(i => i.id).FirstOrDefault(); }

        static void Finished(List<Task> all)
        {
            var here = ready == null || handIn == null ? new List<string>() : ready();
            foreach (var bundle in Player.Instance.QuestList.questLog.Values)
            {
                var name = bundle.quest.name;
                var far = here.Contains(name);
                if (bundle.quest.questAsset.hidden) continue;
                // Our own have nobody to thank for them.
                if (!far && !bundle.complete || name.StartsWith("TrackAnything ", StringComparison.Ordinal)) continue;
                var task = new Task { Section = HandIn, Title = bundle.quest.questAsset.LocalizedQuestName, Detail = far ? "All done. Hand it in from here and take the reward." : "All done. " + Thank(bundle.quest.questAsset, "Talk to ", "Guide me shows where it ends."), Quest = name, Item = Asks(bundle.quest.questAsset) };
                if (far)
                {
                    task.Do = "Hand in";
                    task.Act = () =>
                    {
                        // The reward window needs the screen.
                        if (staysOpen == null || !staysOpen(name)) Page.Close();
                        handIn(name);
                    };
                }
                all.Add(task);
            }
        }

        static void Boards(List<Task> all)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            if (!SingletonBehaviour<BulletinBoardManager>.Instance) return;
            foreach (BulletinBoardType board in Enum.GetValues(typeof(BulletinBoardType)))
            {
                // The first two in town belong to a scene there.
                if (!Plugin.Notes.Contains(board.ToString()) || !save.GetProgressBoolCharacter("OpenedBulletinBoard")) continue;
                var barracks = board == BulletinBoardType.Barracks;
                for (var i = 0; i < (barracks ? 1 : 2); i++)
                {
                    var accepted = "Accepted" + board + "Task" + i;
                    // Asked for a task it doesn't have, the game would draw new ones.
                    if (save.GetProgressBoolCharacter(accepted) || string.IsNullOrEmpty(save.GetProgressStringCharacter(barracks ? "barrackstask" : board + "Task" + i))) continue;
                    var quest = barracks ? SingletonBehaviour<BulletinBoardManager>.Instance.GetBarracksTask() : SingletonBehaviour<BulletinBoardManager>.Instance.GetTask(i, board);
                    if (!quest || Player.Instance.QuestList.HasQuest(quest.name)) continue;
                    var wants = Names(quest.itemRequirements.SelectMany(r => r.items2).Select(n => n.amount + " " + ItemName(n.id) + " (you have " + Owned(n.id) + ")"));
                    Offer(all, quest.name, new Task
                    {
                        Section = New, Title = quest.LocalizedQuestName, Item = Asks(quest), Do = "Accept",
                        Detail = (wants == "" ? "From a notice board." : "Bring " + wants) + (quest.daysToDo > 0 ? (wants == "" ? " Do it" : "") + " within " + quest.daysToDo + (quest.daysToDo == 1 ? " day" : " days") : "") + (wants == "" && quest.daysToDo <= 0 ? "" : ".") + Hints.For(quest),
                        Act = () => Accept(quest, accepted),
                    });
                }
            }
        }

        // A quest the player may not want: it moves to the list's end, and from there back.
        static void Offer(List<Task> all, string quest, Task task)
        {
            var note = Ignore + quest;
            if (Plugin.Notes.Contains(note))
                task = new Task { Section = Ignored, Title = task.Title, Detail = task.Detail, Item = task.Item, Do = "Restore", Act = () => Plugin.Note(note, false) };
            else task.Ignore = () =>
            {
                if (task.Id != null && Chosen().Contains(task.Id)) drop(task.Id);
                Plugin.Note(note, true);
            };
            all.Add(task);
        }

        // What the board's own button does.
        static void Accept(QuestAsset quest, string accepted)
        {
            if (Player.Instance.QuestList.HasQuest(quest.name) || SingletonBehaviour<GameSave>.Instance.GetProgressBoolCharacter(accepted)) return;
            Player.Instance.QuestList.StartQuest(quest);
            SingletonBehaviour<GameSave>.Instance.SetProgressBoolCharacter(accepted, true);
            foreach (var board in UnityEngine.Object.FindObjectsOfType<BulletinBoard>()) board.Initialize();
            if (handInNew != null) handInNew(quest.name);
        }

        static void People(List<Task> all)
        {
            foreach (var met in Save.Relationships.Keys.ToList())
            {
                var npc = SingletonBehaviour<NPCManager>.Instance.GetRealNPC(met);
                var quest = npc ? (string)offered.Invoke(npc, null) : null;
                if (string.IsNullOrEmpty(quest) || Player.Instance.QuestList.HasQuest(quest)) continue;
                var task = Mine("talk " + met, New, "Talk to " + npc.LocalizedActualNPCName, "Has a new quest for you. You get it by talking to them.");
                task.Npc = met;
                Offer(all, quest, task);
            }
        }

        // By Farm Rounds' kinds of work: what to do, and why.
        static readonly Dictionary<string, string[]> Work = new Dictionary<string, string[]>
        {
            { "Ripe", new[] { "Harvest #", "Fully grown and ready to pick." } },
            { "Dry", new[] { "Water #", "Not watered yet today." } },
            { "Fruit", new[] { "Pick #", "The fruit is ripe." } },
            { "Machine", new[] { "Empty #", "What they made is ready to take." } },
            { "Craft", new[] { "Collect from #", "Open lists what is done and takes it from here." } },
            { "Hungry", new[] { "Feed #", "Not fed yet today." } },
            { "Unpetted", new[] { "Pet #", "Not petted yet today." } },
            { "Tree", new[] { "Chop #", "Fully grown." } },
        };

        // Led from one place to the next.
        static Task Round(string section, string title, string detail, bool on, Func<bool> start)
        {
            return new Task
            {
                Section = section, Title = title, Detail = detail, Do = on ? "Stop" : "Start",
                Act = () =>
                {
                    if (!start()) Plugin.Say("Track a quest first, so the guide has a place on the screen");
                    else if (!on) Page.Close();
                },
            };
        }

        // Quests that ask for so many of a monster, counted as the game does.
        static void Hunting(List<Task> all)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            foreach (var quest in Player.Instance.QuestList.questLog.Values.Select(q => q.quest).Where(q => !q.questAsset.hidden))
            {
                var left = quest.questAsset.killRequirements.Select(k => new { Of = k, More = k.killAmount - (int)(save.GetProgressFloatCharacter(k.enemy + "killed") - quest.GetProgress(k.enemy)) }).Where(k => k.More > 0).ToList();
                if (left.Count == 0) continue;
                var days = quest.questAsset.daysToDo - (int)quest.GetProgress("Days");
                // Its last day has it among today's.
                if (quest.questAsset.daysToDo > 0 && days <= 0) continue;
                all.Add(new Task
                {
                    Section = Hunt, Title = quest.questAsset.LocalizedQuestName, Quest = quest.name,
                    Detail = "Defeat " + Names(left.Select(k => k.More + " more " + LocalizeText.TranslateText(k.Of.keyEnemy, k.Of.enemy))) + (quest.questAsset.daysToDo > 0 ? days == 1 ? ", by tomorrow." : ", within " + days + " days." : "."),
                });
            }
        }

        static void Farm(List<Task> all)
        {
            foreach (var farm in (farmRounds == null || startFarm == null ? null : farmRounds()) ?? new List<string[]>())
            {
                var name = farm[0];
                all.Add(Round(Farms, "Do all of " + name, "Leads you from one to the next, nearest first: " + farm[1] + ".", farm[2] != "", () => startFarm(name)));
            }
            var free = freeBeds == null || plantFree == null ? null : freeBeds();
            if (free != null)
                all.Add(new Task { Section = Farms, Title = "Plant " + Count(Number(free[0]), "free bed") + " here", Detail = free[1] + ". " + (free[2] == "" ? "You have the seeds" : "Buys seeds for " + free[2]) + ". Till more ground for more.", Item = Number(free[3]), Do = "Plant", Act = plantFree });
            // Crafting Book takes it from here, which beats being led there.
            var takes = finished != null && takeFinished != null;
            var done = takes ? finished() : null;
            if (done != null)
                all.Add(new Task { Section = Farms, Title = "Collect from " + done[0] + " finished station" + (done[0] == "1" ? "" : "s"), Detail = (done[1] == "" ? "" : done[1] + ". ") + "All of it into your bag, from here.", Item = Number(done[2]), Do = "Collect", Act = takeFinished });
            foreach (var job in (jobs == null ? null : jobs()) ?? new List<string[]>())
            {
                if (takes && job[7] == "Craft") continue;
                var task = Mine("farm " + job[0], Farms, Work[job[7]][0].Replace("#", job[1].Replace(" to pet", "")), "On your " + job[2] + " farm. " + Work[job[7]][1], Number(job[6]));
                task.Heading = job[0];
                task.Scene = job[3];
                task.X = Coordinate(job[4]);
                task.Y = Coordinate(job[5]);
                all.Add(task);
            }
        }

        static void Foraging(List<Task> all)
        {
            var round = forageRound == null || startForage == null ? null : forageRound();
            if (round != null) all.Add(Round(Forage, "Forage " + round[0] + (round[0] == "1" ? " thing" : " things"), "Leads you from one to the next, nearest first: " + round[1] + ".", round[2] != "", startForage));
            foreach (var sort in forageSorts == null || startSort == null ? new List<string[]>() : forageSorts())
            {
                string key = sort[0], name = sort[1];
                var many = Number(sort[2]);
                var item = Number(sort[5]);
                var title = sort[3] == "chop" ? "Chop " + Count(many, "tree") + " for " + name : sort[3] == "open" ? "Open " + Count(many, "chest") : (sort[3] == "shake" ? "Shake " : "Pick up ") + many + " " + name;
                var one = Round(Forage, title, "Only these, " + sort[4] + ", nearest first." + (sort[3] == "chop" || sort[3] == "pick" ? " You have " + Owned(item) + "." : ""), sort[6] != "", () => startSort(key, name));
                one.Item = item;
                all.Add(one);
            }
        }

        static void Fishing(List<Task> all)
        {
            var trip = fishTrip == null || startFishing == null ? null : fishTrip();
            if (trip != null) all.Add(Round(Fish, "Fishing trip, " + trip[0] + (trip[0] == "1" ? " kind" : " kinds") + " you need", "Leads you to the water with the most of them, then the next. Bring a rod: " + trip[1] + ".", trip[2] != "", startFishing));
        }

        // Everything the stations could be making at once, null without the mod that does it.
        internal static Action MakeAll { get { return makeIdeas; } }

        static void Stations(List<Task> all)
        {
            foreach (var idea in ideas == null || makeIdea == null ? new List<string[]>() : ideas())
            {
                var recipe = idea[0];
                var times = Number(idea[3]);
                var item = Number(idea[1]);
                all.Add(new Task { Section = Idle, Title = "Make " + Number(idea[2]).ToString("N0", CultureInfo.InvariantCulture) + " " + ItemName(item), Detail = idea[4], Item = item, Do = "Make", Act = () => makeIdea(recipe, times) });
            }
        }

        // Nothing to do about it, only to know.
        static void Earned(List<Task> all)
        {
            var report = earnings == null ? null : earnings();
            if (report != null) all.Add(new Task { Section = Money, Title = report[0], Detail = report[1] });
        }

        static void Giving(List<Task> all)
        {
            var round = giftRound == null || startGifts == null ? null : giftRound();
            if (round != null && Number(round[0]) > 1)
                all.Add(Round(Gifts, "Gift round, " + round[0] + " people", "Leads you past everyone without a gift today, nearest first. You have something they like for " + round[1] + ".", round[2] != "", startGifts));
            // Birthdays come once a year.
            foreach (var one in today == null ? new List<string[]>() : today().OrderBy(t => t[3] == "" ? 1 : 0).ToList())
            {
                var item = Number(one[2]);
                var detail = item > 0 ? "They like it, you have " + Owned(item) + ", and today's gift is still open." : "You own nothing they are known to like yet. Any gift counts.";
                var task = Mine("gift " + one[0], one[3] == "" ? Gifts : Now, (one[3] == "" ? "Give " + one[1] : one[1] + "'s birthday:") + " " + (item > 0 ? "your " + ItemName(item) : "a gift"), detail, item);
                task.Heading = "A gift for " + one[1];
                task.Npc = one[0];
                all.Add(task);
            }
        }

        // What is all there first.
        static void Broken(List<Task> all)
        {
            var some = new List<KeyValuePair<int, Task>>();
            foreach (var one in broken == null || toggleRepair == null ? new List<string[]>() : broken())
            {
                var id = one[0];
                var needs = one[6].Split(',').Select(n => n.Split(':')).Where(n => n.Length == 2).ToDictionary(n => Number(n[0]), n => Number(n[1]));
                var lacking = Lacking(needs);
                some.Add(new KeyValuePair<int, Task>(lacking.Count, new Task
                {
                    Id = id, Section = Repairs, Title = one[1], Detail = (Where(one[2]) + State(lacking)).Trim(), Item = needs.Keys.FirstOrDefault(n => n < 60000),
                    Scene = one[3], X = Coordinate(one[4]), Y = Coordinate(one[5]), Toggle = () => toggleRepair(id),
                }));
            }
            all.AddRange(some.OrderBy(s => s.Key).Select(s => s.Value));
        }

        static void Better(List<Task> all)
        {
            var some = (upgrades == null ? new List<string>() : upgrades()).Select(name => Recipes.All.Find(c => c.Name == name)).Where(c => c != null).Select(c => Crafting(Gear, c, 1, "Better than what you have")).ToList();
            all.AddRange(Keys().Concat(some.OrderBy(s => s.Key)).Select(s => s.Value));
        }

        // What a station is about to make by itself is among the idle stations' work.
        static List<Craft> Possible()
        {
            var placed = Shared.Farm.Placed();
            var offered = new HashSet<int>((ideas == null || makeIdea == null ? new List<string[]>() : ideas()).Select(i => Number(i[1])));
            return Recipes.All.Where(c => !c.Drains && c.Amount > 0 && c.Needs.Count > 0 && !offered.Contains(c.Output) && c.Stations.Any(placed.Contains) && c.Unlocked).GroupBy(c => c.Output).Select(g => g.First()).ToList();
        }

        // A few of each to have at hand, as the Chest Terminal has it.
        static IEnumerable<KeyValuePair<int, Task>> Keys()
        {
            const int few = 3;
            foreach (var craft in Possible().Where(c => Gates.Floors(c.Output) != null).OrderBy(c => c.Output))
            {
                int have = Owned(craft.Output), want = Math.Min(few, Gates.Wanted(craft.Output));
                if (want > have) yield return Crafting(Gear, craft, want - have, Gates.Why(craft.Output, have));
            }
        }

        // For the museum, what lacks one kind of thing at most.
        static IEnumerable<Task> Shown(Dictionary<int, int> wants)
        {
            return Possible().Where(c => wants.ContainsKey(c.Output) && wants[c.Output] > Owned(c.Output))
                .Select(c => Crafting(Rest, c, (wants[c.Output] - Owned(c.Output) + c.Amount - 1) / c.Amount, "The museum still asks for it")).Where(c => c.Key <= 1).OrderBy(c => c.Key).Select(c => c.Value);
        }

        // By how many kinds of thing it lacks.
        internal static KeyValuePair<int, Task> Crafting(string section, Craft craft, int times, string why)
        {
            var needs = craft.Needs.GroupBy(n => n.Key).ToDictionary(g => g.Key, g => g.Sum(craft.Takes) * times);
            var lacking = Lacking(needs);
            var item = ItemName(craft.Output);
            var task = new Task { Id = "recipe " + craft.Name, Section = section, Title = "Craft " + (times * craft.Amount > 1 ? times * craft.Amount + " " : "") + item, Detail = why + ". Made at: " + Recipes.Stations[craft.Stations[0]] + ". " + State(lacking), Item = craft.Output };
            if (trackRecipe != null) task.Toggle = () => trackRecipe(craft.Name, item, needs, Recipes.Stations[craft.Stations[0]], "", 0f, 0f);
            if (showRecipe != null)
            {
                task.Do = "Craft";
                task.Act = () => showRecipe(craft.Name);
            }
            return new KeyValuePair<int, Task>(lacking.Count, task);
        }

        static void Collecting(List<Task> all)
        {
            var wants = (museum == null ? null : museum()) ?? new Dictionary<int, int>();
            var give = wants.Where(w => w.Value > 0 && Owned(w.Key) > 0).Select(w => w.Key).ToList();
            if (give.Count > 0) all.Add(Mine("museum", Rest, "Give " + Count(give.Count, "item") + " to the museum", "It still wants your " + Names(give.Select(ItemName)) + ".", give[0]));
            all.AddRange(Shown(wants));
            var eat = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.Keys.Where(i => Recipes.Uneaten(i) && Owned(i) > 0).ToList();
            if (eat.Count > 0) all.Add(Mine("eat", Eat, "Eat " + Count(eat.Count, "new dish", "new dishes"), "The first bite of each makes you stronger for good: " + Names(eat.Select(ItemName)) + ".", eat[0]));
            var more = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.Keys.Where(i => !Recipes.Uneaten(i) && Recipes.Bites(i) > 0 && Owned(i) > 0).OrderByDescending(Recipes.Bites).ToList();
            if (more.Count > 0) all.Add(Mine("eat more", Eat, "Eat more of " + Count(more.Count, "dish", "dishes"), "Up to " + Recipes.Worthwhile + " of each make you stronger for good: " + Names(more.Select(i => Math.Min(Recipes.Bites(i), Owned(i)) + " " + ItemName(i))) + ".", more[0]));
            Skilled(all, "Exploration6c", GameSave.Exploration, 40, "fruit", "fruit", "0.25", i => i.isFruit);
            Skilled(all, "Farming3b", GameSave.Farming, 20, "meal", "meals", "0.5", i => i.isMeal);
            foreach (var line in leaving == null ? new List<string>() : leaving()) all.Add(Mine("season " + line, Rest, line, "Still needed, and gone when this season ends."));
        }

        // Two skills make any fruit or meal raise mana for good, so many times a point. Only what the Chest Terminal counts as over, cheapest first.
        static void Skilled(List<Task> all, string node, Profession skills, int each, string one, string many, string mana, Func<ItemSellInfo, bool> counts)
        {
            if (spare == null || !skills.GetNode(node)) return;
            var left = each * skills.GetNodeAmount(node) - SingletonBehaviour<GameSave>.Instance.GetProgressIntCharacter(node);
            if (left <= 0) return;
            var food = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.Where(i => i.Value.itemType == ItemType.Food && counts(i.Value) && Owned(i.Key) > 0 && spare(i.Key) > 0).OrderBy(i => i.Value.sellPrice).Select(i => i.Key).ToList();
            if (food.Count == 0) return;
            all.Add(Mine("eat " + node, Eat, "Eat " + Count(Math.Min(left, food.Sum(spare)), one, many), "Any " + one + " adds " + mana + " mana for good, " + left + " more times. To spare: " + Names(food.Select(ItemName)) + ".", food[0]));
        }

        static string Count(int amount, string one, string many = null) { return amount + " " + (amount == 1 ? one : many ?? one + "s"); }

        internal static string State(List<string> lacking) { return lacking.Count == 0 ? "You have everything for it." : "Still needs " + Names(lacking) + "."; }

        // Track Anything's "Repair it, Sun Haven North".
        static string Where(string finish)
        {
            var at = finish.IndexOf(", ", StringComparison.Ordinal);
            return at < 0 ? "" : "In " + finish.Substring(at + 2) + ". ";
        }

        static string Left(Quest quest)
        {
            var needs = quest.questAsset.itemRequirements.SelectMany(r => r.items2).GroupBy(i => i.id).ToDictionary(g => g.Key, g => g.Sum(i => i.amount));
            return needs.Count == 0 ? "" : " " + State(Lacking(needs));
        }

        // Whom a quest ends with, if anyone.
        static string Thank(QuestAsset quest, string before, string nobody = "")
        {
            var npc = string.IsNullOrEmpty(quest.npcToTurnInTo) ? null : SingletonBehaviour<NPCManager>.Instance.GetRealNPC(quest.npcToTurnInTo);
            return npc ? before + npc.LocalizedActualNPCName + "." : nobody;
        }

        internal static List<string> Lacking(Dictionary<int, int> needs)
        {
            return needs.Where(n => Owned(n.Key) < n.Value).Select(n => (n.Value - Owned(n.Key)).ToString("N0", CultureInfo.InvariantCulture) + " " + ItemName(n.Key)).ToList();
        }

        internal static int Owned(int id)
        {
            return id == 60000 ? GameSave.Coins : id == 60001 ? GameSave.Orbs : id == 60002 ? GameSave.Tickets : Player.Instance.Inventory.GetAmount(id) + Stock.InChests(id).Sum(c => c.Value);
        }

        internal static string ItemName(int id)
        {
            ItemSellInfo item;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item) ? LocalizeText.TranslateText(item.keyName, item.name) : id == 60000 ? "gold" : id == 60001 ? "orbs" : id == 60002 ? "tickets" : "something";
        }

        static string Names(IEnumerable<string> names)
        {
            var all = names.ToList();
            return string.Join(", ", all.Take(MostNames).ToArray()) + (all.Count > MostNames ? " and " + (all.Count - MostNames) + " more" : "");
        }

        static int Number(string text) { return int.Parse(text, CultureInfo.InvariantCulture); }
        static float Coordinate(string text) { return float.Parse(text, CultureInfo.InvariantCulture); }
    }
}
