using System.Collections.Generic;
using PSS;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using static Testing;

namespace HiccupsQOLFixes.Features
{
    // The other mod's tooltip, as it is in 1.2.1.
    static class MuseumTooltip
    {
        internal static string status;
        static string Status(int id) { return status; }
        internal static string Ask() { return Status(0); }
    }
}

namespace GiftNotes
{
    // As our own Gift Notes offers it.
    public static class Plugin
    {
        internal static Dictionary<int, string> liked = new Dictionary<int, string>();
        public static Dictionary<int, string> LikedBy()
        {
            if (liked == null) throw new System.InvalidOperationException("gifts");
            return new Dictionary<int, string>(liked);
        }
    }
}

namespace ChestTerminal
{
    // As our own Chest Terminal offers it.
    public static class Plugin
    {
        internal static HashSet<int> spare = new HashSet<int>();
        public static HashSet<int> Overstocked()
        {
            if (spare == null) throw new System.InvalidOperationException("spare");
            return new HashSet<int>(spare);
        }
        internal static Dictionary<int, int> gear = new Dictionary<int, int>();
        public static Dictionary<int, int> GearNeeds() { return gear; }
        public static string DishLine(int id) { return id == 11059 ? "Coffee" : null; }
        public static string KeepLine(int id) { return spare.Contains(id) ? "<b>Keep:</b> 30" : null; }
    }
}

namespace QuestGuide { static class Plugin { public static int MineFloor(int item) { return item == 1100 ? 8 : 0; } } }

static class Test
{
    const int Wheat = 11, Corn = 12, Fish = 13, Rock = 14;
    const int Crops = 901, Tank = 902, Bench = 903;
    const short Museum = 5, Aquarium = 6, Farm = 7;
    static ItemMarks.Plugin plugin;
    static WorldData world;

    static Slot Takes(int item, int count, bool single = false)
    {
        return new Slot { onlyAcceptSpecificItem = true, onlyAcceptSingleItem = single, numberOfItemToAccept = count, serializedItemToAccept = new SerializedItemData { id = item } };
    }

    static ItemData Display(string progress, BundleType type, params Slot[] slots)
    {
        var panel = new GameObject("Panel").transform;
        foreach (var slot in slots) slot.transform.SetParent(panel, false);
        var inventory = new Inventory();
        inventory.SetPanel(panel);
        return new ItemData { useItem = new Placeable { _decoration = new HungryMonster { bundleType = type, sellingInventory = inventory, progressTokenWhenFull = new Progress { progressID = progress } } } };
    }

    static SceneSettings Scene(string name, params int[] ids)
    {
        return new SceneSettings { sceneName = name, prePlacedDecorations = new List<int>(ids).ConvertAll(i => new DecorationSpot { id = i }) };
    }

