using System.Collections.Generic;
using System.Linq;
using Wish;
using static Testing;

namespace ItemMarks
{
    static class Plugin
    {
        internal static Dictionary<int, int> lacks = new Dictionary<int, int>();
        internal static bool breaks;
        public static Dictionary<int, int> Missing()
        {
            if (breaks) throw new System.InvalidOperationException("changed");
            return lacks;
        }
    }
}

static class Test
{
    const int Coins = 60000, Combat = 60003, Farming = 60004, Mana = 60007, Health = 60009, Cookies = 3031, Fabric = 2006, Hat = 8000, Token = 18013;
    static RewardPicker.Plugin plugin;
    static Quest quest;

    static void World(string settings = "")
    {
        plugin = Launch<RewardPicker.Plugin>(RewardPicker.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        Prefabs.Instance = new Prefabs();
        AudioManager.Instance = new AudioManager();
        QuestRewards.Instance = new QuestRewards();
        SceneSettingsManager.Instance = new SceneSettingsManager();
        GameSave.Instance = new GameSave { CurrentWorld = new WorldData(), CurrentSave = new GameSaveData() };
        // Eaten before.
        GameSave.Instance.CurrentSave.characterData.FoodStats[Cookies] = 1;
        var levels = GameSave.Instance.CurrentSave.characterData.Professions;
        levels[ProfessionType.Combat] = new Profession { level = 9 };
        levels[ProfessionType.Farming] = new Profession { level = 20 };
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        foreach (var item in new Dictionary<int, string> { { Coins, "Coins" }, { Combat, "Combat EXP" }, { Farming, "Farming EXP" }, { Mana, "Bonus Mana" }, { Cookies, "Cookies" }, { Hat, "Pirate Hat" } })
            ItemInfoDatabase.Instance.allItemSellInfos[item.Key] = new ItemSellInfo { name = item.Value };
        ItemMarks.Plugin.lacks.Clear();
        ItemMarks.Plugin.breaks = false;
    }

    static List<SerializedItemDataAmount> Some(params int[] ids) { return ids.Select(i => new SerializedItemDataAmount { id = i, amount = 5 }).ToList(); }

    // What was handed over, or that the window opened.
    static string HandIn(params int[] offered)
    {
        QuestRewards.Instance.given.Clear();
        QuestRewards.Instance.open = false;
        quest = new Quest { questAsset = new QuestAsset { choiceRewards2 = Some(offered), guaranteeRewards2 = Some(Token) } };
        var done = 0;
        quest.CompleteQuest(Player.Instance, () => done++);
        if (QuestRewards.Instance.open) return "window" + (done == 0 ? "" : " and done");
        return string.Join(",", QuestRewards.Instance.given.ToArray()) + (done == 1 ? "" : " done " + done);
    }

    static string Said { get { return string.Join("|", NotificationStack.Instance.shown.ToArray()); } }

    static int Main()
    {
        World();
        Is(HandIn(Farming, Coins, Combat), Token + "x5," + Combat + "x5", "the lowest skill, with what the quest gives anyway");
        Is(Said, "Picked Combat EXP over Farming EXP, Coins", "told");
        Is(quest.questAsset.guaranteeRewards2.Count, 1, "the quest itself stays as it was");
        Is(HandIn(Combat, Mana), Token + "x5," + Mana + "x5", "a lasting bonus before experience");
        Is(HandIn(Mana, Health), Token + "x5," + Health + "x5", "health before mana");
        Is(HandIn(Cookies, Coins), Token + "x5," + Coins + "x5", "money before what isn't needed");
        ItemMarks.Plugin.lacks[Fabric] = 2;
        Is(HandIn(Mana, Fabric), Token + "x5," + Fabric + "x5", "what is needed first of all");
        Is(HandIn(Coins, Hat), "window", "looks are the player's to choose");
        Is(HandIn(Cookies, Fabric + 1000000), "window", "and what it doesn't know");
        Is(RewardPicker.Plugin.Decides(Some(Farming, Coins)) + " " + RewardPicker.Plugin.Decides(Some(Coins, Hat)), "True False", "and it can be asked first");
        Is(HandIn(), "window", "no choice: as the game does it");
        QuestRewards.Instance.open = false;
        QuestRewards.Instance.SetRewards(Some(Coins), Some(), null);
        QuestRewards.Instance.EnableRewardsPopup();
        Is(QuestRewards.Instance.open, true, "an arena's window stays");
        World("[Quests]\nPick rewards = false\n");
        Is(HandIn(Farming, Coins), "window", "turned off");
        World();
        ItemMarks.Plugin.breaks = true;
        Is(HandIn(Farming, Coins), "window", "broken: the game's own window");
        Call(plugin, "Update");
        Is(Said, "Reward Picker: picking quest rewards is off, the game changed", "told once");
        return Done();
    }
}
