using TMPro;
using UnityEngine;
using Wish;
using static Testing;

namespace FarmRounds
{
    public static class Plugin
    {
        public static System.Collections.Generic.Dictionary<int, int[]> growing = new System.Collections.Generic.Dictionary<int, int[]>();
        public static System.Collections.Generic.Dictionary<int, int[]> Growing() { return growing; }
    }
}

static class Test
{
    static QuestOverview.Plugin plugin;
    static QuestList log;
    static QuestBundle quest;

    static void Log(string toDo, bool done)
    {
        plugin = Launch<QuestOverview.Plugin>(QuestOverview.Plugin.Id);
        Player.Instance = new Player();
        NotificationStack.Instance = new NotificationStack();
        QuestManager.Instance = null;
        GameSave.Instance = new GameSave { CurrentWorld = new WorldData(), CurrentSave = new GameSaveData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        log = new QuestList();
        quest = log.Add("Smith", new Quest { questAsset = new QuestAsset(), done = done });
        quest.questNavigation = new QuestNavigation();
        quest.questNavigation.questName.color = quest.questNavigation.questCompletionCount.color = Color.white;
        quest.questPanel.questProgress.text = toDo;
        log.Refresh();
    }

    static TextMeshProUGUI Line { get { return quest.questNavigation.transform.Find(QuestOverview.Plugin.LineName).GetComponent<TextMeshProUGUI>(); } }
    static bool Green(TextMeshProUGUI text) { return text.color.r < 0.6f && text.color.g == 1f; }

    static void Order()
    {
        Log("", false);
        log.questLog.Clear();
        log.quests.Clear();
        System.Action<string, bool, int, float> add = (name, done, days, gone) =>
        {
            var b = log.Add(name, new Quest { questAsset = new QuestAsset { daysToDo = days }, done = done });
            b.complete = done;
            b.quest.progress["Days"] = System.BitConverter.GetBytes(gone);
        };
        add("Main", false, 0, 0f);
        add("TrackAnything recipe Jam", false, 0, 0f);
        add("Side", false, 0, 0f);
        add("Far", false, 7, 1f);
        add("Soon", false, 4, 1f);
        add("Today", false, 4, 4f);
        add("Ready", true, 0, 0f);
        add("TrackAnything recipe Done", true, 0, 0f);
        log.Refresh();
        System.Func<string> order = () => string.Join(",", log.quests.ConvertAll(b => b.quest.name.Replace("TrackAnything recipe ", "")).ToArray());
        Is(order(), "Ready,Done,Today,Soon,Main,Side,Far,Jam", "ready, then short of time, then the game's order, tracked ones last");
        plugin.Config.Bind("Quests", "Sort", true).Value = false;
        log.quests.Reverse();
        log.Refresh();
        Is(order(), "Jam,Far,Side,Main,Soon,Today,Done,Ready", "left alone when off");
        plugin.Config.Bind("Quests", "Sort", true).Value = true;
    }

    static string Asks(int days, int gone, params int[] items)
    {
        var wants = new ItemCollectionQuestRequirement();
        foreach (var item in items) wants.items2.Add(new SerializedItemDataAmount { id = item, amount = 5 });
        var text = new GameObject("text").AddComponent<TextMeshProUGUI>();
        text.text = "";
        var asked = new Quest { questAsset = new QuestAsset { daysToDo = days } };
        asked.progress["Days"] = System.BitConverter.GetBytes((float)gone);
        wants.CheckForCompletion(asked, text);
        wants.CheckForCompletion(asked, null);
        return text.text.Replace("<color=#FFFFFF>   ", "").Replace("<color=#FFB0A0>   ", "!").Replace("</color>\n", "|");
    }

    static void Growing()
    {
        const int Wheat = 11000, Seed = 12000, Stone = 2001;
        FarmRounds.Plugin.growing.Clear();
        Log("", false);
        DayCycle.Instance = new DayCycle();
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        ItemInfoDatabase.Instance.allItemSellInfos[Wheat] = new ItemSellInfo { name = "Wheat" };
        ItemInfoDatabase.Instance.cropInfos[Seed] = new CropInfo { cropStages = new[] { 0, 1, 4 }, seasons = new System.Collections.Generic.List<Season> { Season.Spring } };
        Is(Asks(0, 0, Wheat), "4 days to grow|", "from today");
        Is(Asks(0, 0, Stone), "", "a stone doesn't");
        Is(Asks(0, 0, Stone, Wheat), "Wheat: 4 days to grow|", "named among others");
        Is(Asks(6, 2, Wheat), "4 days to grow|", "just in time");
        Is(Asks(6, 3, Wheat), "!4 days to grow, too late|", "too late");
        DayCycle.Instance.Season = Season.Winter;
        Is(Asks(0, 0, Wheat), "4 days to grow, only in Spring|", "out of season");
        FarmRounds.Plugin.growing[Wheat] = new[] { 8, 1 };
        Is(Asks(6, 3, Wheat), "8 planted, ripe in 1 day|", "those in the ground");
        FarmRounds.Plugin.growing[Wheat] = new[] { 3, 0 };
        Is(Asks(6, 6, Wheat), "3 planted, ripe now|", "ready");
        Player.Instance.Inventory.held[Wheat] = 5;
        Is(Asks(0, 0, Wheat), "", "enough of it");
    }

    static void OnlyWaiting()
    {
        const int Wheat = 11000, Seed = 12000, Coal = 1108;
        FarmRounds.Plugin.growing.Clear();
        Log("", false);
        log.questLog.Clear();
        log.quests.Clear();
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        System.Func<string, int, int, QuestBundle> order = (name, item, days) =>
        {
            var asset = new QuestAsset { daysToDo = days };
            asset.name = name;
            asset.itemRequirements.Add(new ItemCollectionQuestRequirement());
            asset.itemRequirements[0].items2.Add(new SerializedItemDataAmount { id = item, amount = 5 });
            var b = log.Add(name, new Quest { questAsset = asset });
            GameSave.Instance.CurrentSave.characterData.QuestData[name] = new System.Collections.Generic.Dictionary<string, byte[]>();
            b.quest.SetProgress("tracking", 1f);
            return b;
        };
        var first = order("First", Wheat, 3);
        var second = order("Second", Wheat, 0);
        var mine = order("Mine", Coal, 0);
        System.Func<string> seen = () =>
        {
            Time.unscaledTime += 6f;
            log.Refresh();
            return string.Join(",", log.quests.FindAll(b => b.questTrackingDescription.gameObject.activeSelf).ConvertAll(b => b.quest.name).ToArray());
        };
        Is(seen(), "First,Second,Mine", "nothing on its way");
        FarmRounds.Plugin.growing[Wheat] = new[] { 7, 2 };
        Is(seen(), "Second,Mine", "enough in the ground for one of them");
        FarmRounds.Plugin.growing[Wheat] = new[] { 10, 2 };
        Is(seen(), "Mine", "for both");
        second.quest.SetProgress("tracking", 0f);
        FarmRounds.Plugin.growing[Wheat] = new[] { 10, 0 };
        Is(seen(), "First,Mine", "ripe: back, but not one the player stopped tracking");
        FarmRounds.Plugin.growing[Wheat] = new[] { 10, 4 };
        Is(seen(), "First,Mine", "too late is nothing to wait for");
        FarmRounds.Plugin.growing[Wheat] = new[] { 10, 2 };
        Is(seen(), "Mine", "off again");
        Player.Instance.Inventory.held[Wheat] = 5;
        Is(seen(), "First,Mine", "ready to hand in");
        Player.Instance.Inventory.held[Wheat] = 0;
        Is(seen(), "Mine", "and once more");
        plugin.Config.Bind("Quests", "Hide what only needs waiting", true).Value = false;
        Is(seen(), "First,Mine", "turned off");
    }

    static int Main()
    {
        OnlyWaiting();
        Growing();
        Order();
        Log("<color=#FFFFFF> - Mithril Bar 1/15</color>\n<color=#92FF86> - Coal 5/5</color>\n<color=#FFFFFF> - Gold 20/6000</color>\n", false);
        Is(Line.text, "Mithril Bar 1/15, Gold 20/6000", "only what is missing");
        Is(Green(quest.questNavigation.questName) || Green(quest.questNavigation.questCompletionCount), false, "in the game's colours");

        quest.quest.done = true;
        quest.questPanel.questProgress.text = "<color=#92FF86> - 80 Wood Plank\n - Repair it, Sun Haven</color>\n";
        log.Refresh();
        Is(Line.text, "Repair it, Sun Haven", "where to go once all is there");
        Is(Green(quest.questNavigation.questName) && Green(quest.questNavigation.questCompletionCount) && Green(Line), true, "all green");
        Near(quest.questNavigation.questName.GetComponent<RectTransform>().anchoredPosition.y, 4.5f, "the name moves up once");

        quest.quest.done = false;
        log.Refresh();
        Is(Green(quest.questNavigation.questName), false, "back when an item is spent");
        log.Add("Second", new Quest { questAsset = new QuestAsset(), done = true });
        log.Refresh();
        Log("", false);
        Is(Line.text, "", "nothing to say");

        quest.questPanel.questProgress = null;
        log.Refresh();
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown[0], "Quest Overview: the quest list's overview is off, the game changed", "told");
        return Done();
    }
}