    static void Start()
    {
        plugin = Launch<ItemMarks.Plugin>(ItemMarks.Plugin.Id);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        Object.scene.Clear();
        Decoration.saved.Clear();
        Time.unscaledTime = 100f;
        GameSave.Instance = new GameSave { CurrentWorld = world = new WorldData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        var scenes = SceneSettingsManager.Instance.sceneDictionary;
        scenes[Museum] = Scene("CulturalMuseum", Crops, Bench, Crops);
        scenes[Aquarium] = Scene("Aquarium", Tank);
        scenes[Farm] = Scene("2playerfarm", 999);
        Database.asked.Clear();
        Database.silent.Clear();
        Database.items.Clear();
        var unused = Takes(Rock, 1);
        unused.gameObject.SetActive(false);
        Database.items[Crops] = Display("CropsBundle", BundleType.MuseumBundle, unused, Takes(Wheat, 10), Takes(Corn, 5, true));
        Database.items[Tank] = Display("TankBundle", BundleType.MuseumBundle, Takes(Fish, 1));
        Database.items[Bench] = new ItemData();
    }

    static void Tick(int times = 6)
    {
        for (var i = 0; i < times; i++)
        {
            Time.unscaledTime += 2f;
            Call(plugin, "Update");
        }
    }

    static void Give(short scene, int display, params int[] slotItemAmount)
    {
        var chest = new ChestData();
        for (var i = 0; i < slotItemAmount.Length; i += 3)
            chest.items[(short)slotItemAmount[i]] = new InventoryItemData { Item = new NormalItem(slotItemAmount[i + 1]), Amount = slotItemAmount[i + 2] };
        var meta = new byte[] { 1 };
        Decoration.saved[meta] = chest;
        Put(scene, display, meta);
    }

    static void Put(short scene, int display, byte[] meta)
    {
        world.Decorations[scene] = new Dictionary<DecorationKey, DecorationPositionData> { { new DecorationKey(), new DecorationPositionData { id = display, meta = meta } } };
    }

    static ItemIcon Icon(int item)
    {
        var icon = new ItemIcon();
        Object.scene.Add(icon);
        icon.Initialize(new NormalItem(item), 1, null, 0);
        return icon;
    }

    static bool Marked(ItemIcon icon)
    {
        var mark = icon.transform.Find(ItemMarks.Plugin.MuseumMark);
        return mark && mark.gameObject.activeSelf;
    }

    static void Marking()
    {
        Start();
        var early = Icon(Wheat);
        Is(Marked(early), false, "nothing known yet");
        Tick();
        Is(string.Join(",", Database.asked.ConvertAll(i => i.ToString()).ToArray()), Crops + "," + Bench + "," + Tank, "each museum decoration read once");
        Is(Marked(early), true, "an icon already on screen");
        Is(Marked(Icon(Corn)) && Marked(Icon(Fish)), true, "new ones, from every display");
        Is(Marked(Icon(Rock)), false, "a slot the display doesn't use");
        var picture = early.transform.Find(ItemMarks.Plugin.MuseumMark).GetComponent<Image>();
        Is(picture.raycastTarget, false, "clicks go through");
        Is(picture.sprite == ItemMarks.Badge.Temple.Sprite, true, "the temple");
        early.Initialize(new NormalItem(Rock), 1, null, 0);
        Is(Marked(early), false, "the icon now shows something else");
        early.Initialize(new NormalItem(Wheat), 1, null, 0);
        Is(Marked(early), true, "and back");
    }

    static void Donating()
    {
        Start();
        var wheat = Icon(Wheat);
        var corn = Icon(Corn);
        Give(Museum, Crops, 1, Wheat, 4, 2, Corn, 1);
        Tick();
        Is(Marked(wheat), true, "four of ten");
        Is(Marked(corn), false, "a slot for one is full with one");
        Give(Museum, Crops, 1, Wheat, 10);
        Tick(1);
        Is(Marked(wheat), false, "all ten");
        Is(Marked(corn), true, "the other is needed");
        GameSave.Instance.world.Add("CropsBundle");
        Tick(1);
        Is(Marked(corn), false, "a finished display wants nothing");
        GameSave.Instance = new GameSave { CurrentWorld = world = new WorldData() };
        Tick(1);
        Is(Marked(wheat) && Marked(corn), true, "another save starts over");
        Put(Farm, Crops, new byte[] { 9 });
        Tick(1);
        Is(Marked(wheat), true, "only the museum's own count");
        Put(Museum, Crops, new byte[0]);
        Tick(1);
        Is(Marked(wheat), true, "a display never touched");
        Put(Museum, Crops, new byte[] { 9 });
        Tick(1);
        Is(Marked(wheat), false, "no guess about one that can't be read");
    }

    static void Tooltip()
    {
        Start();
        HiccupsQOLFixes.Features.MuseumTooltip.status = "\n\n<b>Museum:</b> Already donated";
        Is(HiccupsQOLFixes.Features.MuseumTooltip.Ask(), "", "no text for donated items");
        HiccupsQOLFixes.Features.MuseumTooltip.status = "\n\n<b>Museum:</b> Still needed";
        Is(HiccupsQOLFixes.Features.MuseumTooltip.Ask(), "\n\n<b>Museum:</b> Still needed", "the other stays");
        HiccupsQOLFixes.Features.MuseumTooltip.status = null;
        Is(HiccupsQOLFixes.Features.MuseumTooltip.Ask(), null, "and no text at all");
    }

    static bool Shows(ItemIcon icon, string mark)
    {
        var found = icon.transform.Find(mark);
        return found && found.gameObject.activeSelf;
    }

    static float Top(ItemIcon icon, string mark) { return icon.transform.Find(mark).GetComponent<RectTransform>().anchoredPosition.y; }

    static void ForQuests()
    {
        Start();
        var log = Player.Instance.QuestList = new QuestList();
        var rock = Icon(Rock);
        var wheat = Icon(Wheat);
        Tick();
        Is(Shows(rock, ItemMarks.Plugin.QuestMark), false, "no quest yet");
        var asset = new QuestAsset();
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = Rock });
        need.items2.Add(new SerializedItemDataAmount { id = Wheat });
        asset.itemRequirements.Add(need);
        log.Add("rocks", new Quest { questAsset = asset });
        Tick(1);
        Is(Shows(rock, ItemMarks.Plugin.QuestMark), true, "a new quest marks its items");
        Is(Top(rock, ItemMarks.Plugin.QuestMark), -1f, "alone at the top");
        Is(Top(wheat, ItemMarks.Plugin.QuestMark), -12f, "or under the temple");
        Player.Instance.Inventory.held[Rock] = 9;
        Tick(1);
        Is(Shows(rock, ItemMarks.Plugin.QuestMark), true, "until handed in");
        log.questLog.Clear();
        Tick(1);
        Is(Shows(rock, ItemMarks.Plugin.QuestMark), false, "handed in");
        Is(Marked(wheat), true, "the temple stays");
        log.Add("broken", new Quest());
        Tick(2);
        Is(Told(), "Item Marks: marking what a quest needs is off, the game changed", "told");
        Is(Marked(wheat) && Marked(Icon(Corn)), true, "and only that part");
    }

    static string seen;
    static void Hiccups(ref string description)
    {
        seen = description;
        description = "Crafted at " + description;
    }

    static string Read(ItemIcon icon)
    {
        icon.SetupTooltip();
        icon.Leave();
        return Wish.Tooltip.Instance.description;
    }

    static void Asks(string quest, params int[] itemAmount)
    {
        var asset = new QuestAsset { questName = quest };
        var need = new ItemCollectionQuestRequirement();
        for (var i = 0; i < itemAmount.Length; i += 2) need.items2.Add(new SerializedItemDataAmount { id = itemAmount[i], amount = itemAmount[i + 1] });
        asset.itemRequirements.Add(need);
        Player.Instance.QuestList.Add(quest, new Quest { questAsset = asset });
    }

    static void Why()
    {
        const string Before = "<align=center><size=66%><line-height=64%>", After = "\n</size><line-height=55%></align>";
        Start();
        Wish.Tooltip.Instance = new Wish.Tooltip();
        Player.Instance.QuestList = new QuestList();
        var rock = Icon(Rock);
        Tick(1);
        Is(Read(rock), "item 14", "nothing wants it");
        Asks("Repair: Bench", Rock, 20);
        Asks("Stone Soup", Rock, 2, Rock, 3);
        Tick(1);
        Is(Read(rock), Before + "<b>Needed for:</b> Repair: Bench (20)\nStone Soup (5)" + After + "item 14", "each quest and how many");
        Is(Read(Icon(Corn)), "item 12", "another item");
        var picture = new ItemImage();
        picture.Initialize(new NormalItem(Rock));
        picture.Select();
        Is(Wish.Tooltip.Instance.description.Contains("Repair: Bench (20)"), true, "pictures in crafting and shop windows too");
        Wish.Tooltip.Instance.SetText("", "again");
        Is(Wish.Tooltip.Instance.description.Contains("Repair: Bench (20)"), true, "written again while hovered");
        picture.Deselect();
        Wish.Tooltip.Instance.SetText("", "a skill");
        Is(Wish.Tooltip.Instance.description, "a skill", "not in other tooltips");

        var other = new Harmony("hiccups");
        other.Patch(AccessTools.Method(typeof(Wish.Tooltip), "SetText"), new HarmonyMethod(typeof(Test), "Hiccups"));
        Read(rock);
        other.UnpatchSelf();
        Is(seen, "item 14", "the other mod keeps a text without ours, to write again");
        Is(Wish.Tooltip.Instance.description.EndsWith(After + "Crafted at item 14"), true, "whose lines stand below");

        GameSave.Instance.CurrentSave = new GameSaveData();
        var stew = Plate(21, Raises(StatIncrease.Small));
        Tick(1);
        Is(Read(stew), Before + "<b>Not eaten yet:</b> lasting bonus" + After + "item 21", "the heart says why");
        GameSave.Instance.CurrentSave.characterData.FoodStats[21] = 1;
        Tick(1);
        Is(Read(stew), Before + "<b>Eat more:</b> still a lasting bonus" + After + "item 21", "and that more is worth it");
        rock.item = null;
        Player.Instance.QuestList.questLog.Clear();
        Player.Instance.QuestList.Add("broken", new Quest());
        Tick(1);
        Is(Read(Icon(Rock)), "item 14", "no reason without marks");
    }

    static void Planting()
    {
        Start();
        Wish.Tooltip.Instance = new Wish.Tooltip();
        Player.Instance.QuestList = new QuestList();
        DayCycle.Instance = new DayCycle { Season = Season.Summer };
        DayCycle.Day = 28 + 20;
        ScenePortalManager.ActiveSceneName = "2PlayerFarm";
        var known = ItemInfoDatabase.Instance = ItemInfoDatabase.Instance ?? new ItemInfoDatabase();
        known.allItemSellInfos[12008] = new ItemSellInfo { name = "Pepper Seeds", sellPrice = 120f };
        known.allItemSellInfos[11008] = new ItemSellInfo { name = "Pepper", sellPrice = 240f };
        known.allItemSellInfos[12059] = new ItemSellInfo { name = "Coffee Bean Seeds", sellPrice = 140f };
        known.allItemSellInfos[11059] = new ItemSellInfo { name = "Coffee Bean", sellPrice = 35f };
        known.allItemSellInfos[12030] = new ItemSellInfo { name = "Indiglow Seeds", sellPrice = 0f, orbSellPrice = 14f };
        known.allItemSellInfos[11030] = new ItemSellInfo { name = "Indiglow", sellPrice = 0f, orbSellPrice = 29f };
        known.cropInfos[12008] = new CropInfo { cropStages = new[] { 0, 2, 6 }, seasons = new List<Season> { Season.Spring, Season.Summer } };
        known.cropInfos[12059] = new CropInfo { cropStages = new[] { 0, 2, 7 }, seasons = new List<Season> { Season.Summer, Season.Fall } };
        known.cropInfos[12030] = new CropInfo { cropStages = new[] { 0, 6 }, seasons = new List<Season> { Season.Spring, Season.Summer, Season.Fall, Season.Winter } };
        Icon(12008);
        Tick(1);
        Is(Lines(12008), "<b>Planted today:</b> ripe Summer 26|<b>Earns:</b> about 20 gold a day more than selling the seed", "in time");
        Is(Lines(12059), "<b>Planted today:</b> ripe Summer 27, then every 3 days|<b>Earns:</b> about 6.2 gold a day more than selling the seed|<b>Its crop is needed for:</b> Coffee, not eaten yet", "again and again into fall");
        Is(Lines(12030), "<b>Planted today:</b> ripe Summer 26|<b>Earns:</b> about 2.5 orbs a day more than selling the seed", "in orbs");
        DayCycle.Day = 28 + 24;
        Asks("Stew", 11008, 3);
        Tick(1);
        Is(Lines(12008), "<b>Planted today:</b> won't ripen, 2 days short|<b>Its crop is needed for:</b> Stew (3)", "too late");
        ScenePortalManager.ActiveSceneName = "GreenHouse_Winter";
        Is(Lines(12008).StartsWith("<b>Planted today:</b> out of season, grows in Spring and Summer"), true, "in a winter greenhouse");
        ScenePortalManager.ActiveSceneName = "2PlayerFarm";
        DayCycle.Instance.Season = Season.Winter;
        Is(Lines(12008).StartsWith("<b>Planted today:</b> out of season"), true, "or in winter");
        DayCycle.Instance.Season = Season.Spring;
    }

    static string Lines(int seed)
    {
        return Read(Icon(seed)).Replace("<align=center><size=66%><line-height=64%>", "").Replace("\n</size><line-height=55%></align>item " + seed, "").Replace("\n", "|");
    }

    static void ForGifts()
    {
        Start();
        Wish.Tooltip.Instance = new Wish.Tooltip();
        Player.Instance.QuestList = new QuestList();
        var rock = Icon(Rock);
        var wheat = Icon(Wheat);
        Tick();
        Is(Shows(rock, ItemMarks.Plugin.GiftMark), false, "nobody likes it");
        GiftNotes.Plugin.liked[Rock] = "Lynn (loves)";
        GiftNotes.Plugin.liked[Wheat] = "Anne (likes)";
        Asks("Stone Soup", Wheat, 2);
        Tick(1);
        Is(Shows(rock, ItemMarks.Plugin.GiftMark), true, "a present on it");
        Is(Read(rock).Contains("<b>Gift for:</b> Lynn (loves)"), true, "for whom");
        var place = wheat.transform.Find(ItemMarks.Plugin.GiftMark).GetComponent<RectTransform>().anchoredPosition;
        Is(place.x + " " + place.y, "13 -1", "a third mark starts a second column");
        GiftNotes.Plugin.liked[Rock] = "<color=#8C8C8C>Lynn (loves)</color>";
        Tick(1);
        Is(Read(rock).Contains("<color=#8C8C8C>Lynn (loves)</color>"), true, "had a gift today");
        GiftNotes.Plugin.liked = null;
        Tick(2);
        Is(Shows(rock, ItemMarks.Plugin.GiftMark), false, "Gift Notes broke");
        Is(Told(), "Item Marks: marking gifts is off, the game changed", "told");
        Is(Marked(wheat), true, "the rest stays");
        GiftNotes.Plugin.liked = new Dictionary<int, string>();
    }

    static void ToSell()
    {
        Start();
        Wish.Tooltip.Instance = new Wish.Tooltip();
        Is(ItemMarks.Plugin.MuseumWants(), null, "the museum isn't read yet");
        Give(Museum, Crops, 1, Wheat, 7);
        var rock = Icon(Rock);
        ChestTerminal.Plugin.spare.Add(Rock);
        Tick();
        var takes = ItemMarks.Plugin.MuseumSlots().ConvertAll(s => s.Key + ":" + string.Join("/", System.Array.ConvertAll(s.Value, v => v.ToString())));
        Is(takes.Contains("CropsBundle:" + Crops + "/1/" + Wheat + "/10"), true, "each slot of a display: " + string.Join(" ", takes.ToArray()));
        var picture = new GameObject("picture").transform;
        ItemMarks.Plugin.Heart(picture, true);
        ItemMarks.Plugin.Heart(picture, false);
        Is(picture.Find(ItemMarks.Plugin.FoodMark).gameObject.activeSelf, false, "a heart on another list, and off");
        var wants = ItemMarks.Plugin.MuseumWants();
        Is(wants[Wheat] + " " + wants[Corn] + " " + wants.ContainsKey(Rock), "3 1 False", "what the museum lacks");
        Is(Shows(rock, ItemMarks.Plugin.SpareMark) && !Shows(Icon(Corn), ItemMarks.Plugin.SpareMark), true, "a coin on what can go");
        Is(Read(rock).Contains("<b>Keep:</b> 30"), true, "and how many to keep");
        // A lasting key for floors 21 to 30: ten gates and the treasure room's.
        foreach (var gate in new[] { "21", "22", "30A" }) GameSave.Instance.world.Add("minesUnlock" + gate);
        Is(Read(Icon(1100)).Contains("<b>Most in the mines:</b> floor 8 of those open to you"), true, "where an ore is, as Quest Guide knows");
        Is(Read(Icon(1253)).Contains("<b>Mine gates:</b> 8 still to open for good, floors 21 to 30"), true, "how many of a key");
        Is(Read(Icon(1253)).Contains("<b>Locked chests:</b> 6 still to open"), true, "chests it opens too");
        ChestTerminal.Plugin.spare = null;
        Tick(2);
        Is(Shows(rock, ItemMarks.Plugin.SpareMark), false, "Chest Terminal broke");
        Is(Told(), "Item Marks: marking what is safe to sell is off, the game changed", "told");
        ChestTerminal.Plugin.spare = new HashSet<int>();
    }

    static Chest Box(int item, int amount)
    {
        var chest = new Chest { sellingInventory = new Inventory() };
        chest.sellingInventory.held[item] = amount;
        Object.scene.Add(chest);
        return chest;
    }

    static bool Pointed(Chest chest)
    {
        var arrow = chest.transform.Find("ItemMarksArrow");
        return arrow && arrow.gameObject.activeSelf;
    }

    static void InChests()
    {
        const short Rooftop = 112;
        Start();
        Wish.Tooltip.Instance = new Wish.Tooltip();
        SceneSettingsManager.Instance.sceneDictionary[Rooftop] = new SceneSettings { sceneName = "WithergateRooftopFarm" };
        ScenePortalManager.ActiveSceneIndex = Farm;
        ScenePortalManager.ActiveSceneName = "2playerfarm";
        var rock = Icon(Rock);
        Is(Read(rock), "item 14", "in no chest");
        var near = Box(Rock, 30);
        var other = Box(Corn, 1);
        Object.scene.Add(new Hopper { sellingInventory = near.sellingInventory });
        Tick(3);
        Is(Read(rock), "<align=center><size=66%><line-height=64%><b>In chests:</b> 30 (Sun Haven)\n</size><line-height=55%></align>item 14", "in one here, a hopper is none");
        var data = new ChestData { name = "kept out\u2063\u2063\u2063" };
        data.items[0] = new InventoryItemData { Item = new NormalItem(Rock), Amount = 15 };
        var meta = new byte[] { 7 };
        Decoration.saved[meta] = data;
        Put(Rooftop, 10110, meta);
        Tick(3);
        Is(Read(rock).Contains("<b>In chests:</b> 45 (Sun Haven 30, Withergate 15)"), true, "and on another farm, kept out of crafting or not");
        GameManager.Multiplayer = true;
        Tick(3);
        Is(Read(rock).Contains("<b>In chests:</b> 30 (Sun Haven)"), true, "online only those around you");
        GameManager.Multiplayer = false;

        Tick(9);
        Is(Pointed(near), false, "nothing looked at");
        rock.SetupTooltip();
        Tick(1);
        Is(Pointed(near) + " " + Pointed(other), "True False", "an arrow over the one that has it");
        rock.Leave();
        Tick(1);
        Is(Pointed(near), true, "for a few seconds more");
        Tick(4);
        Is(Pointed(near), false, "then gone");
        near.sellingInventory = null;
        rock.SetupTooltip();
        Tick(3);
        rock.Leave();
        Is(Told(), "", "a chest without its slots is passed over");

        Start();
        near = Box(Rock, 30);
        plugin = Launch<ItemMarks.Plugin>(ItemMarks.Plugin.Id, "[Chests]\nPoint at chests = false\n");
        rock.SetupTooltip();
        Tick(1);
        rock.Leave();
        Is(Pointed(near), false, "switched off");
        SceneSettingsManager.Instance.sceneDictionary[Rooftop] = new SceneSettings { sceneName = "WithergateRooftopFarm" };
        world.Decorations[Rooftop] = null;
        Tick(3);
        Is(Read(rock), "item 14", "a save that can't be read adds nothing");
        Tick(1);
        Is(Told().Contains("counting what the chests hold is off"), true, "told");
    }

    static ItemIcon Plate(int id, FoodData food)
    {
        food.id = id;
        var icon = Icon(id);
        icon.itemData = food;
        return icon;
    }

    static FoodData Raises(StatIncrease by) { return new FoodData { foodStat = new PermanentFoodStat { increase = by } }; }

    static void ForFood()
    {
        const int Stew = 21, Bread = 22, Potion = 23, Cake = 24, Late = 25;
        Start();
        var stew = Plate(Stew, Raises(StatIncrease.VerySmall));
        var bread = Plate(Bread, new FoodData());
        var potion = Raises(StatIncrease.Small);
        potion.isPotion = true;
        var flask = Plate(Potion, potion);
        var cake = Plate(Cake, new FoodData { maxStats = new List<Stat> { new Stat() } });
        var late = Icon(Late);
        Tick(1);
        Is(Shows(stew, ItemMarks.Plugin.FoodMark), false, "no character loaded");
        GameSave.Instance.CurrentSave = new GameSaveData();
        Tick(1);
        Is(Shows(stew, ItemMarks.Plugin.FoodMark) && Shows(cake, ItemMarks.Plugin.FoodMark), true, "both kinds of lasting bonus");
        Is(Shows(bread, ItemMarks.Plugin.FoodMark) || Shows(flask, ItemMarks.Plugin.FoodMark), false, "not plain food, nor potions");
        Is(Shows(late, ItemMarks.Plugin.FoodMark), false, "not known yet");
        var data = Raises(StatIncrease.Large);
        data.id = Late;
        late.itemData = data;
        Call(plugin, "Update");
        Is(Shows(late, ItemMarks.Plugin.FoodMark), true, "once the game has its data");
        late.Initialize(new NormalItem(Bread), 1, null, 0);
        Is(Shows(late, ItemMarks.Plugin.FoodMark), false, "data left from the last item says nothing");
        var ate = GameSave.Instance.CurrentSave.characterData.FoodStats;
        ate[Stew] = ate[Cake] = 4;
        Tick(1);
        Is(Shows(stew, ItemMarks.Plugin.FoodMark), true, "the fifth still gives a good part");
        ate[Stew] = ate[Cake] = 5;
        Tick(1);
        Is(Shows(stew, ItemMarks.Plugin.FoodMark), false, "after that hardly any");
        Is(Shows(cake, ItemMarks.Plugin.FoodMark), true, "one that gives the same each time");
        GameSave.Instance.CurrentSave = new GameSaveData();
        GameSave.Instance.CurrentSave.characterData.FoodStats[Cake] = 100;
        Tick(1);
        Is(Shows(stew, ItemMarks.Plugin.FoodMark) && !Shows(cake, ItemMarks.Plugin.FoodMark), true, "another character has eaten other things");
        Player.Instance = null;
        Tick(1);
        Is(Shows(stew, ItemMarks.Plugin.FoodMark), false, "back on the main menu");
    }

    static void Breaking()
    {
        Start();
        Player.Instance = null;
        Tick();
        Is(Database.asked.Count, 0, "waits for a world");
        Start();
        Database.silent.Add(Crops);
        Database.items.Remove(Bench);
        var fish = Icon(Fish);
        Tick();
        Is(Marked(fish), false, "still waiting for an answer");
        Tick();
        Is(Marked(fish), true, "goes on without it");

        Start();
        var wheat = Icon(Wheat);
        Tick();
        world.Decorations[Museum] = null;
        Tick();
        Is(Marked(wheat), false, "a failure takes the marks away");
        Tick();
        Is(Told(), "Item Marks: marking what the museum needs is off, the game changed", "told once");

        Start();
        Database.items.Clear();
        Tick();
        Is(Told(), "Item Marks: marking what the museum needs is off, the game changed", "no displays at all is a change");
    }

    static string Told() { return string.Join("|", NotificationStack.Instance.shown.ToArray()); }

    static BuyableItem Offer(int id, int gold, int stock = 9999)
    {
        var row = new BuyableItem { coinsPrice = gold, Qty = stock };
        row.itemImage.ShopItem = true;
        row.itemImage.Initialize(new NormalItem(id));
        if (stock != 9999) row.qtyTMP.text = "Remaining " + stock;
        return row;
    }

    static void Browse(params BuyableItem[] rows)
    {
        foreach (var row in rows) Call(row, "LateUpdate");
        Tick(1);
    }

    static string Tip(BuyableItem row)
    {
        Wish.Tooltip.Instance = new Wish.Tooltip();
        row.itemImage.Select();
        row.itemImage.Deselect();
        return Wish.Tooltip.Instance.description;
    }

    static void Shopping()
    {
        Start();
        var known = ItemInfoDatabase.Instance = new ItemInfoDatabase();
        DayCycle.Instance = new DayCycle();
        DayCycle.Day = 8;
        ScenePortalManager.ActiveSceneName = "Town10";
        GameSave.Coins = 1000;
        Player.Instance.QuestList = new QuestList();
        known.allItemSellInfos[12008] = new ItemSellInfo { name = "Pepper Seeds", sellPrice = 120f };
        known.allItemSellInfos[11008] = new ItemSellInfo { name = "Pepper", sellPrice = 240f };
        known.allItemSellInfos[12000] = new ItemSellInfo { name = "Wheat Seeds", sellPrice = 5f };
        known.allItemSellInfos[11000] = new ItemSellInfo { name = "Wheat", sellPrice = 20f };
        known.cropInfos[12008] = new CropInfo { cropStages = new[] { 0, 2, 6 }, seasons = new List<Season> { Season.Spring } };
        known.cropInfos[12000] = new CropInfo { cropStages = new[] { 0, 4 }, seasons = new List<Season> { Season.Spring } };
        const string Gold = " <sprite=\"gold_icon\" index=0>";
        BuyableItem pepper = Offer(12008, 150), wheat = Offer(12000, 10), rock = Offer(Rock, 5), few = Offer(Rock, 5, 3);
        Browse(pepper, wheat, rock, few);
        Is(pepper.qtyTMP.text, "<color=#92FF86>Best</color> +270" + Gold, "three harvests, bought three times");
        Is(wheat.qtyTMP.text, "+50" + Gold, "five of the cheaper one");
        Is(rock.qtyTMP.text + few.qtyTMP.text, "Remaining 3", "nothing on what is no seed");
        Is(Tip(pepper).Contains("<b>Bought here:</b> a plot earns 270 gold in the 20 days left, the most here. You can afford 6"), true, "and more in its tooltip");
        Is(Tip(rock).Contains("Bought here"), false, "not over others");
        Asks("Repair", Rock, 20);
        ChestTerminal.Plugin.gear[Rock] = 4;
        Player.Instance.Inventory.held[Rock] = 7;
        Browse(pepper, wheat, rock, few);
        Is(rock.qtyTMP.text + few.qtyTMP.text, "<color=#92FF86>Need 17</color>Remaining 3", "what a quest and better gear still miss");
        Is(rock.itemImage.transform.Find(ItemMarks.Plugin.QuestMark).gameObject.activeSelf && few.itemImage.transform.Find(ItemMarks.Plugin.QuestMark).gameObject.activeSelf, true, "marked");
        Is(Tip(few).Contains("<b>Still missing:</b> 17"), true, "and told where stock is limited");
        Is(ItemMarks.Plugin.Missing()[Rock], 17, "for other mods");
        Player.Instance.Inventory.held[Rock] = 24;
        Browse(rock);
        Is(rock.qtyTMP.text + rock.itemImage.transform.Find(ItemMarks.Plugin.QuestMark).gameObject.activeSelf, "False", "until there is enough");
        DayCycle.Day = 23;
        Browse(pepper, wheat);
        Is(pepper.qtyTMP.text + "|" + wheat.qtyTMP.text, "<color=red>Too late|+10" + Gold, "no best without another");
        ChestTerminal.Plugin.gear.Clear();
        pepper.itemImage = null;
        Browse(pepper);
        Is(NotificationStack.Instance.shown.Count, 0, "a row the game is still filling");
        DayCycle.Day = 1;
    }

    static int Main()
    {
        Marking();
        Donating();
        ForQuests();
        ForFood();
        ForGifts();
        InChests();
        ToSell();
        Why();
        Planting();
        Shopping();
        Tooltip();
        Breaking();
        return Done();
    }
}
