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
        internal int Item;
        // Where Quest Guide leads, or the quest it follows.
        internal string Npc, Scene, Quest;
        internal float X, Y;
        // What can be done from here at once.
        internal string Do;
        internal Action Act;
        // How it gets among the quests, null for what can't.
        internal Action Toggle;

        internal bool HasPlace { get { return Quest != null || Npc != null || !string.IsNullOrEmpty(Scene); } }
    }

    // What there is to do, gathered from the game and our other mods. A mod that isn't there leaves its lines out.
    static class Tasks
    {
        internal const string Now = "Today", HandIn = "Hand in", New = "New quests", Farms = "Farms", Gifts = "Gifts", Repairs = "Repairs", Gear = "Better gear", Rest = "Collections";
        internal static readonly string[] Sections = { Now, HandIn, New, Farms, Gifts, Repairs, Gear, Rest };
        const string Own = "todo ", FinishedStations = "finished stations";
        const int MostNames = 3;

        static MethodInfo offered;
        static bool looked;
        static Func<List<string>> ready, upgrades, leaving, chosen;
        static Func<List<string[]>> jobs, today, broken;
        static Func<Dictionary<int, int>> museum;
        static Action<string> handIn, toggleRepair, drop, showRecipe;
        static Action showWorks;
        static Action<string, string, Dictionary<int, int>, string, string, float, float> trackRecipe;
        static Action<string, string, string, string, string, string, float, float, Dictionary<int, int>> put;

        internal static void Start()
        {
            offered = Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(NPCAI), "currentQuest"));
            looked = false;
        }

        static void LookForOthers()
        {
            if (looked) return;
            looked = true;
            ready = Others.Find<Func<List<string>>>("HandInAnywhere.Plugin", "Ready");
            handIn = Others.Find<Action<string>>("HandInAnywhere.Plugin", "HandInQuest");
            jobs = Others.Find<Func<List<string[]>>>("FarmRounds.Plugin", "Jobs");
            leaving = Others.Find<Func<List<string>>>("FarmRounds.Plugin", "Leaving");
            today = Others.Find<Func<List<string[]>>>("GiftNotes.Plugin", "Today");
            upgrades = Others.Find<Func<List<string>>>("ChestTerminal.Plugin", "Upgrades");
            museum = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "MuseumWants");
            showWorks = Others.Find<Action>("CraftingBook.Plugin", "ShowWorks");
            showRecipe = Others.Find<Action<string>>("CraftingBook.Plugin", "ShowRecipe");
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
            Finished(all);
            Boards(all);
            People(all);
            Farm(all);
            Giving(all);
            Broken(all);
            Better(all);
            Collecting(all);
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
        static Task Mine(string id, string section, string title, string detail, int item = 0)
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
                    all.Add(new Task { Section = Now, Title = quest.questAsset.LocalizedQuestName, Detail = "Last day for this quest", Quest = quest.name, Item = Asks(quest.questAsset) });
            if (Save.Mail.Count > 0) all.Add(Mine("mail", Now, "Read your mail", Save.Mail.Count + (Save.Mail.Count == 1 ? " letter" : " letters") + " in the mailbox"));
            // Empty until the game has set its skills up.
            var skills = Skills.skillPointsUsed.Keys.Where(Skills.AvailableSkillPoint).Select(s => s.ToString()).ToArray();
            if (skills.Length > 0) all.Add(new Task { Section = Now, Title = "Spend your skill points", Detail = string.Join(", ", skills) });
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
                var task = new Task { Section = HandIn, Title = bundle.quest.questAsset.LocalizedQuestName, Detail = far ? "Ready, take the reward" : "Ready, ends in person", Quest = name, Item = Asks(bundle.quest.questAsset) };
                if (far)
                {
                    task.Do = "Hand in";
                    task.Act = () =>
                    {
                        // The reward window needs the screen.
                        Page.Close();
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
                // The barracks keep theirs elsewhere. The first two in town belong to a scene there.
                if (board == BulletinBoardType.Barracks || !Plugin.Boards.Contains(board.ToString()) || !save.GetProgressBoolCharacter("OpenedBulletinBoard")) continue;
                for (var i = 0; i < 2; i++)
                {
                    var accepted = "Accepted" + board + "Task" + i;
                    // Asked for a task it doesn't have, the game would draw new ones.
                    if (save.GetProgressBoolCharacter(accepted) || string.IsNullOrEmpty(save.GetProgressStringCharacter(board + "Task" + i))) continue;
                    var quest = SingletonBehaviour<BulletinBoardManager>.Instance.GetTask(i, board);
                    if (!quest || Player.Instance.QuestList.HasQuest(quest.name)) continue;
                    var wants = Names(quest.itemRequirements.SelectMany(r => r.items2).Select(n => n.amount + " " + ItemName(n.id)));
                    all.Add(new Task
                    {
                        Section = New, Title = quest.LocalizedQuestName, Item = Asks(quest), Do = "Accept",
                        Detail = "Board" + (wants == "" ? "" : ", wants " + wants) + (quest.daysToDo > 0 ? ", " + quest.daysToDo + " days" : ""),
                        Act = () => Accept(quest, accepted),
                    });
                }
            }
        }

        // What the board's own button does.
        static void Accept(QuestAsset quest, string accepted)
        {
            if (Player.Instance.QuestList.HasQuest(quest.name) || SingletonBehaviour<GameSave>.Instance.GetProgressBoolCharacter(accepted)) return;
            Player.Instance.QuestList.StartQuest(quest);
            SingletonBehaviour<GameSave>.Instance.SetProgressBoolCharacter(accepted, true);
            foreach (var board in UnityEngine.Object.FindObjectsOfType<BulletinBoard>()) board.Initialize();
        }

        static void People(List<Task> all)
        {
            foreach (var met in Save.Relationships.Keys.ToList())
            {
                var npc = SingletonBehaviour<NPCManager>.Instance.GetRealNPC(met);
                var quest = npc ? (string)offered.Invoke(npc, null) : null;
                if (string.IsNullOrEmpty(quest) || Player.Instance.QuestList.HasQuest(quest)) continue;
                var task = Mine("talk " + met, New, "Talk to " + npc.LocalizedActualNPCName, "Has a quest for you");
                task.Npc = met;
                all.Add(task);
            }
        }

        static void Farm(List<Task> all)
        {
            foreach (var job in (jobs == null ? null : jobs()) ?? new List<string[]>())
            {
                var task = Mine("farm " + job[0], Farms, job[0], job[1], Number(job[6]));
                task.Scene = job[3];
                task.X = Coordinate(job[4]);
                task.Y = Coordinate(job[5]);
                if (showWorks != null && job[0].EndsWith(FinishedStations, StringComparison.Ordinal))
                {
                    task.Do = "Open";
                    task.Act = showWorks;
                }
                all.Add(task);
            }
        }

        static void Giving(List<Task> all)
        {
            // Birthdays come once a year.
            foreach (var one in today == null ? new List<string[]>() : today().OrderBy(t => t[3] == "" ? 1 : 0).ToList())
            {
                var item = Number(one[2]);
                var detail = (one[3] == "" ? "" : "Birthday today! ") + (item > 0 ? "They like your " + ItemName(item) : "Nothing of yours they are known to like");
                var task = Mine("gift " + one[0], one[3] == "" ? Gifts : Now, "A gift for " + one[1], detail, item);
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
                    Id = id, Section = Repairs, Title = one[1], Detail = lacking.Count == 0 ? "You have all it takes" : "Lacks " + Names(lacking), Item = needs.Keys.FirstOrDefault(n => n < 60000),
                    Scene = one[3], X = Coordinate(one[4]), Y = Coordinate(one[5]), Toggle = () => toggleRepair(id),
                }));
            }
            all.AddRange(some.OrderBy(s => s.Key).Select(s => s.Value));
        }

        static void Better(List<Task> all)
        {
            var some = new List<KeyValuePair<int, Task>>();
            foreach (var name in upgrades == null ? new List<string>() : upgrades())
            {
                var craft = Recipes.All.Find(c => c.Name == name);
                if (craft == null) continue;
                var needs = craft.Needs.GroupBy(n => n.Key).ToDictionary(g => g.Key, g => g.Sum(craft.Takes));
                var lacking = Lacking(needs);
                var item = ItemName(craft.Output);
                var task = new Task { Id = "recipe " + name, Section = Gear, Title = "Craft " + item, Detail = lacking.Count == 0 ? "You have all it takes" : "Lacks " + Names(lacking), Item = craft.Output };
                if (trackRecipe != null) task.Toggle = () => trackRecipe(name, item, needs, Recipes.Stations[craft.Stations[0]], "", 0f, 0f);
                if (showRecipe != null)
                {
                    task.Do = "Craft";
                    task.Act = () => showRecipe(item);
                }
                some.Add(new KeyValuePair<int, Task>(lacking.Count, task));
            }
            all.AddRange(some.OrderBy(s => s.Key).Select(s => s.Value));
        }

        static void Collecting(List<Task> all)
        {
            var wants = (museum == null ? null : museum()) ?? new Dictionary<int, int>();
            var give = wants.Where(w => w.Value > 0 && Owned(w.Key) > 0).Select(w => w.Key).ToList();
            if (give.Count > 0) all.Add(Mine("museum", Rest, "Give to the museum", "You have " + Names(give.Select(ItemName)), give[0]));
            var eat = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.Keys.Where(i => Recipes.Uneaten(i) && Owned(i) > 0).ToList();
            if (eat.Count > 0) all.Add(Mine("eat", Rest, "Eat something new", "First bite of " + Names(eat.Select(ItemName)), eat[0]));
            foreach (var line in leaving == null ? new List<string>() : leaving()) all.Add(Mine("season " + line, Rest, line, "Gone when this season ends"));
        }

        static List<string> Lacking(Dictionary<int, int> needs)
        {
            return needs.Where(n => Owned(n.Key) < n.Value).Select(n => (n.Value - Owned(n.Key)).ToString("N0", CultureInfo.InvariantCulture) + " " + ItemName(n.Key)).ToList();
        }

        static int Owned(int id)
        {
            return id == 60000 ? GameSave.Coins : id == 60001 ? GameSave.Orbs : id == 60002 ? GameSave.Tickets : Player.Instance.Inventory.GetAmount(id) + Stock.InChests(id).Sum(c => c.Value);
        }

        static string ItemName(int id)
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
