using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;
using static Testing;

// Stand in for the other mods, found by name.
namespace QuestGuide
{
    public static class Plugin
    {
        public static string to, asked;
        public static bool Lead(string heading, string what, string npc, string scene, float x, float y)
        {
            to = to == heading ? null : heading;
            asked = what + "|" + scene + "|" + x + "," + Math.Round(y, 2);
            return true;
        }
        public static HashSet<string> reach = new HashSet<string> { "2playerfarm", "town10", "elvenforest1" };
        public static HashSet<string> OnFoot() { return reach; }
        public static List<string[]> waters = new List<string[]>();
        public static List<string[]> Waters() { return waters; }
        public static string Leading() { return to; }
        public static bool can;
        public static Func<List<string[]>> stops;
        public static bool Tour(string heading, Func<List<string[]>> stops)
        {
            Plugin.stops = stops;
            if (can) to = to == heading ? null : heading;
            return can;
        }
    }
}

namespace TrackAnything { public static class Plugin { public static List<string> ids = new List<string>(); public static List<string> Chosen() { return ids; } } }
namespace GiftNotes { public static class Plugin { public static List<string> today = new List<string>(); public static List<string> Birthdays() { return today; } } }

namespace ItemMarks
{
    public static class Plugin
    {
        public static Dictionary<int, int> museum = new Dictionary<int, int>();
        public static Dictionary<int, string> quests = new Dictionary<int, string>();
        public static Dictionary<int, int> MuseumWants() { return museum; }
        public static Dictionary<int, string> QuestWants() { return quests; }
    }
}

namespace ChestTerminal
{
    public static class Plugin
    {
        public static List<string> portal = new List<string>();
        public static HashSet<int> dishes = new HashSet<int>();
        public static List<string> Regrets() { return portal; }
        public static string DishLine(int id) { return dishes.Contains(id) ? "Soup" : null; }
    }
}

static class Test
{
    const int Wheat = 12000, Flower = 12107, Always = 12050, BeeBox = 9360, Net = 10455, Tree = 700;
    static FarmRounds.Plugin plugin;
    static QuestList log;
    static ushort spot;
    static Dictionary<short, Dictionary<DecorationKey, DecorationPositionData>> world;

