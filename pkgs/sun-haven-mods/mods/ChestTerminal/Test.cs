using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wish;
using ZeroFormatter;
using static Testing;

namespace ItemMarks
{
    // As our own Item Marks offers it.
    public static class Plugin
    {
        internal static Dictionary<int, int> wants;
        public static Dictionary<int, int> MuseumWants() { return wants; }
    }
}

namespace GiftNotes
{
    public static class Plugin
    {
        internal static Dictionary<int, string> liked = new Dictionary<int, string>();
        public static Dictionary<int, string> LikedBy() { return liked; }
    }
}

static class Test
{
    // Real ids: the recipes and the list of goods are the game's.
    const int Wood = 2003, Bar = 1205, Table = 9350, ChestId = 10110;
    const short Yard = 2, Rooftop = 112;
    static ChestTerminal.Plugin plugin;
    static QuestList log;

    static void World(bool keep = false)
    {
        var data = Path.Combine(Directory.GetCurrentDirectory(), "data");
        if (!keep && Directory.Exists(data)) Directory.Delete(data, true);
        Application.persistentDataPath = data;
        ItemMarks.Plugin.wants = new Dictionary<int, int>();
        GiftNotes.Plugin.liked.Clear();
        plugin = Launch<ChestTerminal.Plugin>(ChestTerminal.Plugin.Id);
        Object.scene.Clear();
        Time.unscaledTime = 100f;
        NotificationStack.Instance = new NotificationStack();
        log = new QuestList();
        Player.Instance = new Player { QuestList = log };
        QuestManager.Instance = new QuestManager();
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" }, CurrentWorld = new WorldData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        SceneSettingsManager.Instance.sceneDictionary[Yard] = new SceneSettings { sceneName = "2playerfarm" };
        SceneSettingsManager.Instance.sceneDictionary[Rooftop] = new SceneSettings { sceneName = "WithergateRooftopFarm" };
        ScenePortalManager.ActiveSceneIndex = Yard;
        ScenePortalManager.ActiveSceneName = "2playerfarm";
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        foreach (var id in new[] { Wood, Bar, Table }) ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = "item " + id, stackSize = 999 };
    }

    static QuestAsset Asks(string name, int amount, bool repeats = false)
    {
        var quest = new QuestAsset { name = name, questType = QuestType.SunHavenNorml, repeatable = repeats };
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = Wood, amount = amount });
        quest.itemRequirements.Add(need);
        QuestManager.Instance.Add(quest);
        return quest;
    }

    static int Keeps(int id)
    {
        Time.unscaledTime += 6f;
        return ChestTerminal.Keep.Amount(id);
    }

    static string Line(int id)
    {
        Time.unscaledTime += 6f;
        return ChestTerminal.Plugin.KeepLine(id);
    }

    static void Keeping()
    {
        World();
        var before = Keeps(Wood);
        Is(before > 20, true, "enough for a recipe, and some to spare");
        Asks("later", 30);
        Is(Keeps(Wood), before + 30, "a quest not met yet");
        Is(Line(Wood), "<b>Keep:</b> " + (before + 30), "whose name isn't told");
        GameSave.Instance.progress.Add("later");
        Is(Keeps(Wood), before, "done");
        Asks("again", 7, true);
        Asks("board", 9, true);
        Is(Keeps(Wood), before + 9, "quests that repeat, one at a time");
        Asks("TrackAnything dropped", 500);
        Is(Keeps(Wood), before + 9, "a repair no longer tracked");
        log.Add("TrackAnything dropped", new Quest { questAsset = QuestManager.Instance.GetQuest("TrackAnything dropped") });
        Is(Keeps(Wood), before + 509, "tracked");
        ItemMarks.Plugin.wants[Wood] = 3;
        GiftNotes.Plugin.liked[Wood] = "Lynn";
        Is(Keeps(Wood), before + 517, "the museum and gifts");
        ItemInfoDatabase.Instance.allItemSellInfos[Bar].itemType = ItemType.Food;
        var bars = Keeps(Bar);
        GameSave.Instance.CurrentSave.characterData.FoodStats[Bar] = 1;
        Is(Keeps(Bar), bars - 1, "one of a food never eaten");
        Is(Line(Table), null, "a table is no goods");
        var taken = Asks("taken", 5);
        taken.removeItemsOnComplete2.Add(new SerializedItemDataAmount { id = Wood, amount = 8 });
        Is(Keeps(Wood), before + 525, "a quest that takes more than it shows");
    }

    static void Overstock()
    {
        World();
        var keep = Keeps(Wood);
        Player.Instance.Inventory.held[Wood] = keep;
        Is(ChestTerminal.Plugin.Overstocked().Count, 0, "just enough");
        var chest = new Chest { sellingInventory = new Inventory() };
        chest.sellingInventory.held[Wood] = 4;
        Object.scene.Add(chest);
        var far = new ChestData();
        far.items[0] = new InventoryItemData { Item = new NormalItem(Wood), Amount = 6 };
        GameSave.Instance.CurrentWorld.Decorations[Rooftop] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey(), new DecorationPositionData { id = ChestId, meta = ZeroFormatterSerializer.Serialize(far) } } };
        Is(Line(Wood), "<b>Keep:</b> " + keep + ", <color=#92FF86>10 to spare</color>", "chests everywhere");
        Is(string.Join(",", new List<int>(ChestTerminal.Plugin.Overstocked()).ConvertAll(i => i.ToString()).ToArray()), Wood.ToString(), "marked");
        ItemMarks.Plugin.wants = null;
        Is(Line(Wood), "<b>Keep:</b> " + keep, "nothing is spare before the museum's list is known");
        ItemMarks.Plugin.wants = new Dictionary<int, int>();

        ChestTerminal.Keep.Set(Wood, 5);
        Is(Line(Wood), "<b>Keep:</b> 5, <color=#92FF86>" + (keep + 5) + " to spare</color>", "set by hand");
        log.Add("now", new Quest { questAsset = Asks("now", 8) });
        Is(Keeps(Wood), 8, "never below what an accepted quest asks");
        ChestTerminal.Keep.Set(Wood, ChestTerminal.Keep.Never);
        World(true);
        Player.Instance.Inventory.held[Wood] = 9999;
        Is(Line(Wood), "<b>Never sell</b>", "remembered after a restart");
        Is(ChestTerminal.Plugin.Overstocked().Count, 0, "and never spare");
        GameSave.Instance.CurrentSave.fileName = "Other.save";
        Is(Line(Wood).StartsWith("<b>Keep:</b>"), true, "another character has their own");
        ChestTerminal.Keep.Set(Wood, 1);
        ChestTerminal.Keep.Set(Wood, null);
        Is(Keeps(Wood), keep, "back to the worked out amount");
        File.WriteAllText(Path.Combine(Path.Combine(Application.persistentDataPath, "ChestTerminal"), "Third.txt"), "junk\n2003\tmany\n2003\t-4\n");
        GameSave.Instance.CurrentSave.fileName = "Third.save";
        Is(Keeps(Wood), keep, "lines that can't be read are skipped");
    }

    static void Breaking()
    {
        World();
        QuestManager.Instance = null;
        Is(Line(Wood), null, "no line without the game's quests");
        Is(ChestTerminal.Plugin.Overstocked().Count, 0, "nothing spare");
        Call(plugin, "Update");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Chest Terminal: the terminal is off, the game changed", "told");
    }

    static int Main()
    {
        Keeping();
        Overstock();
        Breaking();
        return Done();
    }
}
