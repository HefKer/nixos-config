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
        Player.Instance = new Player();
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
        return Done();
    }
}
