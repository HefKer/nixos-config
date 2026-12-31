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

static class Test
{
    const int Wood = 2003, OldAnvil = 9352, Anvil = 10689, Bed = 10128, IronPick = 3102, AdamantPick = 3103, EnhancedIron = 3110, MonsterAnvil = 10723, ManaAnvil = 10713, ChestId = 10002;
    const string MakeAnvil = "Recipe 9352 - Anvil", MakeLoom = "Recipe 9353 - Loom", MakePick = "Recipe 3101 - Iron Pickaxe", MakeBed = "Recipe 26057 - Blue Bed", MakeCharcoal = "Recipe 21026 - Charcoal";
    static RecipeHider.Plugin plugin;
    static CraftingTable table;
    static ushort spot;

    static void World(bool keep = false, string settings = "")
    {
        var data = Path.Combine(Directory.GetCurrentDirectory(), "data");
        if (!keep && Directory.Exists(data)) Directory.Delete(data, true);
        Application.persistentDataPath = data;
        plugin = Launch<RecipeHider.Plugin>(RecipeHider.Plugin.Id, settings);
        Object.scene.Clear();
        Time.unscaledTime += 100f;
        Player.Instance = new Player { QuestList = new QuestList() };
        NotificationStack.Instance = new NotificationStack();
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" }, CurrentWorld = new WorldData() };
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        SceneSettingsManager.Instance = new SceneSettingsManager();
        SceneSettingsManager.Instance.sceneDictionary[1] = new SceneSettings { sceneName = "2playerfarm" };
        SceneSettingsManager.Instance.sceneDictionary[2] = new SceneSettings { sceneName = "Nelvari Farm" };
        SceneSettingsManager.Instance.sceneDictionary[3] = new SceneSettings { sceneName = "NorthTownCenter" };
        ScenePortalManager.ActiveSceneName = "2playerfarm";
        ScenePortalManager.ActiveSceneIndex = 1;
        table = new CraftingTable();
        table.Ui.titleText.font = new TMP_FontAsset();
        table.Knows(new[] { MakeAnvil, MakeLoom, MakePick, MakeBed, MakeCharcoal }.Select(Recipe).ToList());
    }

    static Recipe Recipe(string name) { return new Recipe { name = name, output2 = new SerializedItemDataNamedAmount(), input2 = new List<SerializedItemDataNamedAmount> { new SerializedItemDataNamedAmount { id = name == MakeLoom ? Wood : 1, amount = 1 } } }; }

    static void Place(short scene, int id, byte[] meta = null)
    {
        var world = GameSave.Instance.CurrentWorld.Decorations;
        if (!world.ContainsKey(scene)) world[scene] = new Dictionary<DecorationKey, DecorationPositionData>();
        world[scene][new DecorationKey { X = spot++ }] = new DecorationPositionData { id = id, meta = meta };
    }

    static void Hold(int id, int amount) { Player.Instance.Inventory.held[id] = amount; }

    static string Short(string name) { return name.Substring(name.IndexOf(" - ") + 3); }
    static string Rows { get { return string.Join(",", table.Rows.Keys.Select(r => Short(r.name)).ToArray()); } }
    static string Listed { get { table.Open(); return Rows; } }
    static Transform Button(string recipe) { return table.Rows.First(r => r.Key.name == recipe).Value.buy20Button.transform.parent.Find(RecipeHider.Plugin.ButtonName); }
    static void Press(string recipe) { Button(recipe).GetComponent<Button>().onClick.Invoke(); }
    static string Says(string recipe) { return Button(recipe).Find("Label").GetComponent<TextMeshProUGUI>().text; }
    static Transform Switch { get { return table.Ui.sortUseNearbyChests.transform.parent.Find(RecipeHider.Plugin.SwitchName); } }
    static string Hidden { get { return Switch.Find("Label").GetComponent<TextMeshProUGUI>().text; } }
    static string Store { get { return Path.Combine(Path.Combine(Application.persistentDataPath, "RecipeHider"), "Fire Boah.txt"); } }

