using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;
using static Testing;

static class Test
{
    static QuestList log;
    static NPCAI kitty;
    static HandInAnywhere.Plugin plugin;

    static void World()
    {
        plugin = Launch<HandInAnywhere.Plugin>(HandInAnywhere.Plugin.Id);
        log = new QuestList();
        Player.Instance = new Player { QuestList = log };
        kitty = new NPCAI();
        NPCManager.Instance = new NPCManager();
        NPCManager.Instance.npcs["Kitty"] = kitty;
        QuestRewards.Instance = new QuestRewards();
        UIHandler.Instance = new UIHandler();
        UIHandler.InventoryOpen = true;
    }

    static GameObject Button(QuestBundle b)
    {
        var t = b.questPanel.transform.Find(HandInAnywhere.Plugin.ButtonName);
        return t ? t.gameObject : null;
    }

    static bool Shown(QuestBundle b) { return Button(b) && Button(b).activeSelf; }

    static QuestBundle Add(string name, QuestAsset asset, bool done = true)
    {
        var b = log.Add(name, new Quest { questAsset = asset, done = done });
        log.Refresh();
        return b;
    }

    static void WhichQuests()
    {
        World();
        Is(Shown(Add("board", new QuestAsset())), true, "a finished board quest");
        Is(Shown(Add("side", new QuestAsset { questType = QuestType.SunHavenNorml })), true, "a finished side quest");
        Is(Shown(Add("story", new QuestAsset { questType = QuestType.SunHavenGNQ })), false, "a story quest");
        Is(Shown(Add("hangout", new QuestAsset { questType = QuestType.SunHavenNorml, endTex = "" })), false, "a quest that ends at a place");
        Is(Shown(Add("nobody", new QuestAsset { npcToTurnInTo = "" })), false, "a quest without an NPC");
        Is(Shown(Add("absent", new QuestAsset { npcToTurnInTo = "Nobody" })), false, "an NPC not in the world");
        var hidden = log.Add("hidden", new Quest { questAsset = new QuestAsset() });
        hidden.questPanel = null;
        log.Refresh();

        var b = Add("open", new QuestAsset(), false);
        Is(Shown(b), false, "an unfinished quest");
        b.quest.done = true;
        log.Refresh();
        Is(Shown(b), true, "once finished");
        Is(string.Join(",", HandInAnywhere.Plugin.Ready().ToArray()), "board,side,open", "the same ones for What To Do");
        var first = Button(b);
        log.Refresh();
        Is(ReferenceEquals(first, Button(b)), true, "one button per quest");
        b.quest.done = false;
        log.Refresh();
        Is(Shown(b), false, "hidden again when the items are gone");
        Is(first.transform.Find("Label").gameObject.GetComponent<TextMeshProUGUI>().text, "Hand in", "its label");
    }

    static void Clicking()
    {
        World();
        var a = Add("dress", new QuestAsset { questType = QuestType.SunHavenNorml });
        var click = Button(a).GetComponent<Button>().onClick;
        a.quest.done = false;
        click.Invoke();
        Is(kitty.completed.Count, 0, "items gone since: nothing handed in");
        Is(UIHandler.InventoryOpen, true, "and the menu stays");
        a.quest.done = true;
        QuestRewards.Instance.AcceptingRewards = true;
        click.Invoke();
        Is(kitty.completed.Count, 0, "rewards still waiting: nothing handed in");
        QuestRewards.Instance.AcceptingRewards = false;
        kitty.ready = "another";
        click.Invoke();
        Is(string.Join(",", kitty.completed.ToArray()), "dress", "hands in this quest, not the one the NPC had ready");
        Is(kitty.menuOpenOnComplete, false, "with the menu closed first");
        log.questLog.Remove("dress");
        click.Invoke();
        Is(kitty.completed.Count, 1, "never twice");
    }

    static void Breaking()
    {
        World();
        var stack = NotificationStack.Instance = new NotificationStack();
        var a = Add("dress", new QuestAsset());
        kitty.throws = true;
        Button(a).GetComponent<Button>().onClick.Invoke();
        kitty.throws = false;
        Button(a).GetComponent<Button>().onClick.Invoke();
        Is(kitty.completed.Count, 0, "off after a failure");
        Is(Shown(Add("next", new QuestAsset())), false, "no new buttons");
        Call(plugin, "Update");
        Call(plugin, "Update");
        Is(string.Join("|", stack.shown.ToArray()), "Hand In Anywhere: handing in quests from the log is off, the game changed", "told once");
    }

    static int Main()
    {
        WhichQuests();
        Clicking();
        Breaking();
        return Done();
    }
}
