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

namespace QuestGuide
{
    static class Plugin
    {
        internal static string led;
        internal static bool can = true;
        public static bool Lead(string heading, string what, string npc, string scene, float x, float y)
        {
            led = string.Join("|", new[] { heading, what, npc ?? "-", scene, x.ToString("0.##"), y.ToString("0.##") });
            return can;
        }
        public static bool Fetch(int item, int more)
        {
            led = item + " " + more;
            return can;
        }
    }
}

namespace RecipeHider
{
    static class Plugin
    {
        internal static HashSet<string> hidden = new HashSet<string>();
        public static bool Hides(string recipe) { return hidden.Contains(recipe); }
        public static void Recount() { }
    }
}

namespace TrackAnything
{
    static class Plugin
    {
        internal static List<string> log = new List<string>();
        public static bool Tracks(string recipe) { return log.Any(l => l.StartsWith(recipe + "|")); }
        public static void Track(string recipe, string item, Dictionary<int, int> needs, string station, string scene, float x, float y)
        {
            if (Tracks(recipe)) log.Clear();
            else log.Add(string.Join("|", new[] { recipe, item, string.Join(",", needs.Select(n => n.Key + "x" + n.Value).ToArray()), station, scene }));
        }
    }
}

namespace ChestTerminal
{
    static class Plugin
    {
        internal static List<string[]> ideas = new List<string[]>();
        public static List<string[]> WorthMaking() { return ideas; }
    }
}

namespace CraftFromAnyFarm
{
    static class Plugin
    {
        internal static int refreshed;
        internal static Inventory far;
        public static void Refresh()
        {
            refreshed++;
            if (far != null) ChestManager.inventories.Add(far);
        }
    }
}

static class Test
{
    const int CopperBar = 1200, IronBar = 1201, CopperOre = 1100, Log = 2002, Gold = 60000, TableId = 10684, FurnaceId = 10690, AnvilId = 10689, OldAnvil = 9352, LynnAnvil = 9357, Tree = 2003, ChestId = 10002;
    static CraftingBook.Plugin plugin;
    static ushort spot;
    const string Green = "#92FF86";

    static void World(bool keep = false, string settings = "")
    {
        var data = Path.Combine(Directory.GetCurrentDirectory(), "data");
        if (!keep && Directory.Exists(data)) Directory.Delete(data, true);
        Application.persistentDataPath = data;
        plugin = Launch<CraftingBook.Plugin>(CraftingBook.Plugin.Id, settings);
        Object.scene.Clear();
        Time.unscaledTime += 100f;
        Player.Instance = new Player { QuestList = new QuestList() };
        NotificationStack.Instance = new NotificationStack();
        UIHandler.Instance = new UIHandler();
        UIHandler.InventoryOpen = false;
        var row = new GameObject("UtilityButtons").transform;
        row.SetParent(UIHandler.Instance._inventoryUI.transform, false);
        new TextMeshProUGUI { font = new TMP_FontAsset() }.transform.SetParent(UIHandler.Instance._inventoryUI.transform, false);
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" }, CurrentWorld = new WorldData() };
        GameSave.Coins = 0;
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        PSS.Database.items.Clear();
        Item(CopperBar, "Copper Bar");
        Item(IronBar, "Iron Bar");
        Item(CopperOre, "Copper Ore");
        Item(Log, "Wood Log");
        Item(AnvilId, "Anvil");
        Item(FurnaceId, "Furnace");
        Item(Tree, "Wood Plank");
        PSS.Database.items[TableId] = new ItemData { useItem = new Placeable { _decoration = new CraftingTable { id = TableId } } };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        SceneSettingsManager.Instance.sceneDictionary[1] = new SceneSettings { sceneName = "2playerfarm" };
        SceneSettingsManager.Instance.sceneDictionary[2] = new SceneSettings { sceneName = "NelvariFarm" };
        SceneSettingsManager.Instance.sceneDictionary[3] = new SceneSettings { sceneName = "NorthTownCenter" };
        ScenePortalManager.ActiveSceneName = "2playerfarm";
        ScenePortalManager.ActiveSceneIndex = 1;
        RecipeHider.Plugin.hidden.Clear();
        TrackAnything.Plugin.log.Clear();
        ChestTerminal.Plugin.ideas.Clear();
        CraftFromAnyFarm.Plugin.far = null;
        ChestManager.inventories.Clear();
        Pickup.ground.Clear();
        GameManager.Multiplayer = false;
        ZeroFormatterSerializer.loses = false;
        DayCycle.Instance = new DayCycle();
        QuestGuide.Plugin.led = null;
        QuestGuide.Plugin.can = true;
    }