    static void ByItself()
    {
        World();
        Is(Listed, "Anvil,Loom,Iron Pickaxe,Blue Bed,Charcoal", "nothing owned, nothing hidden");
        Is(Hidden, "Show hidden", "and no number");
        Place(3, OldAnvil);
        Is(Listed.StartsWith("Anvil"), true, "one in a town isn't the player's");
        Place(2, OldAnvil);
        Is(Listed, "Loom,Iron Pickaxe,Blue Bed,Charcoal", "one on another farm, of the older kind");
        Is(Hidden, "Show hidden (1)", "counted");
        Place(2, ChestId, ZeroFormatterSerializer.Serialize(new ChestData { items = new Dictionary<short, InventoryItemData> { { 0, new InventoryItemData { Item = new NormalItem(Bed), Amount = 1 } } } }));
        Time.unscaledTime += 100f;
        Is(Listed, "Loom,Iron Pickaxe,Charcoal", "furniture in a far chest");
        Hold(21026, 50);
        Is(Listed, "Loom,Iron Pickaxe,Charcoal", "materials never");
        Is(table.Known.Count, 5, "the game's own list is whole");

        Player.Instance.QuestList.Add("Bed for Kitty", new Quest { questAsset = new QuestAsset { itemRequirements = new List<ItemCollectionQuestRequirement> { new ItemCollectionQuestRequirement { items2 = new List<SerializedItemDataAmount> { new SerializedItemDataAmount { id = Bed } } } } } });
        Is(Listed, "Loom,Iron Pickaxe,Blue Bed,Charcoal", "a quest asks for one");

        World(false, "[Hide by itself]\nStations I have = false\n");
        Place(2, Anvil);
        Place(1, Bed);
        Is(Listed, "Anvil,Loom,Iron Pickaxe,Charcoal", "each kind has its switch");
    }

    static void ByTool()
    {
        World();
        Hold(IronPick, 1);
        Is(Listed, "Anvil,Loom,Blue Bed,Charcoal", "the same tool");
        Hold(IronPick, 0);
        Hold(3107, 1);
        Is(Listed.Contains("Iron Pickaxe"), true, "a special pickaxe replaces none");
        Hold(3107, 0);
        Hold(3303, 1);
        Is(Listed.Contains("Iron Pickaxe"), true, "nor does an axe");
        Hold(3303, 0);
        Hold(AdamantPick, 1);
        Is(Listed.Contains("Iron Pickaxe"), false, "a better one");
        Place(2, MonsterAnvil);
        Is(Listed.Contains("Iron Pickaxe"), false, "no use enhancing it next to the better one");
        Hold(AdamantPick, 0);
        Hold(EnhancedIron, 1);
        Is(Listed.Contains("Iron Pickaxe"), false, "that one made too");
        Place(2, ManaAnvil);
        Is(Listed.Contains("Iron Pickaxe"), true, "unless a station here makes the best yet of it");
        Hold(EnhancedIron, 0);
        Hold(3126, 1);
        Is(Listed.Contains("Iron Pickaxe"), false, "the best makes them all useless");
    }

    // What a station makes counts from the click on, on any farm.
    static void InTheWorks()
    {
        World();
        Object.scene.Add(table);
        UIHandler.Instance = new UIHandler();
        table.Interact(0);
        Hold(1, 9);
        var pick = table.Known.Find(r => r.name == MakePick);
        pick.output2.id = IronPick;
        pick.output2.amount = 1;
        table.Craft(pick, 1);
        Is(Rows, "Anvil,Loom,Blue Bed,Charcoal", "gone from the open list at once");
        Is(Hidden, "Show hidden (1)", "and counted");
        World();
        Place(2, OldAnvil, ZeroFormatterSerializer.Serialize(new CraftingTableData { items = new List<ItemCraftInfo> { new ItemCraftInfo { item = new NormalItem(AdamantPick), amount = 1 } } }));
        Is(Listed.Contains("Iron Pickaxe"), false, "a better one being made on another farm");
        World();
        Place(2, 10690, ZeroFormatterSerializer.Serialize(new CraftingTableData { completeItems = new List<ItemAmount> { new ItemAmount { item = new NormalItem(Anvil), amount = 1 } } }));
        Is(Listed.StartsWith("Anvil"), false, "a station waiting to be taken");
    }

    static void AxesAndArms()
    {
        const string CopperAxe = "Recipe 3300 - Copper Axe", CopperSword = "Recipe 4000 - Copper Sword";
        World();
        Hold(3303, 1);
        RecipeHider.Plugin.Recount();
        Is(RecipeHider.Plugin.Hides(CopperAxe), true, "a copper axe next to an adamant one");
        Place(2, 10703);
        RecipeHider.Plugin.Recount();
        Is(RecipeHider.Plugin.Hides(CopperAxe), true, "though a weapons rack to look at takes one");
        Player.Instance.QuestList.Add("TrackAnything recipe Recipe 26068 - Weapons Rack", new Quest());
        RecipeHider.Plugin.Recount();
        Is(RecipeHider.Plugin.Hides(CopperAxe), false, "unless the player is after that");
        Player.Instance.QuestList = new QuestList();
        Place(2, ManaAnvil);
        Place(2, MonsterAnvil);
        RecipeHider.Plugin.Recount();
        Is(RecipeHider.Plugin.Hides(CopperAxe), true, "even with the anvils that would enchant it");
        Is(RecipeHider.Plugin.Hides(CopperSword), false, "no sword yet");
        Hold(4002, 1);
        RecipeHider.Plugin.Recount();
        Is(RecipeHider.Plugin.Hides(CopperSword), true, "a better sword");
    }

