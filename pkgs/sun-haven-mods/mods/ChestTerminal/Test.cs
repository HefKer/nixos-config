using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;
using ZeroFormatter;
using static Testing;
using Object = UnityEngine.Object;

namespace ItemMarks
{
    // As our own Item Marks offers it.
    public static class Plugin
    {
        internal static Dictionary<int, int> wants;
        public static Dictionary<int, int> MuseumWants() { return wants; }
        internal static List<KeyValuePair<string, int[]>> slots;
        public static List<KeyValuePair<string, int[]>> MuseumSlots() { return slots; }
        internal static HashSet<Transform> hearts = new HashSet<Transform>();
        public static void Heart(Transform picture, bool on)
        {
            if (on) hearts.Add(picture);
            else hearts.Remove(picture);
        }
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
        UIHandler.InventoryOpen = true;
        GameSave.Coins = 10000;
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
        Is(Line(Wood), "<b>Keep:</b> " + (before + 30) + " (crafting " + before + ", later quests 30)", "whose name isn't told");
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
        ItemInfoDatabase.Instance.allItemSellInfos[Soup] = new ItemSellInfo { name = "Tomato Soup", stackSize = 999, sellPrice = 9f, itemType = ItemType.Food };
        var soups = Keeps(Soup);
        Is(Line(Soup), "<b>Keep:</b> " + soups + " (to eat 5)", "with why");
        GameSave.Instance.CurrentSave.characterData.FoodStats[Soup] = 1;
        Is(Keeps(Soup), soups - 1, "one bite less to come");
        Is(Line(Table), null, "a table is no goods");
        foreach (var supply in new[] { 13201, 4501, 4509 })
        {
            ItemInfoDatabase.Instance.allItemSellInfos[supply] = new ItemSellInfo { name = "supply", stackSize = 100 };
            Player.Instance.Inventory.held[supply] = 999;
            Is(Line(supply), null, "feed, fertilizer and bait are to use, not to sell");
        }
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
        Is(Line(Wood), "<b>Keep:</b> " + keep + " (crafting " + keep + "), <color=#92FF86>10 to spare</color>", "chests everywhere");
        Is(string.Join(",", new List<int>(ChestTerminal.Plugin.Overstocked()).ConvertAll(i => i.ToString()).ToArray()), Wood.ToString(), "marked");
        ItemMarks.Plugin.wants = null;
        Is(Line(Wood), "<b>Keep:</b> " + keep + " (crafting " + keep + ")", "nothing is spare before the museum's list is known");
        ItemMarks.Plugin.wants = new Dictionary<int, int>();

        ChestTerminal.Keep.Set(Wood, 5);
        Is(Line(Wood), "<b>Keep:</b> 5 (set by you), <color=#92FF86>" + (keep + 5) + " to spare</color>", "set by hand");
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

    // A station on the farm the player is on, as the save holds it.
    static void Stands(params int[] ids)
    {
        GameSave.Instance.CurrentWorld.Decorations[Yard] = ids.ToDictionary(i => new DecorationKey { X = (ushort)i }, i => new DecorationPositionData { id = i });
    }

    static void Planning()
    {
        const int MithrilOre = 1103, MithrilBar = 1203, Pickaxe = 3104, AdamantPickaxe = 3103, Key = 1254, ElvenLog = 2017, Barn = 10779, Smelt = 10690, Forge = 9352, Elven = 10867;
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        foreach (var item in new Dictionary<int, string> { { MithrilOre, "Mithril Ore" }, { MithrilBar, "Mithril Bar" }, { ElvenLog, "Elven Log" }, { Pickaxe, "Mithril Pickaxe" }, { Barn, "Elven Barn" } }) known[item.Key] = new ItemSellInfo { name = item.Value, stackSize = 999, sellPrice = 5f };
        var held = Player.Instance.Inventory.held;
        Stands(Smelt, Forge);
        var ore = Keeps(MithrilOre);
        Is(Line(MithrilOre).Contains("To craft"), false, "nothing locked is planned, nor told");
        GameSave.Instance.progress.Add("MiningLevel20");
        var all = Keeps(MithrilOre);
        Is(all > ore + 33, true, "ore for the bars of what is still to craft");
        Is(Line(MithrilOre).Contains("<b>To craft:</b> Mithril "), true, "and what for");
        Is(ChestTerminal.Plugin.Upgrades().Any(u => u.EndsWith("Mithril Pickaxe")), true, "told to What To Do");
        var tools = Near("Mine", 0, Pickaxe, 1);
        var without = Keeps(MithrilOre);
        Is(all - without, 33, "less once the pickaxe is there");
        tools.sellingInventory.Items[0] = Slots(1, 0, AdamantPickaxe, 1).Items[0];
        Is(Keeps(MithrilOre), all, "a lesser one doesn't do");
        held[Key] = 3;
        Is(all - Keeps(MithrilOre), 36, "less for keys already made");
        held.Remove(Key);
        GameSave.Instance.world.Add("minesUnlock31");
        GameSave.Instance.world.Add("minesUnlockTemp32");
        Is(all - Keeps(MithrilOre), 12, "or gates open for good");
        foreach (var gate in Enumerable.Range(31, 10).Select(g => g.ToString()).Concat(new[] { "40A" })) GameSave.Instance.world.Add("minesUnlock" + gate);
        Is(all - Keeps(MithrilOre), 11 * 12, "none once all are");
        GameSave.Instance.world.Clear();
        held[MithrilBar] = 10;
        Is(all - Keeps(MithrilOre), 30, "bars there need no ore");
        held.Remove(MithrilBar);
        Player.Instance.Inventory.held[MithrilOre] = 35;
        Is(ChestTerminal.Plugin.Overstocked().Contains(MithrilOre), false, "none of it is sold");

        var log = Keeps(ElvenLog);
        Stands(Smelt, Forge, Elven);
        var logs = Keeps(ElvenLog);
        Is(logs >= log + 100, true, "logs for the planks of a barn");
        Stands(Smelt, Forge, Elven, Barn);
        Is(logs - Keeps(ElvenLog), 100, "which stands by now");
        Far(Smelt, ZeroFormatterSerializer.Serialize(new CraftingTableData { items = new List<ItemCraftInfo> { new ItemCraftInfo { item = new NormalItem(Pickaxe), amount = 1 } } }));
        Is(all - Keeps(MithrilOre), 33, "one being made on another farm counts as there");
    }

    // Right click, as in the bag.
    static void Boxes()
    {
        const int Box = 18000;
        Yards();
        ItemInfoDatabase.Instance.allItemSellInfos[Box] = new ItemSellInfo { name = "Small Chest", stackSize = 99 };
        PSS.Database.items[Box] = new ItemData { id = Box, useItem = new ConsumableBag { id = Box, gives = Coal } };
        var terminal = Near("Terminal", 0, Box, 4);
        var root = Open(terminal);
        Is(Text(root, "Info").StartsWith("Right click opens boxes"), true, "said when there is one");
        Input.right = true;
        Cell(root, Box).onPointerDown();
        Is(Text(root, "Info") + " " + Keep(Coal) + " " + Keep(Box), "Opened 1 Small Chest 3 3", "one");
        Input.shift = true;
        Cell(root, Box).onPointerDown();
        Input.right = Input.shift = false;
        Is(Text(root, "Info") + " " + Keep(Coal) + " " + Keep(Box), "Opened 3 Small Chest 12 0", "with Shift all");
        PSS.Database.items.Remove(Box);
    }

    static int Keep(int id) { return ChestTerminal.Keep.Owned(id); }

    // What was just begun at a station is no longer an upgrade to make, at once.
    static void Begun()
    {
        const int Pickaxe = 3104, Smelt = 10690, Forge = 9352;
        Yards();
        Stands(Smelt, Forge);
        GameSave.Instance.progress.Add("MiningLevel20");
        Time.unscaledTime += 6f;
        Is(ChestTerminal.Plugin.Upgrades().Any(u => u.EndsWith("Mithril Pickaxe")), true, "worth making");
        Far(Smelt, ZeroFormatterSerializer.Serialize(new CraftingTableData { items = new List<ItemCraftInfo> { new ItemCraftInfo { item = new NormalItem(Pickaxe), amount = 1 } } }));
        var better = ChestTerminal.Plugin.Upgrades();
        Is(better.Any(u => u.EndsWith("Mithril Pickaxe") || u.EndsWith("Adamant Pickaxe")), false, "nor any below it");
    }