    static void Item(int id, string name)
    {
        ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = name };
        PSS.Database.items[id] = new ItemData { id = id };
    }

    static CraftingTable Live(int id)
    {
        var table = new CraftingTable { id = id };
        table.Ui.titleText.font = new TMP_FontAsset();
        Object.scene.Add(table);
        return table;
    }

    static void Place(short scene, int id, ushort x = 0, ushort y = 0, byte[] meta = null)
    {
        var world = GameSave.Instance.CurrentWorld.Decorations;
        if (!world.ContainsKey(scene)) world[scene] = new Dictionary<DecorationKey, DecorationPositionData>();
        world[scene][new DecorationKey { X = spot++ }] = new DecorationPositionData { id = id, x = x, y = y, meta = meta };
    }

    static void Hold(int id, int amount) { Player.Instance.Inventory.held[id] = amount; }

    static void FromBag()
    {
        UIHandler.Instance.OpenInventory();
        UIHandler.Instance._inventoryUI.transform.Find("UtilityButtons/" + CraftingBook.Plugin.ButtonName).GetComponent<Button>().onClick.Invoke();
    }

    static Transform Window { get { return UIHandler.Instance.external == null ? null : UIHandler.Instance.external.transform; } }
    static bool BookOpen { get { return Window != null && Window.gameObject.name == "CraftingBook"; } }
    static Transform Pane { get { return Window.Find("Offset/ScrollPanel/Scroll View/Content"); } }
    static List<Transform> Lines { get { return Enumerable.Range(0, Pane.childCount).Select(Pane.GetChild).Where(l => l.gameObject.activeSelf).ToList(); } }
    static List<CraftingPanel> Rows { get { return Lines.Select(l => l.GetComponent<CraftingPanel>()).Where(p => p != null).ToList(); } }
    static List<Transform> Bars { get { return Lines.Where(l => l.gameObject.name == "Bar").ToList(); } }
    static string Label(Transform button) { return (button.GetComponent<TextMeshProUGUI>() ?? In(button).Find("Label").GetComponent<TextMeshProUGUI>()).text; }
    static Transform In(Transform line) { return line.Find("Press") ?? line; }
    static string Heads { get { return string.Join("|", Bars.Select(Label).ToArray()); } }
    static CraftingPanel Row(string recipe) { return Rows.FirstOrDefault(r => r.name.EndsWith(" - " + recipe)); }
    static Transform Body(string recipe) { return Row(recipe).buyButton.transform.parent; }
    static void Press(Transform button) { In(button).GetComponent<Button>().onClick.Invoke(); }
    static void Go(string recipe) { Press(Body(recipe).Find("Go")); }
    static Toggle Switch(string name) { return Window.Find("Offset/Filter/" + name).GetComponent<Toggle>(); }
    static void Search(string words)
    {
        Window.Find("Offset/Filter/Filter/SearchInput").GetComponent<SunHavenInputField>().text = words;
        Time.unscaledTime += 1f;
        Call(plugin, "Update");
    }
    static string Said { get { return NotificationStack.Instance.shown.LastOrDefault(); } }

    static void NoSpoilers()
    {
        World();
        FromBag();
        Is(BookOpen, true, "opens from the bag");
        Is(UIHandler.InventoryOpen, false, "in its place");
        Is(Heads, "Nothing here. Search finds every recipe you know.", "no station, no recipes");
        Search("bar");
        Is(Rows.Count, 0, "not by search either");

        World();
        Live(FurnaceId);
        FromBag();
        Search("copper bar");
        Is(Row("Copper Bar") != null, true, "a station around the player");
        Is(Row("Copper Bar (Alchemy)"), null, "but not what one never seen makes");
        Search("gold");
        Is(Rows.Count, 0, "nor names it doesn't know");
        Search("");
        Is(Rows.Any(r => r.name.Contains("Adamant")), false, "nor locked recipes");
        Is(Heads.Contains("Stations"), true, "it makes a station");
        Search("iron pickaxe");
        Item(3102, "Iron Pickaxe");
        Search("iron pickaxe");
        Is(Label(Body("Iron Pickaxe").Find("Go")) + ", " + Body("Iron Pickaxe").Find("Where").GetComponent<TextMeshProUGUI>().text, "How to make it, Anvil, not made yet", "whose recipes show too");
        Go("Iron Pickaxe");
        Is(Row("Anvil") != null, true, "and which leads to how to make it");

        World();
        Place(3, FurnaceId);
        FromBag();
        Is(Rows.Count, 0, "a town's own furnace");
        var town = Live(FurnaceId);
        town.Interact(0);
        UIHandler.Instance.CloseExternalUI();
        Object.scene.Clear();
        World(true);
        FromBag();
        Search("copper bar");
        Is(Row("Copper Bar") != null, true, "is known once used, after a restart too");
        Go("Copper Bar");
        Is(Said, "You used the Furnace somewhere else, not on a farm of yours", "said");
    }

    static void ARow()
    {
        World();
        Live(FurnaceId);
        Hold(CopperOre, 2);
        Hold(Log, 1200);
        var far = CraftFromAnyFarm.Plugin.far = new Inventory();
        far.SetSlots(new SlotItemData(new NormalItem(CopperOre), 9, 0, null));
        FromBag();
        Search("bar");
        var row = Row("Copper Bar");
        Is(row.outputTMP.text + row.outputImage.Item.ID(), "Copper Bar" + CopperBar, "what it makes");
        Is(row.input1Image.Item.ID() + " " + row.input1Image.disabled + row.input1Image.Amount, CopperOre + " False3", "what it takes, far chests counted");
        Is(row.input3Image.Item.ID() + row.input3Image.CanHover.ToString(), "0False", "nothing where it takes no more");
        Is(row.buyButton.gameObject.activeSelf || row.craftTimeTMP.gameObject.activeSelf, false, "nothing to craft at a station that doesn't have it");
        Is(Row("Iron Bar").input1Image.disabled, true, "what is missing");
        Hold(CopperOre, 0);
        ChestManager.inventories.Clear();
        CraftFromAnyFarm.Plugin.far = null;
        FromBag();
        Search("Copper Bar");
        Is(Row("Copper Bar").input1Image.disabled, true, "counted anew on opening");
    }

    static void Filters()
    {
        World(false, "[List]\nGroup = None\n");
        Place(2, TableId);
        Live(FurnaceId);
        Hold(CopperOre, 50);
        Hold(Log, 1);
        FromBag();
        Is(Rows.First().name, "Recipe 1200 - Copper Bar", "makeable first");
        Is(Rows.Count, 30, "a batch at a time");
        Is(Bars.Select(Label).Last().StartsWith("Show "), true, "with the rest a click away");
        Press(Bars.Last());
        Is(Rows.Count > 30, true, "more");
        Switch("Can make now").isOn = true;
        Is(string.Join(",", Rows.Select(r => r.name).ToArray()), "Recipe 1200 - Copper Bar", "only what can be made");
        Switch("Can make now").isOn = false;
        Player.Instance.QuestList.Add("TrackAnything recipe Recipe 9352 - Anvil", new Quest());
        Switch("Tracked").isOn = true;
        Is(string.Join(",", Rows.Select(r => r.name).ToArray()), "Recipe 9352 - Anvil", "only what is tracked");
        Switch("Tracked").isOn = false;
        RecipeHider.Plugin.hidden.Add("Recipe 1200 - Copper Bar");
        FromBag();
        Is(Row("Copper Bar"), null, "what stations hide");
        Search("copper bar");
        Is(Row("Copper Bar") != null, true, "but not from a search");
        Search("");
        var all = Rows.Count;
        Switch("Not eaten yet").isOn = true;
        Is(Rows.Count > 0 && !Rows.Any(r => r.name.Contains("Anvil") || r.name.Contains("Bar")), true, "food with a bonus alone");
        for (var id = 0; id < 40000; id++) GameSave.Instance.CurrentSave.characterData.FoodStats[id] = 1;
        FromBag();
        Is(Rows.Count, 0, "gone once eaten");
        Switch("Not eaten yet").isOn = false;
        Is(Rows.Count, all, "back");
        Switch("Show hidden").isOn = true;
        Is(Row("Copper Bar") != null, true, "or with the switch");

        Press(Window.Find("Offset/Group"));
        Is(Heads.Contains("Furniture"), false, "furniture is off at first");
        Is(Rows.Count(r => r.name.EndsWith("Pickaxe") || r.name.EndsWith("Axe") || r.name.EndsWith("Hoe") || r.name.EndsWith("Can")) <= 5, true, "a few of each kind");
        Is(Row("Copper Bar") != null, true, "so none is buried");
        var first = Label(Bars[0]);
        Press(Bars[0]);
        Is(Label(Bars[0]), "+" + first.Substring(1), "a section folds");
        FromBag();
        Is(Label(Bars[0])[0], '+', "and stays so");
        Press(Bars[0]);
        Is(Label(Bars[0]), first, "and unfolds");
        Switch("Materials").isOn = false;
        Is(Heads.Contains("Materials"), false, "a kind less");
        Switch("Materials").isOn = true;

        Press(Window.Find("Offset/Group"));
        Is(Bars.Select(Label).Any(l => l.StartsWith("- Furnace (")), true, "by station");
        Press(Window.Find("Offset/Group"));
        Is(Bars.Count, 1, "one list");
        Press(Window.Find("Offset/Sort"));
        Is(Label(Window.Find("Offset/Sort")), "Sort: name", "another order");
        var names = Rows.Select(r => r.outputTMP.text).ToList();
        Is(names.SequenceEqual(names.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)), true, "by name");
        for (var i = 0; i < 4; i++) Press(Window.Find("Offset/Sort"));
        Is(Label(Window.Find("Offset/Sort")), "Sort: makeable first", "all the way round");
        var kept = File.ReadAllText(Path.Combine(Path.Combine(Directory.GetCurrentDirectory(), "config"), CraftingBook.Plugin.Id + ".cfg"));
        Is(kept.Contains("Group = None"), true, "remembered");

        Search("copper ore");
        Is(Row("Copper Bar") != null, true, "search by what it takes");
    }

    static void Going()
    {
        World();
        var furnace = Live(FurnaceId);
        FromBag();
        Search("copper bar");
        var book = Window;
        Go("Copper Bar");
        Is(ReferenceEquals(UIHandler.Instance.external, furnace.Ui.window), true, "the station opens right there");
        Is(furnace.Ui.sortByInput.text, "Copper Bar", "at the recipe");
        Is(book.gameObject.activeSelf, false, "the book is closed");
        UIHandler.Instance.CloseExternalUI();
        furnace.Ui.sortByInput.SetTextWithoutNotify("");
        furnace.Interact(0);
        Is(furnace.Ui.sortByInput.text, "", "only that once");

        World();
        Place(2, FurnaceId, 60, 120);
        Place(1, FurnaceId, 6, 6);
        FromBag();
        Search("copper bar");
        Is(Body("Copper Bar").Find("Where").GetComponent<TextMeshProUGUI>().text, "Furnace, Nel'Vari", "on another farm");
        Go("Copper Bar");
        Is(QuestGuide.Plugin.led, "Make Copper Bar|Use the Furnace|-|NelvariFarm|10|28.28", "an arrow leads there");
        Is(BookOpen, false, "closed");
        QuestGuide.Plugin.can = false;
        FromBag();
        Search("copper bar");
        Go("Copper Bar");
        Is(Said, "The Furnace is on your farm in Nel'Vari", "or it is said");

        World();
        Hold(FurnaceId, 1);
        FromBag();
        Search("copper bar");
        Go("Copper Bar");
        Is(Said, "Your Furnace isn't placed: it is in your bag or a chest", "not placed");
        Press(Window.Find("Offset/ExitButton (1)"));
        Is(Window, null, "its X closes it");
    }

    static Recipe Copper(int ore = 3)
    {
        return new Recipe
        {
            name = "Recipe 1200 - Copper Bar", hoursToCraft = 0.5f, output2 = new SerializedItemDataNamedAmount { id = CopperBar, amount = 1 },
            input2 = new List<SerializedItemDataNamedAmount> { new SerializedItemDataNamedAmount { id = CopperOre, amount = ore } },
        };
    }

    // The furnace as the game would build it, which knows its recipes.
    static void Furnaces(bool list = false)
    {
        var like = new CraftingTable { id = FurnaceId };
        if (list) like.FromList(new RecipeList { craftingRecipes = new List<Recipe> { Copper() } });
        else like.Knows(new List<Recipe> { Copper() });
        PSS.Database.items[FurnaceId] = new ItemData { id = FurnaceId, useItem = new Placeable { _decoration = like } };
    }

    // Minutes the clock is at, as the game stamps a queue.
    static float Clock { get { var at = DayCycle.Instance.Time; return at.Minute + at.Hour * 60 + at.Day * 24 * 60 + at.Year * 28 * 24 * 60; } }
    static CraftingTableData Queue(float started, int crafts, params int[] done)
    {
        return new CraftingTableData
        {
            timeStart = Clock - started,
            items = Enumerable.Range(0, crafts).Select(i => new ItemCraftInfo { item = new NormalItem(CopperBar), amount = 1, craftTime = 30f }).ToList(),
            completeItems = done.Select(i => new ItemAmount { item = new NormalItem(i), amount = 2 }).ToList(),
        };
    }
    static DecorationPositionData Far(ushort x, CraftingTableData queue = null)
    {
        Place(2, FurnaceId, x, 0, queue == null ? null : ZeroFormatterSerializer.Serialize(queue));
        return GameSave.Instance.CurrentWorld.Decorations[2].Values.Last();
    }
    static string State(DecorationPositionData place)
    {
        CraftingTableData data = null;
        if (!Wish.Decoration.DeserializeMeta(place.meta, ref data)) return "nothing";
        return (Clock - data.timeStart) + ": " + data.items.Count + " / " + string.Join(",", data.completeItems.Select(i => i.item.ID() + "x" + i.amount).ToArray());
    }
    static int Held(int id) { return Player.Instance.Inventory.GetAmount(id); }
    static void Make(string recipe, int amount)
    {
        var row = Row(recipe);
        var button = amount == 1 ? row.buyButton : amount == 5 ? row.buy5Button : row.buy20Button;
        if (button.gameObject.activeSelf && button.interactable) button.onClick.Invoke();
    }
    static void Works() { Press(Window.Find("Offset/Works")); }
    static string WorksLabel { get { return Label(Window.Find("Offset/Works")); } }
    static void Tick()
    {
        Time.unscaledTime += 2f;
        Call(plugin, "Update");
    }

    static void CraftingHere()
    {
        World();
        var furnace = Live(FurnaceId);
        furnace.Knows(new List<Recipe> { Copper() });
        Hold(CopperOre, 17);
        FromBag();
        Search("copper bar");
        var row = Row("Copper Bar");
        Is(row.craftTimeTMP.text + " " + row.craftTimeTMP.gameObject.activeSelf, "30 minutes True", "how long it takes");
        Is(row.buyButton.interactable + " " + row.buy5Button.interactable + " " + row.buy20Button.interactable, "True True False", "as many as there is ore for");
        Is(Body("Copper Bar").Find("Go").gameObject.activeSelf, false, "in place of the way there");
        Make("Copper Bar", 5);
        Is(furnace.Data.items.Count + " " + Held(CopperOre), "5 2", "crafts at the station");
        Is(BookOpen, true, "without leaving the book");
        Is(Said, "Crafting 5 Copper Bar: Furnace, Sun Haven", "said where");
        Is(Row("Copper Bar").buyButton.interactable, false, "the row follows");
        Is(WorksLabel, "Making 1", "and so does the button below");

        World();
        Live(FurnaceId).Asks(true);
        FromBag();
        Search("copper bar");
        Is(Row("Copper Bar").buyButton.gameObject.activeSelf, false, "one that needs a friend is used in person");
    }

    static void CraftingFar()
    {
        foreach (var list in new[] { false, true })
        {
            World();
            Furnaces(list);
            var busy = Far(6, Queue(70f, 3));
            var idle = Far(12);
            Hold(CopperOre, 17);
            FromBag();
            Search("copper bar");
            Make("Copper Bar", 5);
            Is(Held(CopperOre), 2, "paid once");
            Is(State(busy), "10: 3 / 1200x1,1200x1", "what got done meanwhile stays, the running one keeps its start");
            Is(State(idle), "0: 3 / ", "the idle one gets more and starts now");
            Is(Said, "Crafting 5 Copper Bar: Furnace, Nel'Vari", "said where");
        }

        World();
        Furnaces();
        var place = Far(6, Queue(10f, 1));
        var before = place.meta;
        Hold(CopperOre, 3);
        FromBag();
        Search("copper bar");
        ZeroFormatterSerializer.loses = true;
        Make("Copper Bar", 1);
        Is(ReferenceEquals(place.meta, before) + " " + Held(CopperOre), "True 3", "a save that can't be read back is never written, and what was paid comes back");
        ZeroFormatterSerializer.loses = false;

        World();
        Furnaces();
        Far(6);
        Hold(CopperOre, 30);
        GameManager.Multiplayer = true;
        FromBag();
        Search("copper bar");
        Is(Row("Copper Bar").buyButton.gameObject.activeSelf, false, "online, others may stand there");
        GameManager.Multiplayer = false;
    }

    static void Collecting()
    {
        World();
        Furnaces();
        var furnace = Live(FurnaceId);
        furnace.Finish(CopperBar, 2);
        furnace.Finish(IronBar, 4);
        furnace.bonus = 1;
        var far = Far(6, Queue(40f, 3, IronBar));
        FromBag();
        Is(WorksLabel, "<color=" + Green + ">Done: 4</color>, making 1", "what waits shows at once");
        Works();
        Is(Rows.Count + " " + Heads, "5 Take all that is done", "a row for each");
        var making = Rows.Last();
        Is(making.outputTMP.text + " " + making.craftTimeTMP.text, "Copper Bar 50 minutes", "with the time left");
        DayCycle.Instance.Time = DayCycle.Instance.Time.AddMinutes(5);
        Tick();
        Is(making.craftTimeTMP.text, "45 minutes", "which counts down");
        Press(Rows[0].buyButton.transform.parent.Find("Take"));
        Is(Held(CopperBar) + " " + furnace.gold + " " + furnace.Data.completeItems.Count, "3 5 1", "one kind, with its bonus, the rest stays");
        Is(Pickup.ground.Count, 0, "none on the ground");
        Is(furnace.Opening, false, "the station is free again");
        Press(Bars[0]);
        Is(Held(CopperBar) + " " + Held(IronBar), "4 7", "all of it, from far too");
        Is(State(far), "15: 2 / ", "which only keeps what it is making");
        Is(Rows.Count, 1, "one left");
        DayCycle.Instance.Time = DayCycle.Instance.Time.AddMinutes(60);
        Tick();
        Is(WorksLabel + " " + Rows.Count, "Back to recipes 1", "done while looking");
        Works();
        Is(WorksLabel, "<color=" + Green + ">Done: 1</color>", "back");

        World();
        Furnaces();
        Is(CraftingBook.Plugin.Finished(), null, "none finished");
        furnace = Live(FurnaceId);
        furnace.Finish(CopperBar, 2);
        far = Far(6, Queue(40f, 3, IronBar));
        Is(CraftingBook.Plugin.Finished()[0] + " " + CraftingBook.Plugin.Finished()[2], "2 " + CopperBar, "for What To Do");
        CraftingBook.Plugin.TakeFinished();
        Is(Held(CopperBar) + " " + Held(IronBar) + " " + State(far), "3 2 10: 2 / ", "all of it at once, without the book");
        Is(CraftingBook.Plugin.Finished(), null, "and gone at once");

        World();
        furnace = Live(FurnaceId);
        furnace.Finish(CopperBar, 2);
        furnace.Finish(IronBar, 4);
        furnace.breaksBefore = CopperBar;
        FromBag();
        Works();
        Press(Rows.First(r => r.outputTMP.text == "Copper Bar").buyButton.transform.parent.Find("Take"));
        Is(string.Join(",", furnace.Data.completeItems.Select(i => i.item.ID() + "x" + i.amount).OrderBy(i => i).ToArray()) + " " + Held(CopperBar), "1200x2,1201x4 0", "what didn't arrive goes back");
        furnace.breaksBefore = 0;

        World();
        furnace = Live(FurnaceId);
        furnace.Finish(CopperBar, 2);
        furnace.breaksAfter = CopperBar;
        FromBag();
        Works();
        Press(Rows[0].buyButton.transform.parent.Find("Take"));
        Is(furnace.Data.completeItems.Count + " " + Held(CopperBar), "0 2", "and what did isn't doubled");

        World();
        Live(FurnaceId).Finish(CopperBar, 2);
        Player.Instance.Inventory.SetSlots(new SlotItemData(new NormalItem(Log), 9, 0, null));
        FromBag();
        Works();
        Press(Rows[0].buyButton.transform.parent.Find("Take"));
        Is(string.Join(",", Pickup.ground.ToArray()), "1200x2", "a full bag drops it at the player's feet");
    }

    static string Ideas()
    {
        Time.unscaledTime += 6f;
        return string.Join("|", CraftingBook.Plugin.Ideas().Select(i => string.Join(", ", i)).ToArray());
    }

    static void Idling()
    {
        const string Bar = "Recipe 1200 - Copper Bar";
        World();
        Furnaces();
        ChestTerminal.Plugin.ideas.Add(new[] { Bar, "200", "Sells for more" });
        Is(Ideas(), "", "no station for it");
        var busy = Far(6, Queue(10f, 30));
        Hold(CopperOre, 300);
        Hold(Log, 99);
        Is(Ideas(), "", "none with time for it");
        var idle = Far(12);
        Is(Ideas(), Bar + ", 1200, 100, 100, Sells for more. Furnace in Nel'Vari is idle. Takes 300 Copper Ore, 100 Wood Log, 50 hours.", "days of it for the one that is idle, as far as the ore goes");
        plugin.Config.Bind("Stations", "Days to queue", 3).Value = 1;
        Is(Ideas().StartsWith(Bar + ", 1200, 48, 48,"), true, "or the one day asked for");
        CraftingBook.Plugin.MakeIdea(Bar, 24);
        Is(State(busy) + State(idle), "10: 30 / 0: 24 / ", "each where it is done first");
        Is(Held(CopperOre), 300 - 72, "and paid");
        Is(Said, "Crafting 24 Copper Bar: Furnace, Nel'Vari", "said where");
        Is(Ideas(), "", "until it is nearly done");
        DayCycle.Instance.Time = DayCycle.Instance.Time.AddHours(11);
        Is(Ideas().Contains("Furnace in Nel'Vari is "), true, "then again");
        Hold(CopperOre, 5);
        Is(Ideas().StartsWith(Bar + ", 1200, 1, 1,"), true, "as many as there is for");
        FromBag();
        Works();
        Is(Bars.Select(b => Label(b)).Last(), "Stations with time to spare could make (1)", "in the book too");
        Is(Rows.Last().outputTMP.text + " " + Label(Rows.Last().buyButton.transform.parent.Find("Make")), "Copper Bar Make 1", "with its button");
        World();
        Furnaces();
        ChestTerminal.Plugin.ideas.Clear();
        ChestTerminal.Plugin.ideas.Add(new[] { Bar, "2", "Goes into a quest" });
        var at = Far(6);
        Hold(CopperOre, 300);
        Hold(Log, 99);
        Time.unscaledTime += 6f;
        CraftingBook.Plugin.MakeIdeas();
        Is(State(at), "0: 2 / ", "all at once");
        ChestTerminal.Plugin.ideas.Insert(0, new[] { "gone", "1", "" });
        Is(Ideas().Contains("gone"), false, "a recipe it doesn't know");

        // A chest just placed has no slots until it has loaded.
        ChestManager.inventories.Add(new Inventory().Fresh());
        ChestManager.inventories.Add(null);
        Hold(CopperOre, 30);
        Is(Ideas().StartsWith(Bar), true, "a chest still loading is passed over");
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown.Any(s => s.Contains("is off")), false, "and the book stays on");
        ChestManager.inventories.Clear();
    }

    static void Tracking()
    {
        World();
        Live(FurnaceId).Knows(new List<Recipe> { Copper() });
        FromBag();
        Search("copper bar");
        var button = Body("Copper Bar").Find("Track");
        Press(button);
        Is(TrackAnything.Plugin.log.Single(), "Recipe 1200 - Copper Bar|Copper Bar|1100x3,2002x1|Furnace|2playerfarm", "tracked with what it takes and where");
        Is(Label(button), "Stop", "and the other way round");
        Press(button);
        Is(TrackAnything.Plugin.log.Count + Label(button), "0Track", "off again");
    }

    static Recipe Of(string name, int output, params int[] needs)
    {
        return new Recipe
        {
            name = name, hoursToCraft = 0.5f, output2 = new SerializedItemDataNamedAmount { id = output, amount = output == Tree ? 2 : 1 },
            input2 = Enumerable.Range(0, needs.Length / 2).Select(i => new SerializedItemDataNamedAmount { id = needs[2 * i], amount = needs[2 * i + 1] }).ToList(),
        };
    }

    static string Do(string recipe, string button) { var found = Body(recipe).Find(button); return found ? Label(found) + (found.GetComponent<Button>().interactable ? "" : " (off)") : "none"; }

    static void Parts()
    {
        World();
        Live(FurnaceId).Knows(new List<Recipe> { Of("Recipe 1200 - Copper Bar", CopperBar, CopperOre, 3, Log, 1), Of("Recipe 9352 - Anvil", AnvilId, CopperBar, 4) });
        Hold(CopperOre, 9);
        Hold(Log, 40);
        FromBag();
        Search("anvil");
        Is(Do("Anvil", "Parts") + " " + Row("Anvil").buyButton.gameObject.activeSelf, "Make the parts False", "in place of buttons that can't be used");
        Search("copper bar");
        Is(Do("Copper Bar", "Parts"), "none", "not where nothing is lacking");
        Search("anvil");
        Press(Body("Anvil").Find("Parts"));
        Is(string.Join(",", Rows.Select(r => r.name).ToArray()), "Recipe 9352 - Anvil,Recipe 1200 - Copper Bar,Gather 1100", "itself, what to make, what to gather");
        Is(Heads, "To make first (1)|To gather (1)", "in sections");
        Is(Do("Anvil", "Make"), "Parts missing (off)", "itself later");
        Is(Do("Copper Bar", "Make"), "Make 3 of 4", "as many as there is ore for");
        Is(Row("Copper Bar").input1Image.Amount, 12, "for all of them");
        Is(Rows.Last().buyButton.transform.parent.Find("Where").GetComponent<TextMeshProUGUI>().text, "You have 9 of 12\nfor Copper Bar", "and what for");
        Press(Body("Copper Bar").Find("Make"));
        Is(Held(CopperOre), 0, "made");
        Is(Heads, "On its way (1)|To make first (1)|To gather (1)", "what is being made counts");
        Is(Do("Copper Bar", "Make"), "Parts missing (off)", "one is left");
        Hold(CopperBar, 4);
        Works();
        Is(Heads.Contains("To make first"), false, "back in the list");
        Is(Row("Anvil") != null, true, "where it was");

        World();
        Live(FurnaceId).Knows(new List<Recipe> { Of("Recipe 1200 - Copper Bar", CopperBar, CopperOre, 3, Log, 1) });
        Live(AnvilId);
        FromBag();
        Item(3101, "Copper Pickaxe");
        Search("copper pickaxe");
        Row("Copper Pickaxe").input1Image.onPointerDown();
        Is(Heads, "To make first (1)|To gather (2)", "a click on an ingredient does the same");
        Is(Do("Copper Bar", "Make"), "Parts missing (off)", "nothing there");
        Press(Window.Find("Offset/Group"));
        Is(Label(Window.Find("Offset/Group")) + Row("Copper Bar").input1Image.Amount, "Crafts: 5105", "for several");
        Press(Rows.Last().buyButton.transform.parent.Find("Guide"));
        Is(QuestGuide.Plugin.led, "2002 35", "guided to what is lacking");
        Is(Window, null, "out of the way");
        FromBag();
        Is(Heads.Contains("To gather"), false, "forgotten the next time");
    }

    static QuestBundle Asks(string name, int id, int amount)
    {
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = id, amount = amount });
        var asset = new QuestAsset { questName = name };
        asset.itemRequirements.Add(need);
        return Player.Instance.QuestList.Add(name, new Quest { questAsset = asset });
    }

    static void ForQuests()
    {
        World();
        Live(FurnaceId).Knows(new List<Recipe> { Of("Recipe 1200 - Copper Bar", CopperBar, CopperOre, 3, Log, 1) });
        var log = Player.Instance.QuestList;
        QuestBundle bar = Asks("Bar", CopperBar, 2), ore = Asks("Ore", CopperOre, 2), iron = Asks("Anything", 9999, 1);
        System.Func<QuestBundle, bool> has = b => { var at = b.questPanel.transform.Find(CraftingBook.Plugin.QuestName); return at && at.gameObject.activeSelf; };
        log.Refresh();
        Is(has(bar) + " " + has(ore) + " " + has(iron), "True False False", "only for what can be made");
        Press(bar.questPanel.transform.Find(CraftingBook.Plugin.QuestName));
        Is(Rows[0].name, "Recipe 1200 - Copper Bar", "opens its recipe");
        Is(Heads, "To gather (2)", "with what it lacks");
        UIHandler.Instance.CloseExternalUI();
        var searches = Object.searches;
        log.Refresh();
        Is(Object.searches, searches, "doesn't look around every time");
        Hold(CopperBar, 2);
        log.Refresh();
        Is(has(bar), false, "gone once it is there");
        var tracked = Asks("TrackAnything recipe Recipe 1200 - Copper Bar", CopperBar, 1);
        tracked.complete = true;
        log.Refresh();
        Is(has(tracked), true, "a tracked recipe, all its parts there");
        Press(tracked.questPanel.transform.Find(CraftingBook.Plugin.QuestName));
        Is(Rows[0].name, "Recipe 1200 - Copper Bar", "opens it");
        UIHandler.Instance.CloseExternalUI();
        Hold(CopperBar, 1);
        bar.questPanel.gameObject.SetActive(false);
        log.Refresh();
        bar.questPanel.gameObject.SetActive(true);
        Is(has(bar), false, "not worked out while the log is closed");
        log.Refresh();
        Is(has(bar), true, "back");
        var scenes = SceneSettingsManager.Instance;
        SceneSettingsManager.Instance = null;
        Time.unscaledTime += 20f;
        log.Refresh();
        SceneSettingsManager.Instance = scenes;
        Call(plugin, "Update");
        Is(Said, "Crafting Book: the quests' craft buttons is off, the game changed", "told");
        FromBag();
        Is(Window != null, true, "the book itself goes on");
    }

    static void FromStation()
    {
        World();
        var furnace = Live(FurnaceId);
        var table = Live(TableId);
        table.Interact(0);
        Press(table.Ui.sortByInput.transform.parent.Find(CraftingBook.Plugin.ButtonName));
        Is(BookOpen, true, "the book opens from a station");
        UIHandler.Instance.CloseExternalUI();
        table.Interact(0);
        table.Ui.sortByInput.SetTextWithoutNotify("Copper Bar");
        table.Initialize(false);
        var found = table.Ui.craftingPane.Find(CraftingBook.Plugin.ElsewhereName);
        Is(Label(found), "Copper Bar: made at Furnace", "a search says which station has it");
        Press(found);
        Is(ReferenceEquals(UIHandler.Instance.external, furnace.Ui.window), true, "and opens it");
        Is(furnace.Ui.sortByInput.text, "Copper Bar", "at the recipe");
    }

    static void Breaking()
    {
        World();
        Live(FurnaceId);
        PSS.Database.items[TableId] = new ItemData();
        FromBag();
        Is(Window, null, "no window to copy");
        Call(plugin, "Update");
        Is(Said, "Crafting Book: the crafting book is off, the game changed", "told once");
        World();
        Live(FurnaceId);
        FromBag();
        SceneSettingsManager.Instance = null;
        FromBag();
        Is(Window, null, "one that breaks while open closes");
        World();
        UIHandler.Instance = new UIHandler();
        new TextMeshProUGUI { font = new TMP_FontAsset() }.transform.SetParent(UIHandler.Instance._inventoryUI.transform, false);
        UIHandler.Instance.OpenInventory();
        Is(UIHandler.InventoryOpen, true, "the bag opens whatever happens");
    }

    static int Main()
    {
        NoSpoilers();
        ARow();
        Filters();
        Going();
        CraftingHere();
        CraftingFar();
        Collecting();
        Tracking();
        Idling();
        Parts();
        ForQuests();
        FromStation();
        Breaking();
        return Done();
    }
}
