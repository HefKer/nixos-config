using TMPro;
using UnityEngine;
using Wish;
using static Testing;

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
        log = new QuestList();
        quest = log.Add("Smith", new Quest { questAsset = new QuestAsset(), done = done });
        quest.questNavigation = new QuestNavigation();
        quest.questNavigation.questName.color = quest.questNavigation.questCompletionCount.color = Color.white;
        quest.questPanel.questProgress.text = toDo;
        log.Refresh();
    }

    static TextMeshProUGUI Line { get { return quest.questNavigation.transform.Find(QuestOverview.Plugin.LineName).GetComponent<TextMeshProUGUI>(); } }
    static bool Green(TextMeshProUGUI text) { return text.color.r < 0.6f && text.color.g == 1f; }

    static int Main()
    {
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