    static void Start(string settings = "")
    {
        plugin = Launch<FarmRounds.Plugin>(FarmRounds.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        log = new QuestList();
        Player.Instance = new Player { QuestList = log };
        GameManager.Multiplayer = GameManager.SceneTransitioning = false;
        GameSave.Instance = new GameSave { CurrentWorld = new WorldData(), CurrentSave = new GameSaveData() };
        world = GameSave.Instance.CurrentWorld.Decorations;
        world[1] = new Dictionary<DecorationKey, DecorationPositionData>();
        world[2] = new Dictionary<DecorationKey, DecorationPositionData>();
        world[9] = new Dictionary<DecorationKey, DecorationPositionData>();
        SceneSettingsManager.Instance = new SceneSettingsManager();
        SceneSettingsManager.Instance.sceneDictionary[1] = new SceneSettings { sceneName = "2PlayerFarm", playerMap = true };
        SceneSettingsManager.Instance.sceneDictionary[2] = new SceneSettings { sceneName = "NelvariFarm", playerMap = true };
        SceneSettingsManager.Instance.sceneDictionary[9] = new SceneSettings { sceneName = "Town10" };
        ScenePortalManager.ActiveSceneName = "2PlayerFarm";
        ScenePortalManager.ActiveSceneIndex = 1;
        NPCManager.Instance = new NPCManager();
        ChestManager.associatedChests.Clear();
        UnityEngine.Object.scene.Clear();
        DayCycle.Instance = new DayCycle();
        DayCycle.Day = 10;
        DialogueController.Instance = new DialogueController();
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        var crops = ItemInfoDatabase.Instance.cropInfos;
        crops[Wheat] = new CropInfo { cropStages = new[] { 0, 0, 1, 2, 4 }, seasons = new List<Season> { Season.Spring } };
        crops[Flower] = new CropInfo { cropStages = new[] { 0, 3 }, isFlower = true };
        crops[Always] = new CropInfo { cropStages = new[] { 0, 9 }, alwaysWatered = true };
        ItemInfoDatabase.Instance.allItemSellInfos[Tree] = new ItemSellInfo { name = "Apple Tree", decorationType = DecorationType.FruitTrees };
        foreach (var item in new[] { "11000 Wheat", "15114 Bluegill", "15104 Sunfish" })
            ItemInfoDatabase.Instance.allItemSellInfos[int.Parse(item.Split(' ')[0])] = new ItemSellInfo { name = item.Split(' ')[1] };
        QuestGuide.Plugin.to = null;
        QuestGuide.Plugin.can = true;
        GiftNotes.Plugin.today.Clear();
        ItemMarks.Plugin.museum.Clear();
        ItemMarks.Plugin.quests.Clear();
        ChestTerminal.Plugin.portal.Clear();
        ChestTerminal.Plugin.dishes.Clear();
        spot = 0;
        Quest("Fetch", 0);
    }

    static Quest Quest(string name, int days)
    {
        var quest = new Quest { questAsset = new QuestAsset { questName = name, daysToDo = days } };
        log.Add(name, quest);
        return quest;
    }

    static DecorationPositionData Put(short scene, int id, object meta, FarmingTileInfo soil = FarmingTileInfo.Watered)
    {
        spot++;
        var bytes = meta == null ? null : new byte[1];
        if (meta != null) Decoration.saved[bytes] = meta;
        GameSave.Instance.soil[new Vector2Int(spot, 5)] = soil;
        return world[scene][new DecorationKey { X = spot }] = new DecorationPositionData { id = id, x = (ushort)(spot * 6), y = 30, sceneID = scene, meta = bytes };
    }

    static CropSaveData Planted(int day) { return new CropSaveData { dayPlanted = day }; }

    static void Pass(float seconds = 20f)
    {
        Time.unscaledTime += seconds;
        for (var i = 0; i < 8; i++) Call(plugin, "Update");
        log.Refresh();
    }

    static QuestTrackingDescription Card(string name)
    {
        var t = log.Tracked.Find(name);
        return t && !t.gameObject.destroyed ? t.GetComponent<QuestTrackingDescription>() : null;
    }

    static string Shown(string name = "Farm Rounds")
    {
        var card = Card(name);
        return card ? card.questName.text + ": " + card.questDescription.text.Replace("\n", " ") : null;
    }

    static void Crops()
    {
        Start();
        Pass();
        Is(Shown(), null, "nothing to do: no card");
        Put(1, Wheat, Planted(6));
        Put(1, Wheat, Planted(7));
        Put(1, Wheat, Planted(7), FarmingTileInfo.Hoed);
        Put(1, Wheat, new CropSaveData { dayPlanted = 7, fertilizerType = FertilizerType.Fire2 });
        Put(1, Wheat, new CropSaveData { dayPlanted = 7, stage = 4 });
        Put(1, Wheat, new CropSaveData { dayPlanted = 1, dead = true });
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Put(1, Always, Planted(9), FarmingTileInfo.Hoed);
        Put(1, 0, Planted(1));
        Put(2, Wheat, Planted(1));
        Put(9, Wheat, Planted(1));
        Pass();
        Is(Shown(), "Farm rounds: - 3 ripe crops - 2 dry crops - 1 ripe crop, Nel'Vari - Do them all, nearest first", "by farm, the one here first, not the towns'");
        Is(Card("Farm Rounds").enabled, false, "the copy opens no quest");
        Is(log.Tracked.sizeDelta.y, 40f + 52f + 20f + 6f, "the list makes room");
        world[1].Clear();
        Pass(5f);
        Is(Shown().StartsWith("Farm rounds: - 3 ripe"), true, "counted only now and then");
        ScenePortalManager.ActiveSceneIndex = 2;
        ScenePortalManager.ActiveSceneName = "NelvariFarm";
        Pass(0f);
        Is(Shown(), "Farm rounds: - 1 ripe crop", "but at once in another area");
        world[2].Clear();
        Pass();
        Is(Shown(), null, "all done: gone");
    }

    static void Flowers()
    {
        Start();
        Put(1, Flower, Planted(2));
        Pass();
        Is(Shown(), "Farm rounds: - 1 ripe crop", "a grown flower");
        Put(1, BeeBox, null);
        Pass();
        Is(Shown(), null, "but not beside bee boxes");
    }

    static void Machines()
    {
        Start();
        DayCycle.Instance.Time = new DateTime(1, 2, 3, 12, 0, 0);
        var now = 12 * 60 + 3 * 24 * 60 + 28 * 24 * 60f;
        Put(1, Net, new CraftingTableData { completeItems = new List<ItemAmount> { new ItemAmount { item = new NormalItem(1), amount = 1 } } });
        Put(1, Net, new CraftingTableData { timeStart = now - 60f, items = new List<ItemCraftInfo> { new ItemCraftInfo { craftTime = 60f } } });
        Put(1, Net, new CraftingTableData { timeStart = now - 60f, items = new List<ItemCraftInfo> { new ItemCraftInfo { craftTime = 61f } } });
        Put(1, Net, new CraftingTableData());
        Put(1, Tree, new ForageTreeSaveData { spot1 = true, spot2 = true, spot3 = true });
        Put(1, Tree, new ForageTreeSaveData { spot1 = true, spot2 = true });
        Put(1, Tree, new ForageTreeSaveData());
        ItemInfoDatabase.Instance.allItemSellInfos[16214] = new ItemSellInfo { name = "Hard Deadwood Tree", decorationType = DecorationType.FruitTrees };
        Put(1, 16214, new ForageTreeSaveData { spot1 = true });
        Pass();
        Is(Shown(), "Farm rounds: - 1 tree with fruit - 2 full machines - Do them all, nearest first", "full ones, those done by the clock too");
        plugin.Config.Bind("Card", "Fruit on a tree", 3).Value = 2;
        Pass();
        Is(Shown().Contains("- 2 trees with fruit"), true, "from as many as asked for");
    }

    static void Animals()
    {
        Start();
        foreach (var scene in new[] { "Tier1Barn0", "2PlayerFarm", "Town10" })
        {
            var cow = new Animal { Scene = scene };
            cow.transform.position = new Vector3(4f, 7f, 0f);
            cow.animalItem.animalData.hunger = 1;
            cow.animalItem.animalData.hasPetted = scene == "2PlayerFarm";
            NPCManager.Instance.animals[cow.animalItem.animalData] = cow;
        }
        Pass();
        Is(Shown(), "Farm rounds: - 2 hungry animals - 1 animal to pet - Do them all, nearest first", "the player's animals");
        Click(1);
        Is(QuestGuide.Plugin.asked, "1 animal to pet|Tier1Barn0|4,7", "a click leads there");
        log.Refresh();
        Is(Shown(), "Farm rounds: - 2 hungry animals - <color=#92FF86>1 animal to pet</color> - Do them all, nearest first", "and shows which");
        Click(1);
        Is(QuestGuide.Plugin.to, null, "a second one stops");
        var calf = NPCManager.Instance.animals.Values.First(a => a.Scene == "Tier1Barn0");
        const short Barn = 20;
        SceneSettingsManager.Instance.sceneDictionary[Barn] = new SceneSettings { sceneName = "Tier1Barn0" };
        world[Barn] = new Dictionary<DecorationKey, DecorationPositionData>();
        calf.animalItem.animalData.relationship = 10f;
        Pass();
        Is(Shown().Contains("to pet"), true, "it still gives something");
        Put(Barn, 10598, null);
        Pass();
        Is(Shown().Contains("to pet"), false, "a collector takes that, and it can't like the player more");
        GameSave.Farming.nodes["Farming9d"] = 1;
        Pass();
        Is(Shown().Contains("to pet"), true, "until a skill lets it");
        GameSave.Farming.nodes.Remove("Farming9d");
    }

    // As What To Do asks for them.
    static void ForThePage()
    {
        const int Oak = 701;
        Start();
        Is(FarmRounds.Plugin.Jobs(), null, "not counted yet");
        ItemInfoDatabase.Instance.allItemSellInfos[Oak] = new ItemSellInfo { name = "Oak", decorationType = DecorationType.Trees };
        for (var i = 0; i < 9; i++) Put(1, Oak, new TreeSaveData { stage = 7 });
        Put(1, Oak, new TreeSaveData { stage = 6 });
        Put(1, Oak, new TreeSaveData { stage = 7, fallen = true });
        Pass();
        Is(FarmRounds.Plugin.Jobs().Count, 0, "a few trees aren't worth a trip");
        Put(1, Oak, new TreeSaveData { stage = 7 });
        Pass();
        Is(string.Join("|", FarmRounds.Plugin.Jobs().Single()), "Sun Haven: full-grown trees|10 full-grown trees|Sun Haven|2PlayerFarm|1|7.071068|701|Tree", "a tree to fell");
        Is(Shown(), null, "but it can wait, so not on the card");
        Put(1, Wheat, Planted(6));
        Pass();
        Is(Shown(), "Farm rounds: - 1 ripe crop", "the crop is");
        TrackAnything.Plugin.ids.Add("todo farm " + FarmRounds.Plugin.Jobs().First(j => j[1].Contains("crop"))[0]);
        Pass();
        Is(Shown(), null, "until it is among the quests");
        TrackAnything.Plugin.ids.Clear();
    }

    static string Stops() { return string.Join("|", QuestGuide.Plugin.stops().Select(s => s[0] + " " + s[2] + " " + s[3]).ToArray()); }

    static void AllOfThem()
    {
        Start();
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Put(1, Wheat, Planted(6));
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Put(2, Wheat, Planted(6));
        ItemInfoDatabase.Instance.allItemSellInfos[701] = new ItemSellInfo { name = "Oak", decorationType = DecorationType.Trees };
        Put(1, 701, new TreeSaveData { stage = 7 });
        Is(FarmRounds.Plugin.FarmsToDo(), null, "not counted yet");
        Pass();
        Is(string.Join("|", FarmRounds.Plugin.FarmsToDo().Select(f => string.Join(";", f)).ToArray()), "Sun Haven;1 ripe crop, 2 dry crops;", "farms with several things, without the trees");
        Player.Instance.transform.position = new Vector3(3f, 7f, 0f);
        Click(3);
        Is(QuestGuide.Plugin.to, "Round: Sun Haven", "the card's last line");
        Is(Stops(), "Water, 2 to go 2PlayerFarm 3|Harvest 2PlayerFarm 2|Water, 2 to go 2PlayerFarm 1", "nearest first");
        log.Refresh();
        Is(Shown().EndsWith("<color=#92FF86>Do them all, on the way</color>"), true, "shows that it goes on");
        Is(FarmRounds.Plugin.FarmsToDo()[0][2], "on", "to What To Do as well");
        world[1].Remove(world[1].Keys.First(k => k.X == 3));
        Pass(4f);
        Is(Stops(), "Harvest 2PlayerFarm 2|Water 2PlayerFarm 1", "what is done leaves soon");
        world[1].Clear();
        Pass(4f);
        Is(Stops(), "", "none left");
        QuestGuide.Plugin.can = false;
        Is(FarmRounds.Plugin.StartRound("Sun Haven"), false, "nothing to show it on");
        QuestGuide.Plugin.can = true;
        QuestGuide.Plugin.to = null;
        Put(1, Wheat, Planted(6));
        for (var i = 0; i < 600; i++) Put(1, Wheat, Planted(6));
        Time.unscaledTime += 20f;
        Call(plugin, "Update");
        Is(FarmRounds.Plugin.FarmsToDo().Count, 0, "a big farm isn't counted in one frame");
        Pass(0f);
        Is(FarmRounds.Plugin.FarmsToDo()[0][1], "601 ripe crops", "but over a few");
        FarmRounds.Plugin.StartRound("Sun Haven");
        Is(QuestGuide.Plugin.stops().Count, 40, "no more places than the guide needs");
    }

    static void Foraging()
    {
        const int Berries = 16400, Berry = 16500, Pot = 16410, Chest = 16405, Starfish = 2103;
        Start();
        var info = ItemInfoDatabase.Instance;
        info.allItemSellInfos[Berry] = new ItemSellInfo { name = "Berry" };
        info.allItemSellInfos[Starfish] = new ItemSellInfo { name = "Starfish" };
        foreach (var id in new[] { Berries, Pot, Chest })
        {
            info.allItemSellInfos[id] = new ItemSellInfo { name = "node", decorationType = DecorationType.Forageables };
            info.forageableInfos[id] = new ForageableInfo { collectionType = id == Pot ? ForageCollectType.Breakable : id == Chest ? ForageCollectType.Chest : ForageCollectType.Pickup };
        }
        var scenes = SceneSettingsManager.Instance.sceneDictionary;
        scenes[3] = new SceneSettings { sceneName = "NelvariWoods", mapType = MapType.Forest };
        scenes[4] = new SceneSettings { sceneName = "ElvenForest1", mapType = MapType.Forest };
        scenes[5] = new SceneSettings { sceneName = "Mines1", mapType = MapType.Mine };
        foreach (short scene in new[] { 3, 4, 5 }) world[scene] = new Dictionary<DecorationKey, DecorationPositionData>();
        QuestGuide.Plugin.reach.Add("mines1");
        info.allItemSellInfos[16300] = new ItemSellInfo { name = "Oak Tree Seeds", decorationType = DecorationType.Trees };
        info.allItemSellInfos[2002] = new ItemSellInfo { name = "Log" };
        Is(FarmRounds.Plugin.ForageRound(), null, "nothing out there");
        Func<bool, ForageableSaveData> Out = on => new ForageableSaveData { active = on };
        Put(9, Berries, Out(true));
        Put(9, Berries, Out(false));
        Put(9, Berries, null);
        Put(9, Pot, Out(true));
        Put(9, Starfish, null);
        Put(4, Chest, Out(true));
        Put(4, Tree, new ForageTreeSaveData { spot2 = true });
        Put(4, Tree, new ForageTreeSaveData());
        // Farms, mines, and woods no way leads to yet.
        foreach (short scene in new[] { 1, 3, 5 }) Put(scene, Berries, Out(true));
        Put(3, Tree, new ForageTreeSaveData { spot1 = true, spot2 = true, spot3 = true });
        Pass();
        Is(string.Join("|", FarmRounds.Plugin.ForageRound()), "4|1 Berry, 1 Starfish, 1 chest, 1 tree with fruit, in 2 areas|", "what can be taken today");
        Is(FarmRounds.Plugin.Jobs().Count, 0, "trees in the woods are no farm's");
        Is(FarmRounds.Plugin.StartForage(), true, "starts");
        Is(FarmRounds.Plugin.ForageRound()[2], "on", "and says so");
        Put(4, 16300, new TreeSaveData { stage = 7 });
        Put(9, 16300, new TreeSaveData { stage = 7 });
        Put(9, 16300, new TreeSaveData { stage = 4 });
        Put(9, 2106, null);
        Time.unscaledTime += 3f;
        Is(string.Join("|", FarmRounds.Plugin.ForageSorts().Select(s => string.Join(";", s)).ToArray()), "2002;Log;3;chop;in 2 areas;2002;|16500;Berry;1;pick;in 1 area;16500;|2103;Starfish;1;pick;in 1 area;2103;|-1;Chest;1;open;in 1 area;0;|700;Apple Tree;1;shake;in 1 area;700;", "each sort by itself, wood too");
        Is(FarmRounds.Plugin.ForageRound()[0], "4", "which a round of everything leaves standing");
        FarmRounds.Plugin.StartForageOf("2002", "Log");
        Is(QuestGuide.Plugin.to + " " + QuestGuide.Plugin.stops().Count + " " + QuestGuide.Plugin.stops()[0][0].Split('\n')[0] + " " + FarmRounds.Plugin.ForageSorts()[0][6], "Foraging: Log 3 Chop: Log on", "only that");
        foreach (short scene in new[] { 4, 9 }) foreach (var key in world[scene].Where(p => p.Value.id == 16300 || p.Value.id == 2106).Select(p => p.Key).ToList()) world[scene].Remove(key);
        Time.unscaledTime += 3f;
        FarmRounds.Plugin.StartForage();
        ScenePortalManager.ActiveSceneName = "Town10";
        Is(Stops(), "Pick up: Berry\n2 here, 4 in all Town10 1|Pick up: Starfish\n2 here, 4 in all Town10 5|Open the chest\n2 here, 4 in all ElvenForest1 6|Shake the fruit tree\n2 here, 4 in all ElvenForest1 7", "one after the other");
        world[9].Remove(world[9].Keys.First(k => k.X == 1));
        Time.unscaledTime += 3f;
        Is(QuestGuide.Plugin.stops().Count, 3, "one less once picked");
        NotificationStack.Instance.shown.Clear();
        Player.Instance.transform.position = new Vector3(5f, 7f, 0f);
        for (var i = 0; i < 30; i++) { Time.unscaledTime += 1f; QuestGuide.Plugin.stops(); }
        Is(NotificationStack.Instance.shown.Count, 0, "standing still is a pause");
        for (var i = 0; i < 30; i++)
        {
            Time.unscaledTime += 1f;
            Player.Instance.transform.position = new Vector3(5f + i % 2, 7f, 0f);
            QuestGuide.Plugin.stops();
        }
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Left out for today: Pick up: Starfish", "one that can't be had");
        Is(FarmRounds.Plugin.ForageRound()[0], "2", "off the count");
        DayCycle.Day++;
        Is(FarmRounds.Plugin.ForageRound()[0], "3", "back tomorrow");
        var all = GameSave.Instance;
        GameSave.Instance = null;
        Time.unscaledTime += 3f;
        Is(QuestGuide.Plugin.stops().Count, 0, "a failure ends the round");
        GameSave.Instance = all;
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown.Last(), "Farm Rounds: the foraging round is off, the game changed", "told");
        QuestGuide.Plugin.reach.Remove("mines1");
    }