    static void ByHand()
    {
        World();
        Place(1, Anvil);
        table.Open();
        Is(Says(MakeCharcoal), "Hide", "a button on each");
        var fills = table.fills;
        Press(MakeCharcoal);
        Is(Rows, "Loom,Iron Pickaxe,Blue Bed", "its row goes");
        Is(table.fills, fills, "without filling the list anew");
        Is(Hidden, "Show hidden (2)", "counted");
        Is(Listed, "Loom,Iron Pickaxe,Blue Bed", "gone next time");
        Switch.GetComponent<Toggle>().isOn = true;
        Is(Rows, "Loom,Iron Pickaxe,Blue Bed,Anvil,Charcoal", "shown last");
        Is(Says(MakeCharcoal), "Unhide", "to bring back");
        Press(MakeCharcoal);
        Press(MakeAnvil);
        Is(Says(MakeAnvil), "Hide", "and what hid by itself");
        Is(File.ReadAllText(Store).Trim(), MakeAnvil + "\tshow", "only what differs from the rules is kept");
        Switch.GetComponent<Toggle>().isOn = false;
        Is(Rows, "Anvil,Loom,Iron Pickaxe,Blue Bed,Charcoal", "both back");

        Press(MakeCharcoal);
        World(true);
        Place(1, Anvil);
        Is(Listed, "Anvil,Loom,Iron Pickaxe,Blue Bed", "remembered after a restart");
        table.Ui.sortByInput.SetTextWithoutNotify("char");
        table.Initialize(false);
        Is(Rows, "Charcoal", "search still finds it");
        table.Ui.sortByInput.SetTextWithoutNotify("");
        GameSave.Instance.CurrentSave.fileName = "Other.save";
        Is(Listed, "Loom,Iron Pickaxe,Blue Bed,Charcoal", "another character has their own");
    }

    static void Order()
    {
        World();
        Hold(Wood, 5);
        Is(Listed, "Loom,Anvil,Iron Pickaxe,Blue Bed,Charcoal", "makeable first");
        Player.Instance.QuestList.Add("TrackAnything recipe " + MakeBed, new Quest { questAsset = new QuestAsset() });
        Place(1, Bed);
        Is(Listed, "Blue Bed,Loom,Anvil,Iron Pickaxe,Charcoal", "a tracked one before that, owned or not");
        Press(MakeBed);
        Is(Rows.StartsWith("Blue Bed"), true, "and it can't be hidden");
        Is(NotificationStack.Instance.shown.Last(), "You track this recipe, so it stays", "said");
        table.Sort(table.Known.AsEnumerable().Reverse().ToList());
        Is(Rows, "Charcoal,Blue Bed,Iron Pickaxe,Loom,Anvil", "the game's sorting wins");
        World(false, "[Order]\nTracked and makeable first = false\n");
        Hold(Wood, 5);
        Is(Listed, "Anvil,Loom,Iron Pickaxe,Blue Bed,Charcoal", "or off");
    }

    static void Breaking()
    {
        World();
        GameSave.Instance.CurrentWorld = null;
        Is(Listed, "Anvil,Loom,Iron Pickaxe,Blue Bed,Charcoal", "a list that can't be worked out is the game's");
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown.Single(), "Recipe Hider: hiding recipes is off, the game changed", "told once");
        World();
        table.Knows(new List<Recipe> { new SkillTomeRecipe { name = "Tome" }, Recipe("Recipe - of a later patch - New") });
        Is(table.Rows.Count, 0, "not open yet");
        table.Open();
        Is(table.Rows.Count, 2, "unknown recipes stay");
        Is(table.Rows.First().Value.buy20Button.transform.parent.Find(RecipeHider.Plugin.ButtonName), null, "a skill tome has no button");
    }

    static int Main()
    {
        ByItself();
        ByTool();
        AxesAndArms();
        InTheWorks();
        ByHand();
        Order();
        Breaking();
        return Done();
    }
}
