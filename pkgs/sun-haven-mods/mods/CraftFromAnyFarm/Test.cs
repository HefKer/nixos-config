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
        ChestManager.associatedChests.Clear();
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
        var fills = table.fills;
        Switch(Note, "Withergate").isOn = false;
        Is(Has(Iron), 5, "without that farm");
        Is(table.fills, fills + 1, "the recipes catch up");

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

    static Inventory Live(string name, int id, int amount)
    {
        var chest = new Chest { sellingInventory = new Inventory() };
        chest.Title(name);
        chest.sellingInventory.held[id] = amount;
        ChestManager.inventories.Add(chest.sellingInventory);
        ChestManager.associatedChests[chest.sellingInventory] = chest;
        return chest.sellingInventory;
    }

    static RepairSign Bench(int wood)
    {
        var sign = new RepairSign();
        sign.Set("Bench", 0, "", new ItemInfo { item = new ItemData { id = Wood }, amount = wood });
        DialogueController.Instance = new DialogueController();
        sign.Interact(0);
        return sign;
    }

    static bool Offered { get { return DialogueController.Instance.shown.responses[1].enabled; } }
    static Inventory Bag { get { return Player.Instance.Inventory; } }

    static void Repairing()
    {
        World();
        Bag.held[Wood] = 3;
        var near = Live("", Wood, 4);
        var kept = Live("mine\u2063\u2063\u2063", Wood, 50);
        var house = Put(House, ChestId, "", Wood, 20);
        var sign = Bench(28);
        Is(Offered, false, "one short");
        Is(Bag.GetAmount(Wood), 3, "the bag itself counts no more than before");
        sign = Bench(20);
        Is(Offered, true, "the bag, the chest near and the farm have enough");
        DialogueController.Instance.Pick(1);
        Is(sign.repaired + " " + sign.ended, "1 1", "repaired");
        Is(Bag.held[Wood] + "," + near.held[Wood] + "," + Slots(house), "0,0,2003x7,0x0", "the bag first, then near, then far, exactly");
        Is(kept.held[Wood], 50, "a chest kept out stays full");
        Bag.held[Wood] = 9;
        Bench(5);
        DialogueController.Instance.Pick(1);
        Is(Bag.held[Wood] + "," + Slots(house), "4,2003x7,0x0", "nothing from chests while the bag has it");
        Is(CraftFromAnyFarm.Plugin.Reach(Wood), 11, "what Track Anything is told");
        Live("", Wood, 1).Fresh().held.Clear();
        Is(CraftFromAnyFarm.Plugin.Reach(Wood), 11, "a chest that is still loading counts for nothing");

        World("[Repairs and shops]\nTake from chests = false\n");
        Put(House, ChestId, "", Wood, 20);
        Bench(20);
        Is(Offered, false, "turned off");
        Is(CraftFromAnyFarm.Plugin.Reach(Wood), 0, "and told so");
        World("[Crafting]\nSun Haven chests = false\n");
        Put(House, ChestId, "", Wood, 20);
        Bench(20);
        Is(Offered, false, "a farm switched off");
        World();
        GameManager.Multiplayer = true;
        Put(House, ChestId, "", Wood, 20);
        near = Live("", Wood, 4);
        Bench(5);
        Is(Offered, false, "no far chests online");
        Bench(4);
        DialogueController.Instance.Pick(1);
        Is(near.held[Wood] + "," + ChestManager.associatedChests[near].saves, "0,1", "a near one tells the others");
    }

    static void Shopping()
    {
        const int Token = 18013;
        World();
        Bag.held[Token] = 2;
        var house = Put(House, ChestId, "", Token, 10);
        var shop = new Shop();
        var hat = new ShopItemInfo2 { price = 3, itemToUseAsCurrency = new ItemData { id = Token } };
        var row = new BuyableItem { itemToUseAsCurrency = hat.itemToUseAsCurrency };
        var purse = new CommunityTokenMoneyUI();
        UnityEngine.Time.unscaledTime += 10f;
        Call(row, "LateUpdate");
        Call(purse, "LateUpdate");
        Is(row.shown + " " + purse.shown, "12 12", "the shop shows and allows what chests hold");
        shop.Buy(hat, 3);
        Is(shop.sold + " " + Bag.held[Token] + " " + Slots(house), "3 0 18013x3,0x0", "bought");
        Call(row, "LateUpdate");
        Is(row.shown, 3, "counted down");
        shop.Buy(hat, 5);
        Is(shop.sold, 3, "not enough");

        // The black market's, and the undersea town's.
        foreach (var coin in new[] { 60013, 60014 })
        {
            World();
            house = Put(House, ChestId, "", coin, 10);
            shop = new Shop();
            shop.Buy(new ShopItemInfo2 { price = 3, itemToUseAsCurrency = new ItemData { id = coin } }, 2);
            Is(shop.sold + " " + Slots(house), "2 " + coin + "x4,0x0", "coins that are items");
        }
        World();
        var far = Put(Rooftop, ChestId, "", 18019, 2);
        var gerald = new GeraldMinesCutscene();
        UnityEngine.Time.unscaledTime += 10f;
        Is(gerald.Ask(18019, 0) + " " + gerald.Ask(18018, 1), "A ticket <color=\"red\">A ticket", "tickets for the mines");
        gerald.Give(0);
        Is(Slots(far), "18019x1,0x0", "taken from the chest");
        Is(CraftFromAnyFarm.Plugin.Stored(18019), 1, "told to Item Marks");
    }

    static void PayingBreaks()
    {
        World();
        var house = Put(House, ChestId, "", Wood, 20);
        var before = house.meta;
        var sign = Bench(20);
        ZeroFormatterSerializer.loses = true;
        DialogueController.Instance.Pick(1);
        Is(ReferenceEquals(house.meta, before), true, "a chest that wouldn't read back is left as it was");
        Is(sign.ended, 1, "the sign lets go");
        Bench(20);
        Is(Offered, false, "and the mod is off");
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

    static void Flying()
    {
        const int Berry = 16500;
        World();
        var griffon = new Griffon();
        var talk = DialogueController.Instance = new DialogueController();
        griffon.Interact(0);
        Is(talk.shown.responses[1].enabled, false, "no berry anywhere");
        var far = Put(Rooftop, ChestId, "", Berry, 2);
        griffon.Interact(0);
        Is(talk.shown.responses[1].enabled, true, "one on another farm");
        Is(Player.Instance.Inventory.GetAmount(Berry), 0, "the bag itself holds none");
        talk.Pick(3);
        Is(Slots(far), "16500x2,0x0", "never mind takes none");
        griffon.Interact(0);
        talk.Pick(1);
        Is(griffon.flights + " " + Slots(far), "1 16500x1,0x0", "flying takes one");
        Player.Instance.Inventory.held[Berry] = 1;
        griffon.Interact(0);
        talk.Pick(1);
        Is(Slots(far) + " " + Player.Instance.Inventory.held[Berry], "16500x1,0x0 0", "the bag's first");
        var node = new DialogueNode { responses = new Dictionary<int, Response> { { 1, new Response { responseText = () => "", action = () => Player.Instance.Inventory.RemoveItem(Berry, 1) } } } };
        talk.PushDialogue(node);
        talk.Pick(1);
        Is(Slots(far), "16500x1,0x0", "other talks don't reach into chests");
        World("[Repairs and shops]\nTake from chests = false\n");
        Put(Rooftop, ChestId, "", Berry, 2);
        griffon.Interact(0);
        Is(talk.shown.responses[1].enabled, false, "turned off");
    }

    static int Main()
    {
        Flying();
        Crafting();
        Switching();
        Repairing();
        Shopping();
        PayingBreaks();
        Breaking();
        return Done();
    }
}