    static string Bites() { return Shown("Farm Rounds Fish"); }
    static RandomFishArray In(params int[] fish) { return new RandomFishArray { drops = fish.Select(f => new FishLoot { fish = new FishData { id = f }, dropChance = f == 15999 ? 0f : 1f }).ToArray() }; }

    static void Fish()
    {
        const int Bluegill = 15114, Sunfish = 15104, Bass = 15105, Never = 15999;
        Start();
        foreach (var fish in new[] { Bluegill, Sunfish, Bass, Never }) ItemMarks.Plugin.museum[fish] = 1;
        GameSave.Instance.CurrentSave.characterData.Encylopdeia[Bluegill] = new EncylopediaData();
        var pond = new FishSpawner { fish = In(Bluegill, Sunfish, Never) };
        pond.transform.position = new Vector3(20f, 0f, 0f);
        UnityEngine.Object.scene.Add(pond);
        Pass();
        Is(Bites(), null, "too far from the water");
        Player.Instance.transform.position = new Vector3(10f, 0f, 0f);
        Pass();
        Is(Bites(), "Fish to catch here: - Bluegill (museum) - Something new (museum)", "beside it, and no spoiler");
        Player.Instance.transform.position = new Vector3(0f, 0f, 0f);
        Player.Instance.UseItem = new FishingRod();
        Pass();
        Is(Bites() != null, true, "or with a rod in hand");
        Player.Instance.Inventory.held[Bluegill] = 1;
        pond.hasSeasonalFish = true;
        pond.fishSpring = In(Bluegill, Sunfish, Bass);
        pond.fishSummer = In();
        Pass();
        Is(Bites(), "Fish to catch here: - 2 new kinds (museum)", "by season, without what there is enough of");
        DayCycle.Instance.Season = Season.Summer;
        Pass();
        Is(Bites(), null, "nothing needed");
        pond.fishSummer = null;
        Pass();
        Is(NotificationStack.Instance.shown.Count, 0, "nor any fish");
        Start("[Card]\nShow fish to catch here = false\n");
        ItemMarks.Plugin.museum[Bass] = 1;
        UnityEngine.Object.scene.Add(new FishSpawner { fish = In(Bass) });
        Pass();
        Is(Bites(), null, "switched off");
    }