    // What belongs to two kinds goes where the name says, and what doesn't pile up only to its own kind.
    static void Leaving()
    {
        const int Berry = 16500, Dress = 22000, Blade = 4000, Quest = 21000, Pet = 13100;
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        known[Berry] = new ItemSellInfo { name = "Berry", stackSize = 999, itemType = ItemType.Food };
        foreach (var id in new[] { Dress, Blade, Quest, Pet }) known[id] = new ItemSellInfo { name = "one " + id, stackSize = 1 };
        ChestTerminal.Keep.Set(Berry, ChestTerminal.Keep.Never);
        plugin.Config.Bind("Stash", "Food to carry", 20).Value = 0;
        var terminal = Near("Terminal");
        var food = Near("Storage: Food, !Forage", 0, Berry, 1);
        var odd = Near("Storage: ! Food");
        var bag = Player.Instance.Inventory = Bag(10, Berry, 5, 11, Dress, 1, 12, Blade, 1, 13, Quest, 1, 14, Pet, 1, 15, Sword, 1);
        var root = Open(terminal);
        Press(root, "Stash");
        Is(List(food.sellingInventory), "0:16500x1", "not into the one that leaves it out, though it holds some");
        Is(List(bag), "10:16500x5,11:22000x1,12:4000x1,13:21000x1,14:13100x1,15:3000x1", "nor into one for all but food, and single things stay");
        var forage = Near("Storage: Forage");
        var looks = Near("Storage: Cosmetics, Quest items");
        var arms = Far(ChestId, ZeroFormatterSerializer.Serialize(Named("Storage: Weapons, Tools")));
        Press(root, "Stash");
        Is(List(forage.sellingInventory), "0:16500x5", "but into this");
        Is(string.Join(",", looks.sellingInventory.Items.Where(i => i.amount > 0).Select(i => i.item.ID().ToString()).ToArray()), "22000,21000", "clothes and quest items");
        Is(string.Join(",", In(arms).items.Values.Where(i => i.Amount > 0).Select(i => i.Item.ID() + "x" + i.Amount).ToArray()), "4000x1,3000x1", "weapons and tools, on another farm too");
        Is(List(bag), "14:13100x1", "a pet stays without a chest of its kind");
        var pets = Near("Storage: Pets");
        Press(root, "Stash");
        Is(List(pets.sellingInventory), "0:13100x1", "and goes into one");
        bag = Player.Instance.Inventory = Bag(13, Quest, 1);
        var asks = new QuestAsset { name = "asks", questType = QuestType.SunHavenNorml };
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = Quest, amount = 1 });
        asks.itemRequirements.Add(need);
        log.Add("asks", new Quest { questAsset = asks });
        Time.unscaledTime += 6f;
        root = Open(terminal);
        Press(root, "Stash");
        Is(List(bag), "13:21000x1", "what an accepted quest asks for stays at hand");
        Is(List(odd.sellingInventory), "", "all but food takes nothing single");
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

    const int Coal = 2001, Sword = 3000, PortalId = 10111;
    static readonly int[] goods = { Wood, Bar, Coal, Sword };
    static CraftingTable table;
    static List<DecorationPositionData> far;
    static ushort spot;

    static void Yards()
    {
        World();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        known[Coal] = new ItemSellInfo { name = "Coal", stackSize = 999, sellPrice = 2f };
        known[Wood].name = "Wood";
        known[Bar].name = "Gold Bar";
        known[Sword] = new ItemSellInfo { name = "Sword", stackSize = 1 };
        known[PortalId] = new ItemSellInfo { name = "Portal", decorationType = DecorationType.SellingPortal };
        PSS.Database.items.Clear();
        foreach (var id in goods) PSS.Database.items[id] = new ItemData { id = id };
        table = new CraftingTable();
        table.Ui.titleText.font = new TMP_FontAsset();
        PSS.Database.items[10684] = new ItemData { useItem = new Placeable { _decoration = table } };
        Prefabs.Instance = new Prefabs();
        ChestManager.inventories.Clear();
        ChestManager.associatedChests.Clear();
        Pickup.ground.Clear();
        ZeroFormatterSerializer.loses = false;
        GameManager.Multiplayer = false;
        ItemIcon.PrimaryInventory = null;
        ItemIcon.ExternalInventory = null;
        Input.right = Input.shift = false;
        far = new List<DecorationPositionData>();
        Player.Instance.Inventory = Bag();
    }

    static Inventory Slots(int count, params int[] slotItemAmount)
    {
        var inventory = new Inventory();
        var slots = new SlotItemData[count];
        for (var i = 0; i < count; i++) slots[i] = new SlotItemData(new NormalItem(0), 0, i, new Slot { inventory = inventory });
        for (var i = 0; i < slotItemAmount.Length; i += 3)
        {
            var slot = slots[slotItemAmount[i]];
            slot.item = new NormalItem(slot.id = slotItemAmount[i + 1]);
            slot.amount = slotItemAmount[i + 2];
            var icon = new ItemIcon();
            icon.transform.SetParent(slot.slot.transform, false);
            icon.slot = slot.slot;
            icon.Initialize(slot);
        }
        inventory.SetSlots(slots);
        return inventory;
    }

    // Clothes come after the bag's fifty.
    static Inventory Bag(params int[] slotItemAmount) { return Slots(60, slotItemAmount); }

    static Chest Near(string name, params int[] slotItemAmount)
    {
        var chest = new Chest { sellingInventory = Slots(30, slotItemAmount) };
        chest.Title(name);
        var ui = chest.Window.transform;
        var at = ui;
        foreach (var part in new[] { "ExternalInventory", "Panel", "Slots", "EquipItems" })
        {
            var next = new GameObject(part).transform;
            next.SetParent(at, false);
            at = next;
        }
        foreach (var part in new[] { "ButtonsPanel", "SortChestButton" }) new GameObject(part).transform.SetParent(ui, false);
        Object.scene.Add(chest);
        ChestManager.inventories.Add(chest.sellingInventory);
        ChestManager.associatedChests[chest.sellingInventory] = chest;
        return chest;
    }

    static ChestData Saved(int slots, params int[] slotItemAmount)
    {
        var data = new ChestData { name = "far", color = 3 };
        for (short i = 0; i < slots; i++) data.items[i] = new InventoryItemData { Item = new NormalItem(0) };
        for (var i = 0; i < slotItemAmount.Length; i += 3) data.items[(short)slotItemAmount[i]] = new InventoryItemData { Item = new NormalItem(slotItemAmount[i + 1]), Amount = slotItemAmount[i + 2] };
        return data;
    }

    static DecorationPositionData Far(int id, byte[] meta)
    {
        var world = GameSave.Instance.CurrentWorld.Decorations;
        if (!world.ContainsKey(Rooftop)) world[Rooftop] = new Dictionary<DecorationKey, DecorationPositionData>();
        var place = new DecorationPositionData { id = id, meta = meta };
        world[Rooftop][new DecorationKey { X = spot++ }] = place;
        far.Add(place);
        return place;
    }

    static DecorationPositionData FarChest(params int[] slotItemAmount) { return Far(ChestId, ZeroFormatterSerializer.Serialize(Saved(30, slotItemAmount))); }

    static ChestData In(DecorationPositionData place)
    {
        if (place.meta == null) return new ChestData();
        var saved = ZeroFormatterSerializer.written[place.meta];
        var portal = saved as PortalData;
        if (portal == null) return (ChestData)saved;
        return portal.chests.ContainsKey(0) ? portal.chests[0] : new ChestData();
    }

    static string List(DecorationPositionData place) { return string.Join(",", In(place).items.OrderBy(i => i.Key).Where(i => i.Value.Amount > 0).Select(i => i.Key + ":" + i.Value.Item.ID() + "x" + i.Value.Amount).ToArray()); }
    static string List(Inventory inventory) { return string.Join(",", inventory.Items.Where(i => i.amount > 0).Select(i => i.slotNumber + ":" + i.item.ID() + "x" + i.amount).ToArray()); }

    // Opens it like the game: the bag goes into slots of the chest's window.
    static Transform Open(Chest chest)
    {
        ItemIcon.PrimaryInventory = Player.Instance.Inventory;
        ItemIcon.ExternalInventory = chest.sellingInventory;
        ChestManager.inventories.Remove(chest.sellingInventory);
        ChestManager.associatedChests.Remove(chest.sellingInventory);
        chest.Interact(0);
        return Root(chest);
    }

    static Transform Root(Chest chest) { return chest.Window.transform.Find("ExternalInventory/Panel/Slots/ChestTerminal"); }
    static bool Own(Chest chest) { return chest.Window.transform.Find("ExternalInventory/Panel/Slots/EquipItems").gameObject.activeSelf && chest.Window.transform.Find("ButtonsPanel").gameObject.activeSelf; }
    static void Press(Transform root, string button) { root.Find(button).GetComponent<Button>().onClick.Invoke(); }
    static string Text(Transform root, string label) { return (root.Find(label).Find("Label") ?? root.Find(label)).GetComponent<TextMeshProUGUI>().text; }
    static List<ItemImage> Cells(Transform root) { return root.GetComponentsInChildren<ItemImage>(true).ToList(); }
    static string Shown(Transform root) { return string.Join(",", Cells(root).Where(c => c.Item.ID() != 0).Select(c => c.Item.ID() + "x" + c.Amount + (c.disabled ? "-" : "")).ToArray()); }
    static ItemImage Cell(Transform root, int id) { return Cells(root).Find(c => c.Item.ID() == id); }

