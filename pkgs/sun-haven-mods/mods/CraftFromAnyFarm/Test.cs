using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using ZeroFormatter;
using static Testing;

static class Test
{
    const int ChestId = 10110, FeederId = 10999, Iron = 1201, Wood = 2003;
    const short House = 5, Yard = 2, Rooftop = 112, Town = 40, NelFarm = 199;
    static CraftFromAnyFarm.Plugin plugin;
    static CraftingTable table;
    static ushort spot;

    static void World(string settings = "")
    {
        plugin = Launch<CraftFromAnyFarm.Plugin>(CraftFromAnyFarm.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        GameManager.Multiplayer = false;
        ZeroFormatterSerializer.loses = false;
        ChestManager.inventories.Clear();
        GameSave.Instance = new GameSave { CurrentWorld = new WorldData() };
        var scenes = SceneSettingsManager.Instance = new SceneSettingsManager();
        scenes.sceneDictionary[House] = new SceneSettings { sceneName = "Tier1House0" };
        scenes.sceneDictionary[Yard] = new SceneSettings { sceneName = "2playerfarm" };
        scenes.sceneDictionary[Rooftop] = new SceneSettings { sceneName = "WithergateRooftopFarm" };
        scenes.sceneDictionary[NelFarm] = new SceneSettings { sceneName = "NelvariFarm" };
        scenes.sceneDictionary[Town] = new SceneSettings { sceneName = "NorthTownCenter" };
        ScenePortalManager.ActiveSceneIndex = Yard;
        table = new CraftingTable();
        PSS.Database.items[10684] = new ItemData { useItem = new Placeable { _decoration = table } };
    }

    static DecorationPositionData Put(short scene, int furniture, string name, params int[] items)
    {
        var data = new ChestData { name = name, color = 3 };
        for (short i = 0; i < items.Length; i += 2) data.items[(short)(i / 2)] = new InventoryItemData { Item = new NormalItem(items[i]), Amount = items[i + 1] };
        data.items[30] = new InventoryItemData { Item = new NormalItem(0), Amount = 0 };
        var place = new DecorationPositionData { id = furniture, meta = ZeroFormatterSerializer.Serialize(data) };
        var world = GameSave.Instance.CurrentWorld.Decorations;
        if (!world.ContainsKey(scene)) world[scene] = new Dictionary<DecorationKey, DecorationPositionData>();
        world[scene][new DecorationKey { X = spot++ }] = place;
        return place;
    }

    static ChestData In(DecorationPositionData place) { return (ChestData)ZeroFormatterSerializer.written[place.meta]; }
    static string Slots(DecorationPositionData place) { return string.Join(",", In(place).items.OrderBy(i => i.Key).Select(i => i.Value.Item.ID() + "x" + i.Value.Amount).ToArray()); }
    static int Has(int id) { return table.allInventories.Sum(i => i.GetAmount(id)); }

    static Recipe Needs(int id, int amount)
    {
        var recipe = new Recipe();
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = id, amount = amount, name = "" });
        return recipe;
    }

    static Toggle Switch(Transform parent, string farm)
    {
        var t = parent.Find("CraftFromAnyFarm " + farm);
        return t && t.gameObject.activeSelf ? t.GetComponent<Toggle>() : null;
    }

    static Transform Note { get { return table.Ui.sortUseNearbyChests.transform.parent; } }

    static void Crafting()
    {
        World();
        Player.Instance.Inventory.held[Iron] = 2;
        var house = Put(House, ChestId, "Ores", Iron, 5, Wood, 9);
        var roof = Put(Rooftop, ChestId, "", Iron, 4, Iron, 6);
        Put(Yard, ChestId, "here", Iron, 100);
        Put(Town, ChestId, "not a farm", Iron, 100);
        Put(House, FeederId, "", Iron, 100);
        Put(Rooftop, ChestId, "kept out\u2063\u2063\u2063", Iron, 100);
        table.Open();
        Is(Has(Iron), 17, "the bag, the house and the rooftop, nothing live, foreign or kept out");
        table.Craft(Needs(Iron, 9));
        Is(table.crafted, 1, "made");
        Is(Player.Instance.Inventory.held[Iron], 0, "the bag first");
        Is(Slots(house), "0x0,2003x9,0x0", "then the first farm");
        Is(Slots(roof), "1201x2,1201x6,0x0", "then only what is missing");
        Is(In(house).name + In(house).color, "Ores3", "name and colour stay");
        Is(Has(Iron), 8, "counted anew");
        table.Craft(Needs(Iron, 9));
        Is(table.crafted, 1, "not enough left");
        Is(Slots(roof), "1201x2,1201x6,0x0", "so nothing is taken");

        ScenePortalManager.ActiveSceneIndex = Rooftop;
        table.Open();
        Is(Has(Iron), 100, "standing there, its saved chests don't count twice");
        ScenePortalManager.ActiveSceneIndex = -1;
        table.Open();
        Is(Has(Iron), 0, "between areas nothing is far");
        ScenePortalManager.ActiveSceneIndex = Yard;
        GameManager.Multiplayer = true;
        table.Open();
        Is(Has(Iron), 0, "off online");
        Is(Switch(Note, "Withergate"), null, "with its switches");
    }

    static void Switching()
    {
        World();
        Put(House, ChestId, "", Iron, 5);
        Put(Rooftop, ChestId, "", Iron, 4);
        table.Open();
        Is(Switch(Note, "Nel'Vari"), null, "no farm shows before it has a chest");
        Is(Switch(Note, "Sun Haven").isOn && Switch(Note, "Withergate").isOn, true, "on from the start");
        Near(Switch(Note, "Withergate").GetComponent<RectTransform>().anchoredPosition.y, -101f, "in the note's next free line");
        Switch(Note, "Withergate").isOn = false;
        Is(Has(Iron), 5, "without that farm");
        Is(table.fills, 1, "the recipes catch up");

        var chest = new Chest();
        chest.Interact(0);
        Is(Switch(chest.Window.transform, "Withergate").isOn, false, "a chest's window shows the same");
        Switch(chest.Window.transform, "Withergate").isOn = true;
        table.Open();
        Is(Switch(Note, "Withergate").isOn, true, "and changes it");
        Is(Has(Iron), 9, "for every table");
        Is(Note.GetComponentsInChildren<Toggle>(true).Count(t => t.gameObject.name.Contains("Withergate")), 1, "one switch each");
        var hopper = new Hopper();
        hopper.Interact(0);
        Is(Switch(hopper.Window.transform, "Withergate"), null, "not in a hopper's window");
        World("[Crafting]\nWithergate chests = false\n");
        Put(Rooftop, ChestId, "", Iron, 4);
        table.Open();
        Is(Has(Iron), 0, "remembered");
    }

    static void Breaking()
    {
        World();
        var house = Put(House, ChestId, "", Iron, 5);
        Put(NelFarm, ChestId, "", Iron, 1).meta = new byte[] { 9 };
        table.Open();
        Is(Has(Iron), 5, "a chest that can't be read is passed over");
        var before = house.meta;
        ZeroFormatterSerializer.loses = true;
        table.Craft(Needs(Iron, 3));
        Is(ReferenceEquals(house.meta, before), true, "a chest that wouldn't read back is left as it was");
        Is(Has(Iron), 0, "and the whole mod stops");
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown[0], "Craft From Any Farm: crafting from other farms is off, the game changed", "told");
        Player.Instance.Inventory.held[Iron] = 3;
        Is(table.CanCraft(Needs(Iron, 3), 1), true, "tables go on");
    }

    static int Main()
    {
        Crafting();
        Switching();
        Breaking();
        return Done();
    }
}
