using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;
using static Testing;

namespace RewardPicker
{
    static class Plugin
    {
        internal static bool decides;
        public static bool Decides(List<SerializedItemDataAmount> offered) { return decides; }
    }
}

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
        var gives = new QuestAsset { questType = QuestType.SunHavenNorml };
        gives.choiceRewards2.Add(new SerializedItemDataAmount { id = 60000 });
        var a = Add("dress", gives);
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
        UIHandler.InventoryOpen = true;
        RewardPicker.Plugin.decides = true;
        Button(Add("coat", gives)).GetComponent<Button>().onClick.Invoke();
        Is(kitty.completed.Count + " " + UIHandler.InventoryOpen, "2 True", "the menu stays when the reward is picked for you");
        RewardPicker.Plugin.decides = false;
    }

    const int Peanut = 11100, Pick = 3102;
    static Chest chest;

    static SlotItemData Slot(int id, int amount) { return new SlotItemData { item = new NormalItem(id), id = id, amount = amount, slot = new Slot() }; }

    static void Board(int bag, int stored, bool decides = true, bool room = true, string settings = "")
    {
        World();
        if (settings != "") plugin = Launch<HandInAnywhere.Plugin>(HandInAnywhere.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Prefabs.Instance = new Prefabs();
        GameSave.Instance = new GameSave { CurrentWorld = new WorldData(), CurrentSave = new GameSaveData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        ScenePortalManager.ActiveSceneName = "2playerfarm";
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        foreach (var id in new[] { Peanut, Pick, 1 }) ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = "Thing", stackSize = id == 1 ? 1 : 100 };
        Player.Instance.Inventory.SetSlots(Slot(bag > 0 ? Peanut : 1, bag > 0 ? bag : 1), room ? Slot(0, 0) : Slot(1, 1));
        chest = new Chest { sellingInventory = new Inventory() };
        chest.sellingInventory.SetSlots(Slot(Peanut, stored));
        ChestManager.associatedChests.Clear();
        ChestManager.associatedChests[chest.sellingInventory] = chest;
        Object.scene.Clear();
        Object.scene.Add(chest);
        RewardPicker.Plugin.decides = decides;
        Time.unscaledTime += 100f;
    }

    static QuestAsset Wants(string name, int item, int amount)
    {
        var asset = new QuestAsset { name = name, questName = name };
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = item, amount = amount });
        asset.itemRequirements.Add(need);
        asset.choiceRewards2.Add(new SerializedItemDataAmount { id = 60000 });
        return asset;
    }

    static string Accept(QuestAsset asset)
    {
        new TaskPopup().Of(asset).AcceptQuest();
        return Later();
    }

    static string Later()
    {
        Time.unscaledTime += 1f;
        Call(plugin, "Update");
        var said = string.Join("|", NotificationStack.Instance.shown.ToArray());
        NotificationStack.Instance.shown.Clear();
        return string.Join(",", kitty.completed.ToArray()) + " " + said;
    }

    static int Stored { get { return chest.sellingInventory.Items.Sum(s => s.amount); } }

    static void Accepting()
    {
        Board(5, 0);
        Is(Accept(Wants("Nuts", Peanut, 5)) + UIHandler.InventoryOpen, "Nuts Nuts: handed inTrue", "at once, and the menu stays");
        Board(2, 9);
        Is(Accept(Wants("Nuts", Peanut, 5)) + Stored, "Nuts Nuts: handed in6", "the rest from a chest");
        Board(2, 2);
        Is(Accept(Wants("Nuts", Peanut, 5)) + Stored, " 2", "not enough: an ordinary quest, and the chest is left alone");
        Board(0, 9, true, false);
        Is(Accept(Wants("Nuts", Peanut, 5)) + Stored, " Nuts: your bag has no room for what it asks for9", "a full bag");
        Board(2, 9, false);
        Is(Accept(Wants("Nuts", Peanut, 5)) + UIHandler.InventoryOpen, " Nuts: ready to hand in, with a reward to chooseTrue", "a choice of the player's");
        Is(HandInAnywhere.Plugin.StaysOpen("Nuts"), false, "which needs the screen");
        Board(0, 0);
        Player.Instance.Inventory.SetSlots(Slot(Pick, 1));
        Is(Accept(Wants("Rusty", Pick, 1)), " Rusty: takes a tool or gear of yours, so handing it in is up to you", "a tool in use");
        Board(20, 0);
        QuestRewards.Instance.AcceptingRewards = true;
        Is(Accept(Wants("Nuts", Peanut, 5)), " ", "waits for the rewards of the one before");
        QuestRewards.Instance.AcceptingRewards = false;
        Is(Later(), "Nuts Nuts: handed in", "then goes on");
        Board(5, 0, true, true, "[Notice boards]\nHand in at once = false\n");
        Is(Accept(Wants("Nuts", Peanut, 5)), " ", "turned off");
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
        Accepting();
        Breaking();
        return Done();
    }
}