    static string Told()
    {
        Call(plugin, "Update");
        var told = string.Join("|", NotificationStack.Instance.shown.ToArray());
        NotificationStack.Instance.shown.Clear();
        return told;
    }

    static void Browsing()
    {
        // The switch another mod puts over the page buttons, a moment after the chest opens.
        Yards();
        var covered = Near("Terminal");
        var top = Open(covered);
        var late = new GameObject("ChestCraftingExclusionButton");
        late.transform.SetParent(covered.Window.transform, false);
        Call(plugin, "Update");
        Is(late.activeSelf, false, "out of the way of the page buttons");
        covered.SetChestNameAndUpdate("Ores");
        Is(late.activeSelf, true, "back once it is a plain chest");

        Yards();
        var plain = Near("Ores", 0, Coal, 5);
        Is(Open(plain), null, "a chest of any other name is a chest");
        Yards();
        var terminal = Near("  terminal\u2063\u2063\u2063", 4, Bar, 7);
        Near("Ores", 0, Coal, 5, 1, Coal, 999);
        var there = FarChest(0, Wood, 40, 3, Coal, 6);
        var root = Open(terminal);
        Is(Own(terminal), false, "its own slots are gone");
        Is(Shown(root), "1205x7,2001x1010,2003x40", "all chests, itself too");
        Is(Text(root, "Page"), "1/1", "on one page");
        root.GetComponentsInChildren<SunHavenInputField>(true)[0].text = "gold";
        Is(Shown(root), "1205x7", "found by name");
        root.GetComponentsInChildren<SunHavenInputField>(true)[0].text = "";

        Cell(root, Wood).onPointerDown();
        Is(List(Player.Instance.Inventory), "10:2003x40", "out of a chest on another farm, into the bag and not the hotbar");
        Is(List(there), "3:2001x6", "gone there");
        Is(In(there).name + In(there).color, "far3", "whose name and colour stay");
        Is(Shown(root), "1205x7,2001x1010,2003x0-", "the others keep their place");
        Is(Text(root, "Info"), "Took 40 Wood", "said");
        Cell(root, Wood).onPointerDown();
        Is(List(Player.Instance.Inventory), "10:2003x40", "nothing left to take");
        Cell(root, Coal).onPointerDown();
        Is(List(Player.Instance.Inventory), "10:2003x40,11:2001x999", "a stack at a time");
        Cell(root, Bar).onPointerDown();
        Is(List(terminal.sellingInventory), "", "its own content too");
        Is(terminal.sellingInventory.Items[4].slot.GetComponentsInChildren<ItemIcon>(true).Length, 0, "with its picture");
        Is(Player.Instance.Inventory.Items[12].slot.GetComponentsInChildren<ItemIcon>(true).Single().amount, 7, "which shows in the bag");

        terminal.SetChestNameAndUpdate("Terminal 2");
        Is(Root(terminal), null, "another name makes it a chest again");
        Is(Own(terminal), true, "with its slots");
        terminal.SetChestNameAndUpdate("Terminal");
        Is(Root(terminal) != null, true, "and back");

        Yards();
        terminal = Near("Terminal", 0, Coal, 5);
        Player.Instance.Inventory = Slots(60, Enumerable.Range(0, 60).SelectMany(i => new[] { i, Sword, 1 }).ToArray());
        root = Open(terminal);
        Cell(root, Coal).onPointerDown();
        Is(List(terminal.sellingInventory), "0:2001x5", "stays when the bag is full");
        Is(Text(root, "Info"), "No room in your bag", "said");
        Is(Pickup.ground.Count, 0, "and nothing falls");
        var hidden = Near("Terminal", 0, Coal, 5);
        hidden.Window.SetActive(false);
        hidden.Interact(0);
        Is(Root(hidden), null, "in use by someone else, it didn't open");
    }

    static void ManyPages()
    {
        Yards();
        var terminal = Near("Terminal");
        for (var i = 0; i < 30; i++)
        {
            ItemInfoDatabase.Instance.allItemSellInfos[500 + i] = new ItemSellInfo { name = "thing " + i, stackSize = 9 };
            PSS.Database.items[500 + i] = new ItemData { id = 500 + i };
        }
        FarChest(Enumerable.Range(0, 30).SelectMany(i => new[] { i, 500 + i, 1 }).ToArray());
        var root = Open(terminal);
        Is(Text(root, "Page"), "1/2", "two pages");
        Press(root, "Next page");
        Press(root, "Next page");
        Is(Shown(root), "528x1,529x1", "the last");
        Press(root, "Back page");
        Press(root, "Back page");
        Is(Text(root, "Page"), "1/2", "the first");
    }

    static void Stashing()
    {
        Yards();
        var keep = Keeps(Coal);
        var terminal = Near("Terminal");
        var ores = Near("Ores", 0, Coal, 990);
        var there = FarChest(2, Bar, 3);
        var bag = Player.Instance.Inventory = Bag(0, Coal, 4, 10, Coal, 20, 11, Bar, 2, 12, Wood, 9, 13, Sword, 1, 55, Coal, 1);
        FarChest(0, Sword, 1);
        ChestTerminal.Keep.Set(Coal, 5000);
        var root = Open(terminal);
        Press(root, "Stash");
        Is(List(bag), "0:2001x4,12:2003x9,13:3000x1,55:2001x1", "the hotbar, new kinds, tools and clothes stay");
        Is(List(ores.sellingInventory), "0:2001x999,1:2001x11", "the started stack first");
        Is(ores.saves, 1, "and saved");
        Is(List(there), "2:1205x5", "another farm's chest too");
        Is(Told(), "Put in chests: 20 Coal, 2 Gold Bar", "told");
        Press(root, "Stash");
        Is(Text(root, "Info"), "Nothing to put away", "again");

        // The bag has 100 more than to keep, with a portal on another farm that was emptied overnight.
        Yards();
        terminal = Near("Terminal");
        Near("Ores", 0, Coal, keep - 50);
        bag = Player.Instance.Inventory = Bag(10, Coal, 150);
        var portal = Far(PortalId, ZeroFormatterSerializer.Serialize(new PortalData()));
        root = Open(terminal);
        Press(root, "Stash");
        Is(List(portal), "0:2001x100", "what is over goes to the portal");
        Is(List(bag), "", "the rest to the chest");
        Is(Told(), "Put in chests: 50 Coal|Sent to the portal: 100 Coal (200 gold)", "told, with the price");
        Is(Text(root, "Info"), "Sent to the portal: 100 Coal (200 gold)", "in the window too");

        Yards();
        terminal = Near("Terminal");
        bag = Player.Instance.Inventory = Bag(10, Coal, 500);
        ChestTerminal.Keep.Set(Coal, 0);
        root = Open(terminal);
        Press(root, "Stash");
        Is(List(bag), "10:2001x500", "without a portal it stays");
        portal = Far(PortalId, null);
        Press(root, "Stash");
        Is(List(portal), "0:2001x500", "one never opened takes it");
        bag = Player.Instance.Inventory = ItemIcon.PrimaryInventory = Bag(10, Coal, 5);
        var other = Far(PortalId, new byte[] { 9 });
        In(portal).items.Clear();
        for (short i = 0; i < 30; i++) In(portal).items[i] = new InventoryItemData { Item = new NormalItem(Sword), Amount = 1 };
        Press(root, "Stash");
        Is(List(bag), "10:2001x5", "a full portal, and one that can't be read, take nothing");
        Is((int)other.meta[0], 9, "which stays as it is");

        // One around the player comes first.
        var near = new FarmSellingCrate();
        near.Data.chests[0] = new ChestData();
        near.Holds.SetSlots(Slots(30).Items.ToArray());
        Object.scene.Add(near);
        Press(root, "Stash");
        Is(List(near.Holds) + " " + near.saves, "0:2001x5 1", "the portal around the player");
        near.Data.inUse = true;
        bag = Player.Instance.Inventory = ItemIcon.PrimaryInventory = Bag(10, Coal, 5);
        Press(root, "Stash");
        Is(List(bag), "10:2001x5", "not while it is in use");

        near.Data.inUse = false;
        Is(Regrets(), "", "nothing sold is needed");
        bag = Player.Instance.Inventory = ItemIcon.PrimaryInventory = Bag();
        Accepts("Coal please", Coal, 2);
        Is(Regrets(), "2 Coal", "until a quest asks for it");
        bag = Player.Instance.Inventory = ItemIcon.PrimaryInventory = Bag(10, Coal, 5);
        Is(Regrets(), "", "not with enough at hand");
        GameManager.Multiplayer = true;
        Press(root, "Stash");
        Is(List(bag), "10:2001x5", "nothing is sold online");
        GameManager.Multiplayer = false;
    }

    static string Regrets()
    {
        Time.unscaledTime += 6f;
        return string.Join(", ", ChestTerminal.Plugin.Regrets().ToArray());
    }

