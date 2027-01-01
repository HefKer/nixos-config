using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Wheat = 12000, Slow = 12001;
    static Replant.Plugin plugin;

    static void Field(int seeds, string settings = "")
    {
        plugin = Launch<Replant.Plugin>(Replant.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player { QuestList = new QuestList() };
        Player.Instance.Inventory.SetSlots(new SlotItemData(new NormalItem(Wheat), seeds, 0, new Slot()), new SlotItemData(new NormalItem(Slow), 9, 1, new Slot()));
        Prefabs.Instance = new Prefabs();
        GameManager.Instance = new GameManager();
        GameManager.SceneTransitioning = false;
        TileManager.Instance = new TileManager();
        GameSave.Instance = new GameSave { CurrentWorld = new WorldData(), CurrentSave = new GameSaveData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        ItemInfoDatabase.Instance.cropInfos[Wheat] = new CropInfo { cropStages = new[] { 0, 2, 4 }, seasons = new List<Season> { Season.Spring } };
        ItemInfoDatabase.Instance.cropInfos[Slow] = new CropInfo { cropStages = new[] { 0, 2, 40 }, seasons = new List<Season> { Season.Spring } };
        ItemInfoDatabase.Instance.allItemSellInfos[Wheat] = new ItemSellInfo { name = "Wheat Seeds", stackSize = 99 };
        ItemInfoDatabase.Instance.allItemSellInfos[Slow] = new ItemSellInfo { name = "Slow Seeds", stackSize = 99 };
        PSS.Database.silent.Clear();
        PSS.Database.items[Wheat] = new SeedData { id = Wheat };
        PSS.Database.items[Slow] = new SeedData { id = Slow };
        DayCycle.Instance = new DayCycle();
        DayCycle.Day = 10;
        ScenePortalManager.ActiveSceneIndex = 1;
        ScenePortalManager.ActiveSceneName = "2PlayerFarm";
        UnityEngine.Object.scene.Clear();
        Seeds.onPlant = null;
        SaleManager.Instance = new SaleManager();
        GameSave.Coins = GameSave.Orbs = GameSave.Tickets = 0;
    }

    static ShopItemInfo2 Sells(string table, ShopItemInfo2 item)
    {
        var shop = new MerchantTable { name = table };
        shop.startingItems2.Add(item);
        SaleManager.Instance.merchantTables.Add(shop);
        return item;
    }

    static void Buying()
    {
        Field(1);
        Sells("FarmingStore_SpringTable", new ShopItemInfo2 { id = Wheat, price = 400 });
        Sells("GeneralMerchantTable", new ShopItemInfo2 { id = Wheat, price = 500 });
        // None of these is a price this player can pay there today.
        Sells("FarmingStore_FallTable", new ShopItemInfo2 { id = Wheat, price = 1 });
        Sells("Festival", new ShopItemInfo2 { id = Wheat, price = 1, isLimited = true });
        Sells("Barter", new ShopItemInfo2 { id = Wheat, price = 1, itemToUseAsCurrency = new ItemData() });
        Sells("Friend", new ShopItemInfo2 { id = Wheat, price = 1, hasRelationshipRequirement = true });
        Sells("Quest", new ShopItemInfo2 { id = Wheat, price = 1, requiredQuest = new QuestAsset() });
        Sells("Later", new ShopItemInfo2 { id = Wheat, price = 1 }).characterProgressIDs.Add(new Progress { progressID = "Later" });
        Sells("Other", new ShopItemInfo2 { id = Slow, price = 1 });
        GameSave.Coins = 1300;
        Cut(Grown(1), Grown(2), Grown(3));
        Is(Planted + " " + GameSave.Coins + " " + Left, "3 500 0", "two bought, after the one there was");
        Cut(Grown(4), Grown(5));
        Is(Planted + " " + GameSave.Coins, "4 100", "as far as the money goes");
        Wait(2.1f);
        Is(Said + " " + string.Join("|", NotificationStack.Instance.icons.ToArray()), "Bought to replant, 1,200 gold: Wheat Seeds|Not replanted, no seeds left: Wheat Seeds " + Wheat + "x3|" + Wheat + "x1", "told once");
        Field(0);
        Sells("Elves", new ShopItemInfo2 { id = Wheat, orbs = 3, amount = 5 });
        GameSave.Orbs = 10;
        Cut(Grown(1), Grown(2));
        Is(Planted + " " + GameSave.Orbs + " " + Player.Instance.Inventory.GetAmount(Wheat), "2 7 3", "in orbs, by the pack, the rest kept");
        Field(0);
        Sells("Shop", new ShopItemInfo2 { id = Wheat, price = 5 });
        GameSave.Coins = 50;
        DayCycle.Day = 25;
        Cut(Grown(1));
        Is(Planted + " " + GameSave.Coins, "0 50", "nothing for what wouldn't ripen");
        Field(0, "[Harvest]\nBuy missing seeds = false\n");
        Sells("Shop", new ShopItemInfo2 { id = Wheat, price = 5 });
        GameSave.Coins = 50;
        Cut(Grown(1));
        Is(Planted + " " + GameSave.Coins, "0 50", "turned off");
    }

    const int WheatCrop = 11000, TomatoSeeds = 12003, Tomato = 11003, TeaSeeds = 12048, Leaves = 11048, Tea = 3914, Brewer = 10738, MelonSeeds = 12057, Melon = 11057;

    static void Market()
    {
        Field(9);
        SceneSettingsManager.Instance.sceneDictionary[1] = new SceneSettings { sceneName = "2PlayerFarm" };
        System.Action<int, string, float> sells = (id, name, price) => ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = name, sellPrice = price, stackSize = 99 };
        sells(Wheat, "Wheat Seeds", 10f);
        sells(WheatCrop, "Wheat", 30f);
        sells(TomatoSeeds, "Tomato Seeds", 10f);
        sells(Tomato, "Tomato", 20f);
        sells(MelonSeeds, "Melon Seeds", 10f);
        sells(Melon, "Melon", 90f);
        foreach (var seed in new[] { TomatoSeeds, MelonSeeds })
        {
            ItemInfoDatabase.Instance.cropInfos[seed] = new CropInfo { cropStages = new[] { 0, 2, 4 }, seasons = new List<Season> { Season.Spring } };
            PSS.Database.items[seed] = new SeedData { id = seed };
            Sells("FarmingStore_SpringTable", new ShopItemInfo2 { id = seed, price = 10 });
        }
        GameSave.Coins = 1000;
    }

    static string Grew { get { return string.Join(",", GameManager.Instance.placed.GroupBy(p => p.id).Select(g => g.Key + "x" + g.Count()).ToArray()); } }

    static void Asks(int item, int amount, int days = 0)
    {
        var asset = new QuestAsset { daysToDo = days };
        asset.itemRequirements.Add(new ItemCollectionQuestRequirement());
        asset.itemRequirements[0].items2.Add(new SerializedItemDataAmount { id = item, amount = amount });
        Player.Instance.QuestList.Add("Order " + item, new Quest { questAsset = asset });
    }

    static void Needed()
    {
        Market();
        plugin.Config.Bind("Harvest", "Then plant what earns most", true).Value = false;
        Asks(Tomato, 3);
        Player.Instance.Inventory.held[Tomato] = 1;
        Cut(Grown(1), Grown(2), Grown(3));
        Is(Grew, TomatoSeeds + "x2," + Wheat + "x1", "what the quest still lacks, then the same");
        Cut(Grown(4));
        Is(Grew, TomatoSeeds + "x2," + Wheat + "x2", "what grows already counts");
        Wait(2.1f);
        Is(Said, "Bought to replant, 20 gold: Tomato Seeds|Planted for a quest: Tomato Seeds", "told");
        Market();
        plugin.Config.Bind("Harvest", "Then plant what earns most", true).Value = false;
        Asks(Tomato, 3, 3);
        Cut(Grown(1));
        Is(Grew, Wheat + "x1", "not for a quest that is over by then");
        Market();
        plugin.Config.Bind("Harvest", "Then plant what earns most", true).Value = false;
        Asks(Tomato, 3);
        ItemInfoDatabase.Instance.cropInfos[Wheat].isFlower = true;
        Cut(Grown(1));
        Is(Grew, Wheat + "x1", "flowers stay");
    }

    static void Earning()
    {
        Market();
        Cut(Grown(1), Grown(2));
        Is(Grew, MelonSeeds + "x2", "what earns most");
        Wait(2.1f);
        Is(Said, "Bought to replant, 20 gold: Melon Seeds|Planted to sell: Melon Seeds", "told");
        Market();
        GameSave.Coins = 10;
        Cut(Grown(1), Grown(2));
        Is(Grew, Wheat + "x1," + MelonSeeds + "x1", "the same where the money ends");
        Market();
        ItemInfoDatabase.Instance.cropInfos[MelonSeeds].farmType = FarmType.Nelvari;
        Cut(Grown(1));
        Is(Grew, Wheat + "x1", "what doesn't grow on this farm");
        Market();
        SaleManager.Instance.merchantTables.Clear();
        Sells("Elsewhere", new ShopItemInfo2 { id = MelonSeeds, price = 10 });
        Cut(Grown(1));
        Is(Grew, Wheat + "x1", "nothing the player has never seen");
        GameSave.Instance.CurrentSave.characterData.Encylopdeia[(short)Melon] = null;
        Cut(Grown(2));
        Is(Grew, Wheat + "x1," + MelonSeeds + "x1", "until they have");
        Market();
        ItemInfoDatabase.Instance.allItemSellInfos[TeaSeeds] = new ItemSellInfo { name = "Tea Leaf Seeds", sellPrice = 10f, stackSize = 99 };
        ItemInfoDatabase.Instance.allItemSellInfos[Leaves] = new ItemSellInfo { name = "Tea Leaves", sellPrice = 15f, stackSize = 99 };
        ItemInfoDatabase.Instance.allItemSellInfos[Tea] = new ItemSellInfo { name = "Tea", sellPrice = 800f, stackSize = 99 };
        ItemInfoDatabase.Instance.cropInfos[TeaSeeds] = new CropInfo { cropStages = new[] { 0, 2, 4 }, seasons = new List<Season> { Season.Spring } };
        PSS.Database.items[TeaSeeds] = new SeedData { id = TeaSeeds };
        Sells("FarmingStore_SpringTable", new ShopItemInfo2 { id = TeaSeeds, price = 10 });
        Cut(Grown(1));
        Is(Grew, MelonSeeds + "x1", "no station to brew it");
        var area = GameSave.Instance.CurrentWorld.Decorations[1];
        area[new DecorationKey { X = 1 }] = new DecorationPositionData { id = Brewer };
        for (var x = 2; x < 8; x++) Cut(Grown(x));
        // Four days of brewing are two teas, of four leaves each, two a plant.
        Is(Grew, MelonSeeds + "x3," + TeaSeeds + "x4", "as much as the station gets done while it grows");
        Wait(2.1f);
        Is(Said.Contains("Planted to sell as Tea: Tea Leaf Seeds"), true, "told as what: " + Said);
    }

    static Crop Grown(int x, bool wet = true, int seed = Wheat)
    {
        TileManager.Instance.soil[new Vector2Int(x, 5)] = wet ? FarmingTileInfo.Watered : FarmingTileInfo.Hoed;
        return new Crop { Position = new Vector3Int(x * 6, 30, 0), grown = true, _seedItem = new SeedData { id = seed } };
    }

    static int Left { get { return Player.Instance.Inventory.Items[0].amount; } }
    static int Planted { get { return GameManager.Instance.placed.Count; } }
    static FarmingTileInfo Soil(int x) { return TileManager.Instance.soil[new Vector2Int(x, 5)]; }
    static string Said { get { return string.Join("|", NotificationStack.Instance.shown.ToArray()); } }

    static void Cut(params Crop[] crops)
    {
        foreach (var crop in crops) crop.ReceiveDamage(new DamageInfo());
        Call(plugin, "Update");
    }

    static void Wait(float seconds)
    {
        Time.unscaledTime += seconds;
        Call(plugin, "Update");
    }

    static void Harvesting()
    {
        Field(5);
        var counted = 0;
        Seeds.onPlant = id => counted += id == Wheat ? 1 : 100;
        Cut(Grown(1), Grown(2, false));
        Is(Planted, 2, "both again");
        Is(GameManager.Instance.placed[1].Position, new Vector3Int(12, 30, 0), "where they stood");
        Is(GameManager.Instance.placed.All(p => p.id == Wheat && p.settled), true, "the same seed, as the game plants");
        Is(Left, 3, "one seed each");
        Is(Soil(1) + " " + Soil(2), "Watered Hoed", "as wet as before");
        Is(counted, 2, "counted by quests");
        Call(plugin, "Update");
        Is(Planted, 2, "once");
        Grown(3).Interact(0);
        Call(plugin, "Update");
        Is(Planted, 3, "picked by hand too");
        var young = Grown(4);
        young.grown = false;
        var bush = Grown(5);
        bush.again = true;
        Cut(young, bush);
        Is(Planted, 3, "not where the plant still stands");
        Is(Said, "", "nothing to tell");
    }

    static void Refusing()
    {
        Field(1);
        Cut(Grown(1), Grown(2));
        Is(Planted + " " + Left, "1 0", "as many as there are seeds");
        Is(Said, "", "not among what the harvest itself shows");
        Wait(1f);
        Cut(Grown(3), Grown(4));
        Wait(1f);
        Is(Said, "", "nor while it goes on");
        Wait(1.1f);
        Is(Said + " " + string.Join("|", NotificationStack.Instance.icons.ToArray()), "Not replanted, no seeds left: Wheat Seeds " + Wheat + "x3", "then once, with how many");
        Wait(5f);
        Is(NotificationStack.Instance.shown.Count, 1, "only once");
        Cut(Grown(3));
        Wait(2.1f);
        Is(NotificationStack.Instance.shown.Count, 2, "and after the next harvest again");
        Field(5);
        Cut(Grown(1, true, Slow));
        Wait(2.1f);
        Is(Planted + " " + Said, "0 Not replanted, too late in the season: Slow Seeds", "too late in the season");
        Field(5);
        DayCycle.Day = 24;
        Cut(Grown(1));
        Is(Planted, 1, "just in time");
        DayCycle.Day = 25;
        Cut(Grown(1));
        Is(Planted, 1, "a day too late");
        Field(5);
        GameManager.Instance.blocked.Add(new Vector3Int(6, 30, 0));
        Cut(Grown(1), Grown(2));
        Is(Planted + " " + Left, "1 4", "a seed that finds no ground comes back");
        Field(5, "[Harvest]\nPlant again = false\n");
        Cut(Grown(1));
        Is(Planted, 0, "turned off");
    }

    static void Leaving()
    {
        Field(5);
        Grown(1).Interact(0);
        ScenePortalManager.ActiveSceneIndex = 2;
        Call(plugin, "Update");
        Is(Planted + " " + Left, "0 5", "gone before it was planted");
        Field(5);
        PSS.Database.silent.Add(Wheat);
        Cut(Grown(1));
        Is(Planted + " " + Left, "0 5", "a seed the game never loads isn't taken");
        PSS.Database.silent.Clear();
        Field(5);
        TileManager.Instance = null;
        new Crop { grown = true }.Interact2();
        Call(plugin, "Update");
        Is(Said, "Replant: replanting is off, the game changed", "a failure is told");
    }

    static void Interact2(this Crop crop)
    {
        try { crop.Interact(0); }
        catch (System.NullReferenceException) { }
    }

    static int Main()
    {
        Harvesting();
        Refusing();
        Leaving();
        Buying();
        Needed();
        Earning();
        return Done();
    }
}