    static void Trips()
    {
        const int Bluegill = 15114, Sunfish = 15104, Bass = 15105;
        Start();
        var waters = QuestGuide.Plugin.waters;
        waters.Clear();
        Is(FarmRounds.Plugin.FishTrip(), null, "no water");
        waters.Add(new[] { "town10", "1.0", "2.0", "15104", "-", "-", "-" });
        waters.Add(new[] { "lake", "3.0", "4.0", "15105,15114", "-", "-", "-" });
        waters.Add(new[] { "pond", "5.0", "6.0", "1", "15104", "-", "-" });
        Pass();
        Is(FarmRounds.Plugin.FishTrip(), null, "nothing needed");
        foreach (var fish in new[] { Bluegill, Sunfish, Bass }) ItemMarks.Plugin.museum[fish] = 1;
        GameSave.Instance.CurrentSave.characterData.Encylopdeia[Bluegill] = new EncylopediaData();
        Pass();
        Is(string.Join("|", FarmRounds.Plugin.FishTrip()), "3|Bluegill (museum), 2 new kinds (museum)|", "no spoilers");
        Is(FarmRounds.Plugin.FishNeed(Bass) + FarmRounds.Plugin.FishNeed(1), "museum", "what for");
        Is(FarmRounds.Plugin.StartFishing(), true, "starts");
        Is(FarmRounds.Plugin.FishTrip()[2], "on", "and says so");
        Is(Stops(), "Fish here: Bluegill (museum), Something new (museum) lake 3.0", "the best water");
        Player.Instance.Inventory.held[Bluegill] = 1;
        ScenePortalManager.ActiveSceneName = "Town10";
        Pass();
        Is(Stops(), "Fish here: Something new (museum) lake 3.0", "stays until it has no more");
        Player.Instance.Inventory.held[Bass] = 1;
        Pass();
        Is(Stops(), "Fish here: Something new (museum) town10 1.0", "then another");
        DayCycle.Instance.Season = Season.Fall;
        Pass();
        Is(Stops(), "", "over once there is none this season");
        DayCycle.Instance.Season = Season.Spring;
        Start("[Card]\nOffer fishing trips = false\n");
        Is(FarmRounds.Plugin.FishTrip(), null, "switched off");
        waters.Clear();
    }