    static void Accepts(string name, int item, int amount)
    {
        var quest = new QuestAsset { name = name, questType = QuestType.SunHavenNorml };
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = item, amount = amount });
        quest.itemRequirements.Add(need);
        QuestManager.Instance.Add(quest);
        log.Add(name, new Quest { questAsset = quest });
    }

    static void Selling()
    {
        Yards();
        var terminal = Near("Terminal", 0, Bar, 100);
        var ores = Near("Ores", 0, Coal, 900);
        FarChest(0, Coal, 600, 1, Wood, 3);
        var portal = Far(PortalId, null);
        ChestTerminal.Keep.Set(Coal, 300);
        ChestTerminal.Keep.Set(Bar, 40);
        var root = Open(terminal);
        Press(root, "Sell");
        Is(Shown(root), "1205x60,2001x1200", "what is over, by item");
        Is(Text(root, "Go"), "Sell (2,460 gold)", "for how much");
        Cell(root, Bar).onPointerDown();
        Is(Shown(root), "1205x60-,2001x1200", "one that stays");
        Is(Text(root, "Go"), "Sell (2,400 gold)", "less");
        Is(List(portal), "", "nothing sold yet");
        Press(root, "Stash");
        Is(Shown(root), "1205x100,2001x1500,2003x3", "back");
        Press(root, "Sell");
        Cell(root, Bar).onPointerDown();
        Input.right = true;
        Cell(root, Coal).onPointerDown();
        Input.right = false;
        Is(Text(root, "Info"), "Coal: keep 300", "how many to keep");
        Press(root, "More");
        Is(Shown(root), "1205x60-,2001x1195", "the offer follows");
        Input.shift = true;
        Press(root, "Less");
        Input.shift = false;
        Is(ChestTerminal.Keep.Amount(Coal), 255, "by fifty with Shift");
        Press(root, "Sell");
        Is(List(portal), "0:2001x999,1:2001x246", "sold in stacks");
        Is(List(terminal.sellingInventory), "0:1205x100", "but not what was to stay");
        Is(Told(), "Sent to the portal: 1,245 Coal (2,490 gold)", "told");
        Press(root, "Sold");
        Is(Shown(root), "2001x1245", "what went today");
        Cell(root, Coal).onPointerDown();
        Is(Text(root, "Info"), "Coal: 1245 over the 255 to keep", "and why");
        Is(ChestTerminal.Plugin.KeepLine(Coal).EndsWith("<b>Sold today:</b> 1245, over the amount to keep"), true, "on the item too");
        Press(root, "Stash");
        Press(root, "Sell");
        Press(root, "Sell");
        Is(List(portal), "0:2001x999,1:2001x246,2:1205x60", "next time the other");
        Press(root, "Sell");
        Is(Text(root, "Info"), "Nothing over what to keep", "all sold");

        Input.right = true;
        Cell(root, Wood).onPointerDown();
        Press(root, "Never");
        Is(Text(root, "Info"), "Wood: never sell", "never");
        Press(root, "Auto");
        Is(Text(root, "Info").EndsWith(" (auto)"), true, "worked out again");
        Input.right = false;

        // Stash does it too, once switched on.
        Yards();
        terminal = Near("Terminal", 0, Coal, 900);
        portal = Far(PortalId, null);
        ChestTerminal.Keep.Set(Coal, 300);
        root = Open(terminal);
        Press(root, "Stash");
        Is(List(portal), "", "off at first");
        root.Find("Always").GetComponent<Toggle>().isOn = true;
        Press(root, "Stash");
        Is(List(portal), "0:2001x600", "with the switch on");
        ItemMarks.Plugin.wants = null;
        ChestTerminal.Keep.Set(Coal, 0);
        Press(root, "Sell");
        Is(Text(root, "Info"), "Still counting, try again in a moment", "not before the museum's list is known");
        GameSave.Instance.CurrentWorld.Decorations.Clear();
        Press(root, "Sell");
        Is(Text(root, "Info"), "Place a shipping portal on one of your farms", "no portal");
    }

    static void ForGold()
    {
        Yards();
        ItemInfoDatabase.Instance.allItemSellInfos[Bar].sellPrice = 200f;
        var terminal = Near("Terminal", 0, Bar, 60, 1, Coal, 900);
        var portal = Far(PortalId, null);
        ChestTerminal.Keep.Set(Coal, 300);
        ChestTerminal.Keep.Set(Bar, 40);
        var root = Open(terminal);
        Press(root, "Stash");
        Is(List(portal), "", "enough gold");
        GameSave.Coins = 7900;
        Press(root, "Stash");
        Is(List(portal), "0:2001x600,1:1205x5", "the most plentiful first, no more than it takes");
        Press(root, "Stash");
        Is(List(portal), "0:2001x600,1:1205x5", "what the portal will pay counts");
        GameSave.Coins = 0;
        Press(root, "Stash");
        Is(List(portal), "0:2001x600,1:1205x20", "never what is to keep");
        Is(List(terminal.sellingInventory), "0:1205x40,1:2001x300", "that stays");
        plugin.Config.Bind("Stash", "Gold goal", 10000).Value = 0;
        ChestTerminal.Keep.Set(Coal, 0);
        Press(root, "Stash");
        Is(List(portal), "0:2001x600,1:1205x20", "switched off");
        plugin.Config.Bind("Stash", "Gold goal", 10000).Value = 10000;

        Yards();
        ItemInfoDatabase.Instance.allItemSellInfos[Coal] = new ItemSellInfo { name = "Coal", stackSize = 999, orbSellPrice = 7f };
        ItemInfoDatabase.Instance.allItemSellInfos[Bar] = new ItemSellInfo { name = "Gold Bar", stackSize = 999, ticketSellPrice = 2f };
        terminal = Near("Terminal", 0, Coal, 200, 1, Bar, 30);
        portal = Far(PortalId, null);
        ChestTerminal.Keep.Set(Coal, 10);
        ChestTerminal.Keep.Set(Bar, 10);
        GameSave.Coins = 50000;
        GameSave.Orbs = 300;
        GameSave.Tickets = 2000;
        root = Open(terminal);
        Press(root, "Stash");
        Is(List(portal), "0:" + Coal + "x100", "for orbs as well, tickets there are enough of");
        GameSave.Tickets = 0;
        Press(root, "Stash");
        Is(List(portal), "0:" + Coal + "x100,1:" + Bar + "x20", "and for tickets");
        GameSave.Orbs = GameSave.Tickets = 0;

        World();
        const int Wheat = 11000, Log = 2002;
        foreach (var id in new[] { Wheat, Log }) ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = "item", stackSize = 999, sellPrice = 1f };
        int wheat = Keeps(Wheat), log = Keeps(Log);
        plugin.Config.Bind("Stash", "Kept for crafting", 50).Value = 0;
        Is(wheat - Keeps(Wheat) + " " + (log - Keeps(Log)), "10 50", "fewer spare of what soon grows again, not of logs");
        plugin.Config.Bind("Stash", "Kept for crafting", 50).Value = 50;
    }

    static void QuickMoving()
    {
        Yards();
        var terminal = Near("Terminal");
        var bag = Player.Instance.Inventory = Bag(0, Coal, 4, 10, Coal, 3, 11, Wood, 2);
        var ores = Near("Ores", 0, Coal, 1);
        var root = Open(terminal);
        var icon = bag.Items[0].slot.GetComponentsInChildren<ItemIcon>(true)[0];
        icon.Quickmove();
        Is(icon.moved + " " + List(ores.sellingInventory), "0 0:2001x8", "into the chest that holds it");
        icon = bag.Items[11].slot.GetComponentsInChildren<ItemIcon>(true)[0];
        icon.Quickmove();
        Is(icon.moved + " " + List(terminal.sellingInventory) + List(bag), "0 11:2003x2", "never into slots that don't show");
        Is(Text(root, "Info"), "No chest has a place for Wood", "said");
        terminal.SetChestNameAndUpdate("Ores");
        icon.Quickmove();
        Is(icon.moved, 1, "in a chest as in the game");
    }

    static void Storing()
    {
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        known[Ore] = new ItemSellInfo { name = "Copper Ore", stackSize = 999 };
        known[Soup] = new ItemSellInfo { name = "Tomato Soup", stackSize = 999, itemType = ItemType.Food };
        foreach (var id in new[] { Ore, Soup, Coal, Wood, Bar }) ChestTerminal.Keep.Set(id, ChestTerminal.Keep.Never);
        plugin.Config.Bind("Stash", "Food to carry", 20).Value = 0;
        var terminal = Near("Terminal");
        var all = Near("Storage");
        var ores = Near("storage: Ores, Coal\u2063\u2063\u2063");
        Near("Storage room");
        var bag = Player.Instance.Inventory = Bag(9, Wood, 1, 10, Ore, 5, 11, Soup, 6, 12, Wood, 7, 13, Coal, 8, 14, Bar, 9, 15, Sword, 1);
        var food = Far(ChestId, ZeroFormatterSerializer.Serialize(Named("Storage: Food")));
        ChestTerminal.Keep.StayInBag(Bar, true);
        var root = Open(terminal);
        Press(root, "Stash");
        Is(List(ores.sellingInventory), "0:1100x5,1:2001x8", "its kinds, before a storage for all");
        Is(List(food), "0:" + Soup + "x6", "on another farm too");
        Is(List(all.sellingInventory), "0:2003x7", "the rest in the one for all");
        Is(List(bag), "9:2003x1,14:1205x9,15:3000x1", "but the hotbar, tools and what is to stay in the bag");

        Press(root, "Bag");
        Is(Shown(root), "1205x9-", "what the stash looks at, dimmed when it stays");
        Cell(root, Bar).onPointerDown();
        Press(root, "Stash");
        Is(Shown(root).Contains("2001x8"), true, "back to the chests");
        Press(root, "Stash");
        Is(List(bag), "9:2003x1,15:3000x1", "no longer kept");
        Press(root, "Bag");
        Is(Shown(root), "", "nothing left to ask about");
        ChestTerminal.Keep.StayInBag(Coal, true);
        World(true);
        Is(ChestTerminal.Keep.InBag.Contains(Coal) + " " + ChestTerminal.Keep.InBag.Contains(Bar), "True False", "remembered after a restart");
        Is(ChestTerminal.Keep.ByHand(Coal), true, "beside how many to keep");

        Yards();
        terminal = Near("Terminal");
        bag = Player.Instance.Inventory = Bag(10, Wood, 7);
        Near("Storage 2", 0, Sword, 1);
        ChestTerminal.Keep.Set(Wood, ChestTerminal.Keep.Never);
        root = Open(terminal);
        Press(root, "Stash");
        Is(List(bag), "", "a second one");
        Yards();
        terminal = Near("Terminal");
        bag = Player.Instance.Inventory = Bag(10, Wood, 7, 13, Coal, 2);
        Near("Storage", Enumerable.Range(0, 30).SelectMany(i => new[] { i, Sword, 1 }).ToArray());
        root = Open(terminal);
        Press(root, "Stash");
        Is(bag.Items.Where(i => i.amount > 0).Sum(i => i.amount), 9, "a full one takes nothing");
    }

    static void Carrying()
    {
        const int Cake = 3838, Pizza = 3024, Brew = 30110;
        Action world = () =>
        {
            Yards();
            var known = ItemInfoDatabase.Instance.allItemSellInfos;
            known[Cake] = new ItemSellInfo { name = "Cake", stackSize = 999, sellPrice = 1700f, itemType = ItemType.Food };
            known[Pizza] = new ItemSellInfo { name = "Pizza", stackSize = 999, sellPrice = 70f, itemType = ItemType.Food };
            known[Brew] = new ItemSellInfo { name = "Brew", stackSize = 999, sellPrice = 100f, itemType = ItemType.Food };
            foreach (var id in new[] { Cake, Pizza, Brew })
            {
                PSS.Database.items[id] = new ItemData { id = id };
                GameSave.Instance.CurrentSave.characterData.FoodStats[id] = 1;
            }
        };
        world();
        var terminal = Near("Terminal");
        var chest = Near("Food", 0, Pizza, 100, 1, Cake, 50, 2, Brew, 8);
        var carried = Player.Instance.Inventory = Bag(0, Pizza, 5, 10, Cake, 3, 11, Brew, 1);
        var root = Open(terminal);
        Press(root, "Stash");
        Is(carried.Items.Where(i => i.id == Pizza).Sum(i => i.amount), 20, "a stack of the food that gives most for its price, the hotbar's counted");
        Is(carried.Items.Where(i => i.id == Cake).Sum(i => i.amount), 0, "the dear one is put away");
        Is(chest.sellingInventory.Items.Where(i => i.id == Pizza).Sum(i => i.amount), 85, "taken from the chest");
        Is(Line(Pizza).Contains("your bag 20"), true, "said on the item");
        Press(root, "Stash");
        Is(Text(root, "Info"), "Nothing to put away", "once");

        world();
        terminal = Near("Terminal");
        chest = Near("Food", 0, Brew, 8, 1, Pizza, 6, 2, Cake, 50);
        foreach (var slot in chest.sellingInventory.Items.Where(s => s.id == Cake)) slot.amount = 4;
        carried = Player.Instance.Inventory = Bag();
        root = Open(terminal);
        Press(root, "Stash");
        Is(carried.Items.Where(i => i.amount > 0).Sum(i => i.amount), 18, "the best ones together when none is enough");
        // Food that still makes the player stronger, by its own button.
        world();
        GameSave.Instance.CurrentSave.characterData.FoodStats[Cake] = 0;
        GameSave.Instance.CurrentSave.characterData.FoodStats[Pizza] = 5;
        const int Soup = 3025;
        ItemInfoDatabase.Instance.allItemSellInfos[Soup] = new ItemSellInfo { name = "Soup", stackSize = 999, sellPrice = 9000f, itemType = ItemType.Food };
        PSS.Database.items[Soup] = new ItemData { id = Soup };
        terminal = Near("Terminal");
        Near("Food", 0, Soup, 2, 1, Pizza, 100, 2, Cake, 50);
        carried = Player.Instance.Inventory = Bag(10, Cake, 2);
        root = Open(terminal);
        Press(root, "Food");
        Is(carried.Items.Where(i => i.id == Cake).Sum(i => i.amount) + " " + carried.Items.Where(i => i.id == Soup).Sum(i => i.amount) + " " + carried.Items.Where(i => i.id == Pizza).Sum(i => i.amount), "5 2 20", "as many bites as count of each, and the food to carry");
        Press(root, "Stash");
        Is(carried.Items.Where(i => i.id == Cake).Sum(i => i.amount), 5, "the stash leaves them");
        Press(root, "Food");
        Is(Text(root, "Info"), "You carry all there is to eat", "once");

        world();
        plugin.Config.Bind("Stash", "Food to carry", 20).Value = 0;
        terminal = Near("Terminal");
        Near("Food", 0, Pizza, 100);
        carried = Player.Instance.Inventory = Bag(10, Pizza, 5);
        root = Open(terminal);
        Press(root, "Stash");
        Is(List(carried), "", "turned off");
    }

    static void Giving()
    {
        const short Hall = 50;
        const int Case = 700, Tank = 701;
        Yards();
        SceneSettingsManager.Instance.sceneDictionary[Hall] = new SceneSettings { sceneName = "CulturalMuseum" };
        Func<string, int, int, int, int, KeyValuePair<string, int[]>> slot = (progress, one, at, id, count) => new KeyValuePair<string, int[]>(progress, new[] { one, at, id, count });
        ItemMarks.Plugin.slots = null;
        var terminal = Near("Terminal");
        var chest = Near("Ores", 0, Coal, 30, 1, Wood, 4);
        var bag = Player.Instance.Inventory = Bag(0, Bar, 5, 10, Bar, 2, 11, Wood, 3);
        var root = Open(terminal);
        Press(root, "Donate");
        Is(Text(root, "Info"), "Visit the museum first", "not known yet");
        ItemMarks.Plugin.slots = new List<KeyValuePair<string, int[]>> { slot("A", Case, 0, Coal, 10), slot("A", Case, 1, Wood, 6), slot("A", Case, 2, Bar, 3), slot("B", Tank, 0, Coal, 10), slot("B", Tank, 1, Coal, 10) };
        Press(root, "Donate");
        Is(Text(root, "Info"), "Visit the museum first", "never entered");
        var display = new DecorationPositionData { id = Case, meta = ZeroFormatterSerializer.Serialize(Saved(3)) };
        var tank = new DecorationPositionData { id = Tank, meta = ZeroFormatterSerializer.Serialize(Saved(2)) };
        GameSave.Instance.CurrentWorld.Decorations[Hall] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey { X = 1 }, display }, { new DecorationKey { X = 2 }, tank } };
        Press(root, "Donate");
        Is(Shown(root), "2001x20,2003x6", "what fills a slot whole, not the bars");
        Is(List(display), "", "nothing given yet");
        Press(root, "Go");
        Is(List(display) + " " + List(tank), "0:2001x10,1:2003x6 0:2001x10", "all but the last slot of each");
        Is(List(chest.sellingInventory) + " " + List(bag), "0:2001x10 0:1205x5,10:1205x2,11:2003x1", "chests first, then the bag");
        Is(GameSave.Instance.counts["Acomplete"] + " " + GameSave.Instance.counts["Bcomplete"], "2 1", "the curator counts them");
        Is(Told(), "Donated: 20 Coal, 6 Wood. 2 displays need only the last item", "told");
        Press(root, "Donate");
        Is(Text(root, "Info"), "Only last items are left: take them along, below", "the rest is the player's");
        // Bars are all in the bag already, coal has to come from the chest.
        Press(root, "Last");
        Is(Told() + " " + bag.Items.Where(i => i.id == Coal).Sum(i => i.amount), "Packed for you: 10 Coal 10", "the last items come along");
        Press(root, "Stash");
        Is(bag.Items.Where(i => i.id == Coal).Sum(i => i.amount) + " " + bag.Items.Where(i => i.id == Bar).Sum(i => i.amount), "10 7", "and stay when the rest is stashed");
        Press(root, "Last");
        Is(Text(root, "Info"), "You have no display's last item", "nothing more to bring");
        foreach (var had in bag.Items.Where(i => i.id == Coal).ToList()) had.item = new NormalItem(had.id = had.amount = 0);
        bag.NeedToRecalculateAmounts(Coal);
        chest.sellingInventory.Items[0] = Slots(1, 0, Coal, 10).Items[0];
        chest.sellingInventory.NeedToRecalculateAmounts(Coal);

        ZeroFormatterSerializer.loses = true;
        display.meta = ZeroFormatterSerializer.Serialize(Saved(3));
        Press(root, "Donate");
        Press(root, "Go");
        Is(bag.Items.Concat(chest.sellingInventory.Items).Where(i => i.id == Coal).Sum(i => i.amount), 10, "nothing lost when a display can't be written");
        ZeroFormatterSerializer.loses = false;

        Yards();
        SceneSettingsManager.Instance.sceneDictionary[Hall] = new SceneSettings { sceneName = "CulturalMuseum" };
        terminal = Near("Terminal");
        Near("Ores", 0, Coal, 12);
        log.Add("now", new Quest { questAsset = Asks("now", 1) });
        log.questLog["now"].quest.questAsset.itemRequirements[0].items2[0].id = Coal;
        log.questLog["now"].quest.questAsset.itemRequirements[0].items2[0].amount = 5;
        display.meta = ZeroFormatterSerializer.Serialize(Saved(3));
        GameSave.Instance.CurrentWorld.Decorations[Hall] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey { X = 1 }, display } };
        root = Open(terminal);
        Press(root, "Donate");
        Is(Text(root, "Info"), "Nothing the museum still needs", "what an accepted quest asks stays");
    }

    static void Dishes()
    {
        const int Tomato = 11003, Water = 11001, Stove = 10683;
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        known[Soup] = new ItemSellInfo { name = "Tomato Soup", stackSize = 999, sellPrice = 9f };
        known[Tomato] = new ItemSellInfo { name = "Tomato", stackSize = 999, sellPrice = 900f };
        known[Water] = new ItemSellInfo { name = "Potato", stackSize = 999, sellPrice = 900f };
        foreach (var id in new[] { Soup, Tomato, Water }) PSS.Database.items[id] = new ItemData { id = id };
        var terminal = Near("Terminal");
        var chest = Near("Crops", 0, Tomato, 5, 1, Water, 5);
        var before = Keeps(Tomato);
        GameSave.Instance.CurrentWorld.Decorations[Yard] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey { X = 900 }, new DecorationPositionData { id = Stove } } };
        Is(Keeps(Tomato) > before, true, "held for a dish not eaten yet");
        Is(ChestTerminal.Plugin.DishLine(Tomato) != null && ChestTerminal.Plugin.DishLine(Bar) == null, true, "and for its seed");
        Is(Line(Tomato).Contains("<b>Makes</b> ") && Line(Tomato).EndsWith(", not eaten yet"), true, "said on the item");
        var stove = new CraftingTable { id = Stove };
        var recipe = new Recipe { name = "Recipe 3019 - Tomato Soup", output2 = new SerializedItemDataNamedAmount { id = Soup, amount = 1, name = "Tomato Soup" } };
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = Tomato, amount = 1, name = "" });
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = Water, amount = 1, name = "" });
        stove.Knows(new List<Recipe> { recipe });
        Object.scene.Add(stove);
        var root = Open(terminal);
        Press(root, "Craft");
        Is(Shown(root), "3019x1", "one, whatever it sells for");
        Is(ItemMarks.Plugin.hearts.Contains(Cell(root, Soup).transform), true, "with a heart");
        Press(root, "Go");
        Is(stove.Data.items.Count, 1, "made");
        Press(root, "Craft");
        Is(Text(root, "Info"), "Nothing new to eat or worth more crafted", "not again while it cooks");
        stove.Data.items.Clear();
        GameSave.Instance.CurrentSave.characterData.FoodStats[Soup] = 1;
        Press(root, "Craft");
        Is(Text(root, "Info"), "Nothing new to eat or worth more crafted", "once eaten, not from what is kept");
        ChestTerminal.Keep.Set(Tomato, 2);
        ChestTerminal.Keep.Set(Water, 1);
        Press(root, "Craft");
        Is(Shown(root), "3019x2", "more of it from what is over");
        Is(Worth(), "2 Tomato Soup: Eating more of it still makes you stronger", "for idle stations too");
        GameSave.Instance.CurrentSave.characterData.FoodStats[Soup] = 4;
        Is(Worth(), "1 Tomato Soup: Eating more of it still makes you stronger", "no more than worth eating");
        GameSave.Instance.CurrentSave.characterData.FoodStats[Soup] = 5;
        Is(Worth(), "", "five is enough");
    }

    static string Worth()
    {
        Time.unscaledTime += 6f;
        return string.Join("|", ChestTerminal.Plugin.WorthMaking().Select(i => i[1] + " " + i[0].Substring(i[0].IndexOf(" - ") + 3) + ": " + i[2]).ToArray());
    }

    static void WorthMaking()
    {
        const int Smelt = 10690, CopperOre = 1100, CopperBar = 1200, Fuel = 2002;
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        foreach (var item in new Dictionary<int, string> { { CopperOre, "Copper Ore" }, { CopperBar, "Copper Bar" }, { Fuel, "Wood Log" } }) known[item.Key] = new ItemSellInfo { name = item.Value, stackSize = 999, sellPrice = item.Key == CopperBar ? 1f : 5f };
        foreach (var id in known.Keys) PSS.Database.items[id] = new ItemData { id = id };
        Stands(Smelt);
        Is(Worth(), "", "nothing to make it from");
        // Real coal, which wood burns to.
        ChestTerminal.Keep.Set(1106, 0);
        ChestTerminal.Keep.Set(CopperBar, 12);
        ChestTerminal.Keep.Set(CopperOre, 10);
        ChestTerminal.Keep.Set(Fuel, 0);
        Near("Ores", 0, CopperOre, 28, 1, Fuel, 60, 2, CopperBar, 4);
        Is(Worth(), "6 Copper Bar: You have 4 of the 12 to keep", "from what is over only");
        Near("More", 0, CopperOre, 872);
        Is(Worth(), "8 Copper Bar: You have 4 of the 12 to keep", "no more than is missing");
        ItemMarks.Plugin.wants = null;
        Is(Worth(), "", "not while the museum's list is unknown");
        ItemMarks.Plugin.wants = new Dictionary<int, int>();
        ItemMarks.Plugin.wants[CopperBar] = 10;
        Is(Worth().StartsWith("6 Copper Bar: The museum still asks for it"), true, "for the museum: " + Worth());
        ItemMarks.Plugin.wants.Clear();
        Accepts("bars", CopperBar, 20);
        Is(Worth(), "20 Copper Bar: Your quests ask for it", "for a quest first, with the four it takes from what is still to craft");
        log.questLog.Clear();
        ChestTerminal.Keep.Set(CopperBar, 0);
        known[CopperBar].sellPrice = 30f;
        Is(Worth().StartsWith("60 Copper Bar: Sells for ") && Worth().EndsWith("% more than what goes in"), true, "or to sell: " + Worth());
    }

    static void Keys()
    {
        const int Anvil = 9352, Bar = 1201, Key = 1252;
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        foreach (var item in new Dictionary<int, string> { { Bar, "Iron Bar" }, { Key, "Iron Key" } }) known[item.Key] = new ItemSellInfo { name = item.Value, stackSize = 999, sellPrice = 5f };
        foreach (var id in known.Keys) PSS.Database.items[id] = new ItemData { id = id };
        Stands(Anvil);
        Near("Bars", 0, Bar, 900);
        var chests = new[] { 6, 7, 9, 10, 11, 13 };
        foreach (var chest in chests) GameSave.Instance.progress.Add("RecurringChest" + chest);
        Is(Worth().Contains("Iron Key: Opens 11 more mine floors and 1 locked chest, you have 0"), true, "some to have at hand: " + Worth());
        Player.Instance.Inventory.held[Key] = 12;
        Is(Worth().Contains("Iron Key"), false, "no more than will ever be used");
        Player.Instance.Inventory.held.Remove(Key);
        // Adamant, for Nel'Vari: every gate and chest it opens is open.
        for (var floor = 21; floor <= 30; floor++) GameSave.Instance.world.Add("minesUnlock" + floor);
        GameSave.Instance.world.Add("minesUnlock30A");
        foreach (var chest in new[] { 16, 18, 19, 20, 21, 22 }) GameSave.Instance.progress.Add("RecurringChest" + chest);
        known[1202] = new ItemSellInfo { name = "Adamant Bar", stackSize = 999, sellPrice = 5f };
        known[1253] = new ItemSellInfo { name = "Adamant Key", stackSize = 999, sellPrice = 5f };
        foreach (var id in new[] { 1202, 1253 }) PSS.Database.items[id] = new ItemData { id = id };
        Near("More bars", 0, 1202, 900);
        GameSave.Instance.progress.Add("MiningLevel10");
        Player.Instance.Inventory.held[1253] = 1;
        Is(Worth().Contains("2 Adamant Key: For trips into the Nel'Vari mines, you have 1"), true, "three at hand for trips: " + Worth());
        Player.Instance.Inventory.held.Remove(1253);
    }

    static CurrencySource Paid(int gold, int item, int amount, GoldType coin = GoldType.Gold, MoneySource from = MoneySource.ShippingPortal)
    {
        return new CurrencySource { goldType = coin, currencyAmount = gold, item = item, itemInStack = amount, source = from };
    }

    static void Night(int day, params CurrencySource[] paid)
    {
        DayCycle.Day = day;
        NotificationStack.Instance.shown.Clear();
        GameSave.Instance.CurrentWorld.currencySources = paid.ToList();
        new EndOfDayScreen().ResetCurrencySources();
    }

    static string Shows { get { return string.Join("|", NotificationStack.Instance.shown.ToArray()); } }
    static string Earned { get { var report = ChestTerminal.Plugin.Earnings(); return report == null ? "" : string.Join("|", report); } }

    static void Earning()
    {
        Yards();
        GameSave.Coins = 7000;
        Is(Earned, "", "nothing yet");
        Night(5);
        Is(Shows + Earned, "", "nor after a day without");
        Night(6, Paid(1000, Coal, 500), Paid(200, Coal, 100), Paid(900, Bar, 3), Paid(50, 60101, 1, GoldType.Gold, MoneySource.Exploration), Paid(12, Wood, 1, GoldType.Orbs));
        Is(Shows, "Yesterday: 2,150 gold, 12 orbs, most from Coal (1,200)|To your goals: 3,000 gold, 1,000 tickets, 1,000 orbs to go.", "told in the morning");
        GameSave.Orbs = GameSave.Tickets = 1000;
        Is(GameSave.Instance.CurrentWorld.currencySources.Count, 0, "and the game goes on");
        GameSave.Coins = 12000;
        Night(7, Paid(5000, Bar, 9));
        Is(Shows, "Yesterday: 5,000 gold, most from Gold Bar (5,000)|Your money goals are met.", "the goal met");
        const string Week = "Yesterday: 5,000 gold|Last 7 days: 7,150 gold, 12 orbs, most from Gold Bar (5,900), Coal (1,200). Your money goals are met.";
        Is(Earned, Week, "the week");
        var save = GameSave.Instance;
        World(true);
        ItemInfoDatabase.Instance.allItemSellInfos[Bar].name = "Gold Bar";
        ItemInfoDatabase.Instance.allItemSellInfos[Coal] = new ItemSellInfo { name = "Coal" };
        GameSave.Coins = 12000;
        Is(Earned, Week, "kept beside the save");
        Night(7, Paid(100, Coal, 50));
        Is(Earned.StartsWith("Yesterday: 100 gold|Last 7 days: 2,250 gold"), true, "a day played again counts once");
        Night(13, Paid(40, Coal, 20));
        Is(Earned.StartsWith("Yesterday: 40 gold|Last 7 days: 140 gold"), true, "a week later the first is gone");
        DayCycle.Day = 14;
        Is(Earned.StartsWith("Last sales: 40 gold|"), true, "a day without sales");
        plugin.Config.Bind("Money", "Report each morning", true).Value = false;
        Night(14, Paid(40, Coal, 20));
        Is(Shows, "", "switched off");
        DayCycle.Day = 1;
    }

    // A farm late in the game: everything lies in chests, and every kitchen stands.
    static void Speed()
    {
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        var lines = File.ReadAllLines(Path.Combine(Directory.GetCurrentDirectory(), "recipes.txt")).Select(l => l.Split('\t')).ToList();
        foreach (var id in lines.Where(l => l[0] == "loose" || l[0] == "kind").SelectMany(l => l[l.Length - 1].Split(',')).Select(int.Parse)) known[id] = new ItemSellInfo { name = "item", stackSize = 999, sellPrice = 1 + id % 90 };
        var loose = lines.First(l => l[0] == "loose")[1].Split(',').Select(int.Parse).ToList();
        for (var chest = 0; chest < 20; chest++) Near("chest", Enumerable.Range(0, 30).SelectMany(i => new[] { i, loose[(chest * 30 + i) % loose.Count], 30 }).ToArray());
        for (var chest = 0; chest < 20; chest++) FarChest(Enumerable.Range(0, 30).SelectMany(i => new[] { i, loose[(chest * 30 + 500 + i) % loose.Count], 30 }).ToArray());
        ushort at = 0;
        GameSave.Instance.CurrentWorld.Decorations[Yard] = lines.Where(l => l[0] == "station").Select(l => int.Parse(l[1])).ToDictionary(id => new DecorationKey { X = at++ }, id => new DecorationPositionData { id = id });
        ChestTerminal.Plugin.Overstocked();
        Time.unscaledTime += 6f;
        UIHandler.InventoryOpen = false;
        Object.searches = 0;
        ChestTerminal.Plugin.Overstocked();
        Is(Object.searches, 0, "nothing is counted with no window open");
        UIHandler.InventoryOpen = true;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        ChestTerminal.Plugin.Overstocked();
        Console.WriteLine("counting took " + watch.ElapsedMilliseconds + " ms and " + Object.searches + " searches");
        Is(Object.searches < 5, true, "counting looks through the scene a few times, not once per dish: " + Object.searches);
    }

    // Alchemy makes bars from stone for mana, which no price shows.
    static void NoMana()
    {
        const int Copper = 1200, Stone = 2001, Alchemy = 10537;
        Yards();
        foreach (var id in new[] { Copper, Stone })
        {
            ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = "item", stackSize = 999, sellPrice = id == Copper ? 1000f : 1f };
            PSS.Database.items[id] = new ItemData { id = id };
        }
        GameSave.Instance.CurrentWorld.Decorations[Yard] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey { X = 900 }, new DecorationPositionData { id = Alchemy } } };
        var terminal = Near("Terminal");
        Near("Stone", 0, Stone, 900);
        // Placed this moment, the game hasn't filled it.
        Object.scene.Add(new Chest { sellingInventory = new Inventory().Fresh() });
        var root = Open(terminal);
        Press(root, "Craft");
        Is(Text(root, "Info"), "Nothing new to eat or worth more crafted", "nothing that costs mana, and an empty new chest breaks nothing");
        Is(NotificationStack.Instance.shown.Any(s => s.Contains("is off")), false, "still on");
    }

    static void Kinds()
    {
        Yards();
        Is(ChestTerminal.Plugin.KindLine(Ore), "Ores", "ore");
        Is(ChestTerminal.Plugin.KindLine(Soup), "Food", "soup");
        Is(ChestTerminal.Plugin.KindLine(13201), "Supplies", "animal food is no food");
        Is(ChestTerminal.Plugin.KindLine(Table), "Crafting tables", "a table to work at");
        Is(ChestTerminal.Plugin.KindLine(10716), "Crafting tables", "a loom");
        Is(ChestTerminal.Plugin.KindLine(800), "Furniture", "what only stands there");
        Is(ChestTerminal.Plugin.KindLine(Sword), "Tools", "the scythe is no weapon");
        Is(ChestTerminal.Plugin.KindLine(4000), "Weapons", "a sword");
        Is(ChestTerminal.Plugin.KindLine(22000), "Cosmetics", "clothes that only look good");
        Is(ChestTerminal.Plugin.KindLine(5000), "Armor", "clothes that protect");
        Is(ChestTerminal.Plugin.KindLine(21000), "Quest items", "a quest item");
        foreach (var one in new Dictionary<int, string> { { 2226, "Records" }, { 13100, "Pets" }, { 13051, "Barn animals" }, { 227, "Mounts" }, { 305, "Spells" }, { 6500, "Books" }, { 1250, "Keys" }, { 18013, "Currency" }, { 18006, "Gift boxes" }, { 11201, "Permits" }, { 11300, "Recipes" }, { 4256, "Furniture" } })
            Is(ChestTerminal.Plugin.KindLine(one.Key), one.Value, "item " + one.Key);
    }

    static ChestData Named(string name)
    {
        var data = Saved(30);
        data.name = name;
        return data;
    }

    const int Ore = 1100, Log = 2002, Copper = 1200, FurnaceId = 10690, Soup = 3019;

    static CraftingTable Smelter(int ore, int logs, out Chest terminal, out Chest chest)
    {
        Yards();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        known[Ore] = new ItemSellInfo { name = "Copper Ore", stackSize = 999, sellPrice = 10f };
        known[Log] = new ItemSellInfo { name = "Log", stackSize = 999, sellPrice = 3f };
        known[Copper] = new ItemSellInfo { name = "Copper Bar", stackSize = 999, sellPrice = 45f };
        foreach (var id in new[] { Ore, Log, Copper }) PSS.Database.items[id] = new ItemData { id = id };
        foreach (var id in new[] { Ore, Log, Copper }) ChestTerminal.Keep.Set(id, 0);
        ChestTerminal.Keep.Set(Ore, 10);
        terminal = Near("Terminal");
        chest = Near("Ores", 0, Ore, ore, 1, Log, logs);
        foreach (var slot in chest.sellingInventory.Items.Where(s => s.amount == 0)) slot.item = new NormalItem(0);
        GameSave.Instance.CurrentWorld.Decorations[Yard] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey { X = 900 }, new DecorationPositionData { id = FurnaceId } } };
        var furnace = new CraftingTable { id = FurnaceId };
        var recipe = new Recipe { name = "Recipe 1200 - Copper Bar", output2 = new SerializedItemDataNamedAmount { id = Copper, amount = 1, name = "Copper Bar" } };
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = Ore, amount = 3, name = "" });
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = Log, amount = 1, name = "" });
        furnace.Knows(new List<Recipe> { recipe });
        Object.scene.Add(furnace);
        return furnace;
    }

    static void CraftingOverstock()
    {
        Chest terminal, chest;
        var furnace = Smelter(41, 100, out terminal, out chest);
        Is(Line(Ore), "<b>Keep:</b> 10 (set by you), <color=#92FF86>31 to spare</color>\n<b>Worth more as</b> Copper Bar (+36%)", "said on the item");
        Is(ChestTerminal.Plugin.Overstocked().OrderBy(i => i).First() + " " + ChestTerminal.Plugin.Overstocked().Count, Ore + " 2", "one ore and the logs too many are for sale");
        var portal = Far(PortalId, null);
        var root = Open(terminal);
        Press(root, "Sell");
        Is(Shown(root), "1100x1,2002x90", "what no bar can take");
        Press(root, "Stash");
        Press(root, "Craft");
        Is(Shown(root), "1200x10", "what it would become");
        Is(furnace.Data.items.Count, 0, "nothing made yet");
        Press(root, "Go");
        Is(furnace.Data.items.Count, 10, "made at the station around the player");
        Is(ChestTerminal.Keep.Owned(Ore) + " " + ChestTerminal.Keep.Owned(Log), "11 90", "never what is to keep");
        Is(Told(), "Crafting: 10 Copper Bar", "told");
        Press(root, "Craft");
        Is(Text(root, "Info"), "Nothing new to eat or worth more crafted", "done");

        furnace = Smelter(41, 100, out terminal, out chest);
        root = Open(terminal);
        Press(root, "Craft");
        Cell(root, Copper).onPointerDown();
        Press(root, "Go");
        Is(furnace.Data.items.Count, 0, "one clicked away");
        Object.scene.Remove(furnace);
        Press(root, "Craft");
        Is(Text(root, "Info"), "Not here, but at: Furnace", "a station on another farm");
        GameSave.Instance.CurrentWorld.Decorations[Yard].Clear();
        Press(root, "Craft");
        Is(Text(root, "Info"), "Nothing new to eat or worth more crafted", "no station at all");
        Is(Line(Ore).Contains("Worth"), false, "so it may be sold");

        furnace = Smelter(41, 100, out terminal, out chest);
        ItemInfoDatabase.Instance.allItemSellInfos[Copper].sellPrice = 33f;
        Is(Line(Ore).Contains("Worth"), false, "worth no more");
        ItemInfoDatabase.Instance.allItemSellInfos[Copper].sellPrice = 0f;
        ItemInfoDatabase.Instance.allItemSellInfos[Copper].orbSellPrice = 99f;
        Is(Line(Ore).Contains("Worth"), false, "other money isn't compared");

        furnace = Smelter(41, 100, out terminal, out chest);
        root = Open(terminal);
        ChestManager.inventories.Clear();
        Press(root, "Craft");
        Press(root, "Go");
        Is(furnace.Data.items.Count, 0, "chests the station can't reach");
        Is(Text(root, "Info").StartsWith("Nothing crafted"), true, "said");
    }

    static Dictionary<int, int> Count(FarmSellingCrate portal)
    {
        var all = goods.ToDictionary(g => g, g => 0);
        foreach (var inventory in Object.FindObjectsOfType<Chest>().Select(c => c.sellingInventory).Concat(new[] { Player.Instance.Inventory }).Concat(portal == null ? new Inventory[0] : new[] { portal.Holds }))
            foreach (var slot in inventory.Items.Where(s => s.amount > 0)) all[slot.item.ID()] += slot.amount;
        foreach (var slot in far.SelectMany(f => In(f).items.Values).Where(s => s.Amount > 0)) all[slot.Item.ID()] += slot.Amount;
        foreach (var dropped in Pickup.ground.Select(g => g.Split('x').Select(int.Parse).ToArray())) all[dropped[0]] += dropped[1];
        return all;
    }

    static string Line(Dictionary<int, int> all) { return string.Join(",", all.OrderBy(a => a.Key).Select(a => a.Key + "x" + a.Value).ToArray()); }

    // Whatever is pressed and whatever breaks, nothing is lost and nothing doubles.
    static void NothingLost()
    {
        var broke = 0;
        var given = 0;
        for (var seed = 0; seed < 400; seed++)
        {
            Yards();
            var dice = new Random(seed);
            Func<int, int, int[]> some = (from, to) => Enumerable.Range(from, to - from).Where(i => dice.Next(3) > 0).SelectMany(i =>
            {
                var id = goods[dice.Next(goods.Length)];
                return new[] { i, id, id == Sword ? 1 : dice.Next(1, 1000) };
            }).ToArray();
            Player.Instance.Inventory = Bag(some(0, dice.Next(20, 51)));
            var terminal = Near("Terminal", some(0, dice.Next(31)));
            Near("one", some(0, dice.Next(31)));
            Near(dice.Next(2) == 0 ? "two" : "Storage", some(0, 3));
            for (var i = dice.Next(4); i > 0; i--) FarChest(some(0, dice.Next(31)));
            if (dice.Next(2) == 0) Far(ChestId, ZeroFormatterSerializer.Serialize(Named("Storage: Coal")));
            if (dice.Next(3) > 0) Far(PortalId, dice.Next(2) == 0 ? null : ZeroFormatterSerializer.Serialize(new PortalData()));
            var hall = new DecorationPositionData { id = 700, meta = ZeroFormatterSerializer.Serialize(Saved(4)) };
            far.Add(hall);
            GameSave.Instance.CurrentWorld.Decorations[50] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey(), hall } };
            ItemMarks.Plugin.slots = Enumerable.Range(0, 4).Select(i => new KeyValuePair<string, int[]>("A", new[] { 700, i, goods[dice.Next(goods.Length)], dice.Next(1, 40) })).ToList();
            FarmSellingCrate portal = null;
            if (dice.Next(3) == 0)
            {
                portal = new FarmSellingCrate();
                portal.Data.chests[0] = new ChestData();
                portal.Holds.SetSlots(Slots(30, some(0, 30)).Items.ToArray());
                Object.scene.Add(portal);
            }
            foreach (var id in goods) ChestTerminal.Keep.Set(id, dice.Next(3000));
            var root = Open(terminal);
            var before = Line(Count(portal));
            for (var step = 0; step < 12; step++)
            {
                if (dice.Next(12) == 0) ZeroFormatterSerializer.loses = true;
                if (dice.Next(20) == 0) Object.FindObjectsOfType<Chest>()[dice.Next(3)].breaksSaving = true;
                var what = dice.Next(7);
                if (what < 2) Press(root, "Stash");
                else if (what == 2) Press(root, "Sell");
                else if (what == 3) root.Find("Always").GetComponent<Toggle>().isOn = dice.Next(2) == 0;
                else if (what == 6)
                {
                    Press(root, "Donate");
                    Press(root, "Go");
                    given += List(hall) == "" ? 0 : 1;
                }
                else Cells(root)[dice.Next(4)].onPointerDown();
                var now = Line(Count(portal));
                if (now == before) continue;
                Is(now, before, "seed " + seed + " step " + step);
                return;
            }
            if (!Told().Contains("the terminal is off")) continue;
            broke++;
            if (!Own(terminal)) Is(false, true, "a broken terminal is a chest again, seed " + seed);
        }
        Is(given > 50, true, "the museum got some: " + given);
        Is(broke > 50 && broke < 350, true, "some broke and some didn't: " + broke);
    }

    static int Main()
    {
        Keeping();
        Overstock();
        Planning();
        Boxes();
        Begun();
        Leaving();
        Breaking();
        Browsing();
        ManyPages();
        Stashing();
        Selling();
        QuickMoving();
        Storing();
        CraftingOverstock();
        ForGold();
        Carrying();
        Giving();
        Dishes();
        Kinds();
        NoMana();
        WorthMaking();
        Keys();
        Earning();
        Speed();
        NothingLost();
        return Done();
    }
}