    static void Click(int line) { Card("Farm Rounds").transform.Find("Line " + line).GetComponent<Button>().onClick.Invoke(); }

    static void Clicks()
    {
        Start();
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Pass();
        Click(0);
        Is(QuestGuide.Plugin.asked, "1 dry crop|2PlayerFarm|1,7.07", "to the crop");

        Start("[Card]\nShow what the farms need = false\n");
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Pass();
        Is(Shown(), null, "switched off");
        Start();
        log.questLog.Clear();
        log.quests.Clear();
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Pass();
        Is(Shown(), null, "no quest to copy the look from");
        GameManager.SceneTransitioning = true;
        Pass();
        Player.Instance = null;
        Pass();
        Is(NotificationStack.Instance.shown.Count, 0, "between areas and without a player");
    }

    static string Season_() { return Shown("Farm Rounds Season"); }

    static void LastDays()
    {
        Start();
        var had = GameSave.Instance.CurrentSave.characterData.Encylopdeia;
        ItemMarks.Plugin.museum[15114] = 1;
        ItemMarks.Plugin.museum[15104] = 1;
        ItemMarks.Plugin.quests[11000] = "Bread";
        had[15104] = had[11000] = new EncylopediaData();
        DayCycle.Day = 23;
        Pass();
        Is(Season_(), "Last days of Spring: - Plant Wheat by day 24 (quest)", "no fish never caught, nor summer's");
        had[15114] = new EncylopediaData();
        Pass();
        Is(Season_(), "Last days of Spring: - Catch Bluegill (museum) - Plant Wheat by day 24 (quest)", "one caught before");
        DayCycle.Day = 24;
        Pass();
        Is(Season_().Contains("Plant Wheat today"), true, "the last day for it");
        DayCycle.Day = 25;
        Pass();
        Is(Season_(), "Last days of Spring: - Catch Bluegill (museum)", "too late to plant");
        Player.Instance.Inventory.held[15114] = 1;
        Pass();
        Is(Season_(), null, "one in the bag is enough");
        Player.Instance.Inventory.held.Clear();
        ItemMarks.Plugin.museum.Clear();
        ChestTerminal.Plugin.dishes.Add(15114);
        Pass();
        Is(Season_(), "Last days of Spring: - Catch Bluegill (new dish)", "for a dish");
        DayCycle.Day = 20;
        Pass();
        Is(Season_(), null, "only in the last week");
    }

    static string Bed(int hour = 22)
    {
        DayCycle.Instance.Time = new DateTime(1, 2, 3, hour, 0, 0);
        Player.Instance.RequestSleep(null);
        return string.Join("|", DialogueController.Instance.shown.dialogueText.ToArray()).Replace("\n", " / ");
    }

    static void Sleeping()
    {
        Start();
        Is(Bed(), "Sleep?", "nothing to miss: the game's question");
        var hay = Quest("Hay", 3);
        hay.progress["Days"] = BitConverter.GetBytes(2f);
        Is(Bed(), "Sleep?", "one more day for it");
        hay.progress["Days"] = BitConverter.GetBytes(3f);
        GiftNotes.Plugin.today.Add("Lynn");
        ChestTerminal.Plugin.portal.Add("2 Ruby");
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Put(2, Wheat, null, FarmingTileInfo.Hoed);
        Is(Bed(), "Before you sleep: / Last day for Hay / Lynn's birthday, no gift yet / Still needed, but in the portal: 2 Ruby / 2 dry crops: Sun Haven, Nel'Vari|Sleep?", "all of it, before the question");
        DialogueController.Instance.Pick(0);
        Is(Player.Instance.slept, 1, "whose answers still work");
        Is(Bed(12), "Sleep?", "at noon the game only says no");
        DialogueController.Instance.PushDialogue(new DialogueNode { dialogueText = new List<string> { "Hi" }, responses = new Dictionary<int, Response> { { 0, new Response() } } });
        Is(DialogueController.Instance.shown.dialogueText.Count, 1, "other talk is left alone");
        Start("[Bed]\nRemind before bed = false\n");
        GiftNotes.Plugin.today.Add("Lynn");
        Is(Bed(), "Sleep?", "switched off");
    }

    static void Breaking()
    {
        Start();
        Put(1, Wheat, null, FarmingTileInfo.Hoed);
        Pass();
        Is(Shown() != null, true, "shown");
        ItemInfoDatabase.Instance.cropInfos = null;
        Pass();
        Pass();
        Is(Shown(), null, "a card that can't be counted goes");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Farm Rounds: showing what the farms need is off, the game changed", "told once");
        Is(Bed(), "Sleep?", "and sleeping still works");
    }

    static void Growing()
    {
        Start();
        Put(1, Wheat, Planted(9));
        Put(2, Wheat, Planted(7));
        Put(2, Wheat, new CropSaveData { dayPlanted = 1, dead = true });
        Pass();
        var wheat = FarmRounds.Plugin.Growing()[11000];
        Is(wheat[0] + " " + wheat[1], "2 1", "how many on all farms, and when the first is ripe");
        DayCycle.Day = 30;
        Pass();
        Is(FarmRounds.Plugin.Growing()[11000][1], 0, "ripe");
    }

    static int Main()
    {
        Growing();
        Crops();
        Flowers();
        Machines();
        Animals();
        ForThePage();
        AllOfThem();
        Foraging();
        Fish();
        Trips();
        Clicks();
        LastDays();
        Sleeping();
        Breaking();
        return Done();
    }
}
