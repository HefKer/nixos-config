using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using Button = UnityEngine.UI.Button;
using static Testing;
using Object = UnityEngine.Object;

// Stand in for the other mods, found by name.
namespace HandInAnywhere
{
    static class Plugin
    {
        internal static List<string> ready = new List<string>(), handed = new List<string>();
        internal static bool open;
        public static List<string> Ready() { return ready; }
        internal static string fresh;
        internal static bool stays;
        public static void Accepted(string quest) { fresh = quest; }
        public static bool StaysOpen(string quest) { return stays; }
        public static void HandInQuest(string quest)
        {
            open = UIHandler.Instance.external != null;
            handed.Add(quest);
        }
    }
}

namespace FarmRounds
{
    static class Plugin
    {
        internal static List<string[]> jobs = new List<string[]>();
        internal static List<string> leaving = new List<string>();
        public static List<string[]> Jobs() { return jobs; }
        internal static Dictionary<int, int[]> grown = new Dictionary<int, int[]>();
        public static Dictionary<int, int[]> Growing() { return grown; }
        public static List<string> Leaving() { return leaving; }
        internal static string[] forage, trip;
        internal static bool fishing;
        public static string[] FishTrip() { return trip; }
        public static bool StartFishing() { return fishing = true; }
        internal static bool foraging;
        public static string[] ForageRound() { return forage; }
        public static bool StartForage() { return foraging = true; }
        internal static List<string[]> sorts = new List<string[]>();
        internal static string sort;
        public static List<string[]> ForageSorts() { return sorts; }
        public static bool StartForageOf(string key, string name) { sort = key + " " + name; return true; }
        internal static List<string[]> farms = new List<string[]>();
        internal static string started;
        internal static bool can = true;
        public static List<string[]> FarmsToDo() { return farms; }
        public static bool StartRound(string farm) { started = farm; return can; }
    }
}

namespace Replant { static class Plugin { internal static string[] free; internal static bool planted; public static string[] FreeBeds() { return free; } public static void PlantFree() { planted = true; free = null; } } }
namespace GiftNotes { static class Plugin { internal static List<string[]> today = new List<string[]>(); public static List<string[]> Today() { return today; } internal static string[] round; internal static bool started; public static string[] GiftRound() { return round; } public static bool StartRound() { return started = true; } } }
namespace ChestTerminal { static class Plugin { internal static int spare; public static int Spare(int id) { return spare; } internal static List<string> better = new List<string>(); public static List<string> Upgrades() { return better; } internal static string[] earned; public static string[] Earnings() { return earned; } } }
namespace ItemMarks { static class Plugin { internal static Dictionary<int, int> wants; public static Dictionary<int, int> MuseumWants() { return wants; } } }
namespace CraftingBook
{
    static class Plugin
    {
        internal static string opened;
        internal static List<string[]> ideas = new List<string[]>();
        public static List<string[]> Ideas() { return ideas; }
        public static void MakeIdea(string recipe, int times) { opened = recipe + " x" + times; }
        public static void MakeIdeas() { opened = "all of it"; }
        internal static string[] finished;
        public static string[] Finished() { return finished; }
        public static void TakeFinished() { opened = "taken"; finished = null; }
        public static void ShowParts(string recipe) { opened = recipe; }
    }
}

namespace QuestGuide
{
    static class Plugin
    {
        internal static string led;
        internal static bool can = true;
        public static bool Lead(string heading, string what, string npc, string scene, float x, float y)
        {
            led = string.Join("|", new[] { heading, npc ?? "-", scene ?? "-", x.ToString(), y.ToString() });
            return can;
        }
        public static bool Guide(string quest)
        {
            led = quest;
            return can;
        }
        public static string Leading() { return null; }
        internal static string shown;
        public static string Shown { get { return shown; } }
        internal static Dictionary<int, string> hints = new Dictionary<int, string>();
        public static string[] Hint(int item, int days) { return hints.ContainsKey(item) ? hints[item].Split('|') : null; }
    }
}

namespace TrackAnything
{
    static class Plugin
    {
        internal static List<string> ids = new List<string>();
        internal static List<string[]> broken = new List<string[]>();
        internal static string last;
        public static List<string> Chosen() { return new List<string>(ids); }
        public static List<string[]> Broken() { return broken; }
        public static void ToggleRepair(string id) { Flip(id); }
        public static void Track(string recipe, string item, Dictionary<int, int> needs, string station, string scene, float x, float y) { Flip("recipe " + recipe); }
        public static void Put(string id, string title, string about, string step, string npc, string scene, float x, float y, Dictionary<int, int> needs)
        {
            if (!ids.Contains(id)) ids.Add(id);
            last = title + "|" + step + "|" + (npc ?? "-") + "|" + (scene ?? "-");
        }
        public static void Drop(string id) { ids.Remove(id); }
        static void Flip(string id) { if (!ids.Remove(id)) ids.Add(id); }
    }
}

static class Test
{
    const int Ore = 1103, Bar = 1203, Soup = 3019;
    static WhatToDo.Plugin plugin;
    static QuestList log;

    static void World(bool keep = false)
    {
        var data = Path.Combine(Directory.GetCurrentDirectory(), "data");
        if (!keep && Directory.Exists(data)) Directory.Delete(data, true);
        Application.persistentDataPath = data;
        Object.scene.Clear();
        plugin = Launch<WhatToDo.Plugin>(WhatToDo.Plugin.Id);
        // It always has something to say, and has a test of its own.
        plugin.Config.Bind("Sections", "Farm upgrades", true).Value = false;
        Time.unscaledTime += 100f;
        log = new QuestList();
        Player.Instance = new Player { QuestList = log };
        NotificationStack.Instance = new NotificationStack();
        QuestManager.Instance = new QuestManager();
        BulletinBoardManager.Instance = new BulletinBoardManager();
        NPCManager.Instance = new NPCManager();
        UIHandler.Instance = new UIHandler();
        UIHandler.InventoryOpen = false;
        var row = new GameObject("UtilityButtons").transform;
        row.SetParent(UIHandler.Instance._inventoryUI.transform, false);
        new TextMeshProUGUI { font = new TMP_FontAsset() }.transform.SetParent(UIHandler.Instance._inventoryUI.transform, false);
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" }, CurrentWorld = new WorldData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        ScenePortalManager.ActiveSceneName = "2playerfarm";
        ScenePortalManager.ActiveSceneIndex = 1;
        GameManager.SceneTransitioning = false;
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        PSS.Database.items.Clear();
        foreach (var item in new Dictionary<int, string> { { Ore, "Mithril Ore" }, { Bar, "Mithril Bar" }, { Soup, "Tomato Soup" }, { 3104, "Mithril Pickaxe" } }) ItemInfoDatabase.Instance.allItemSellInfos[item.Key] = new ItemSellInfo { name = item.Value };
        PSS.Database.items[10684] = new ItemData { useItem = new Placeable { _decoration = new CraftingTable { id = 10684 } } };
        Skills.skillPointsUsed.Clear();
        DayCycle.Instance = new DayCycle();
        DayCycle.Day = 1;
        Skills.free.Clear();
        HandInAnywhere.Plugin.ready.Clear();
        HandInAnywhere.Plugin.handed.Clear();
        FarmRounds.Plugin.jobs = new List<string[]>();
        FarmRounds.Plugin.leaving.Clear();
        GiftNotes.Plugin.today.Clear();
        GiftNotes.Plugin.round = null;
        CraftingBook.Plugin.finished = null;
        FarmRounds.Plugin.farms.Clear();
        FarmRounds.Plugin.can = true;
        ChestTerminal.Plugin.better.Clear();
        ChestTerminal.Plugin.earned = null;
        CraftingBook.Plugin.ideas.Clear();
        ItemMarks.Plugin.wants = new Dictionary<int, int>();
        TrackAnything.Plugin.broken.Clear();
        if (!keep) TrackAnything.Plugin.ids.Clear();
        QuestGuide.Plugin.led = CraftingBook.Plugin.opened = null;
        QuestGuide.Plugin.can = true;
        QuestGuide.Plugin.hints = new Dictionary<int, string> { { Ore, "0|mine it, most is on floor 40" } };
    }

    static void Open()
    {
        UIHandler.Instance.OpenInventory();
        UIHandler.Instance._inventoryUI.transform.Find("UtilityButtons/" + WhatToDo.Plugin.ButtonName).GetComponent<Button>().onClick.Invoke();
    }

    static Transform Window { get { return UIHandler.Instance.external == null ? null : UIHandler.Instance.external.transform; } }
    static List<Transform> Lines { get { var pane = Window.Find("Offset/ScrollPanel/Scroll View/Content"); return Enumerable.Range(0, pane.childCount).Select(pane.GetChild).Where(l => l.gameObject.activeSelf).ToList(); } }
    static string Summary { get { return Window.Find("Offset/Summary").GetComponent<TextMeshProUGUI>().text; } }
    static string Label(Transform button) { return (button.GetComponent<TextMeshProUGUI>() ?? In(button).Find("Label").GetComponent<TextMeshProUGUI>()).text; }
    static Transform In(Transform line) { return line.Find("Press") ?? line; }
    static string Say(Transform line)
    {
        if (line.gameObject.name == "Bar") return Label(line);
        var body = line.GetComponent<CraftingPanel>().buyButton.transform.parent;
        return body.Find("Title").GetComponent<TextMeshProUGUI>().text + ": " + body.Find("Detail").GetComponent<TextMeshProUGUI>().text
            + string.Join("", new[] { "Add", "Do", "Guide", "Ignore" }.Select(b => body.Find(b)).Where(b => b != null).Select(b => " [" + Label(b) + "]").ToArray());
    }
    static string Said { get { return string.Join("\n", Lines.Select(Say).ToArray()); } }
    static void Press(string title, string button)
    {
        var line = Lines.First(l => Say(l).StartsWith(title));
        var at = line.gameObject.name == "Bar" ? In(line) : line.GetComponent<CraftingPanel>().buyButton.transform.parent;
        (button == "" ? at : at.Find(button)).GetComponent<Button>().onClick.Invoke();
    }
    static void Later(float seconds)
    {
        Time.unscaledTime += seconds;
        Call(plugin, "Update");
    }
    static string Ids { get { return string.Join(",", TrackAnything.Plugin.ids.ToArray()); } }

    static NPCAI Meet(string name, string offers = null)
    {
        var npc = new NPCAI { LocalizedActualNPCName = name, offers = offers };
        npc.Setup(name, new NPCGiftTable());
        NPCManager.Instance._npcs[name] = npc;
        GameSave.Instance.CurrentSave.characterData.Relationships[name] = 5f;
        return npc;
    }

    static void Eating()
    {
        const int Apple = 3001, Plain = 9999;
        World();
        var known = ItemInfoDatabase.Instance.allItemSellInfos;
        known[Soup].itemType = ItemType.Food;
        known[Apple] = new ItemSellInfo { name = "Apple", sellPrice = 9f, itemType = ItemType.Food, isFruit = true, isMeal = false };
        known[Plain] = new ItemSellInfo { name = "Stick" };
        foreach (var id in new[] { Soup, Apple, Plain }) Player.Instance.Inventory.held[id] = 3;
        var ate = GameSave.Instance.CurrentSave.characterData.FoodStats;
        ate[Soup] = 3;
        ate[Apple] = 8;
        ChestTerminal.Plugin.spare = 3;
        Open();
        Is(Said, "- Food for good (1)\nEat more of 1 dish: Up to 5 of each make you stronger for good: 2 Tomato Soup. [Add]", "the bites that still count, while the skills aren't learned");
        UIHandler.Instance.CloseExternalUI();
        ate[Soup] = 5;
        GameSave.Exploration.nodes["Exploration6c"] = 1;
        GameSave.Farming.nodes["Farming3b"] = 1;
        GameSave.Instance.characterCounts["Exploration6c"] = 38;
        Open();
        Is(Said, "- Food for good (2)\nEat 2 fruit: Any fruit adds 0.25 mana for good, 2 more times. To spare: Apple. [Add]\nEat 3 meals: Any meal adds 0.5 mana for good, 20 more times. To spare: Tomato Soup. [Add]", "and what skills make of any fruit or meal");
        UIHandler.Instance.CloseExternalUI();
        GameSave.Instance.characterCounts["Exploration6c"] = 40;
        ChestTerminal.Plugin.spare = 0;
        Open();
        Is(Said.Contains("Eat"), false, "not past the skill's limit, nor what is kept");
        UIHandler.Instance.CloseExternalUI();
        GameSave.Exploration.nodes.Clear();
        GameSave.Farming.nodes.Clear();
    }

    static void Lists()
    {
        World();
        Open();
        Is(Said, "Nothing left to do. Go explore, or call it a day.", "a day with nothing to do");
        Is(UIHandler.InventoryOpen, false, "in place of the bag");
        UIHandler.Instance.CloseExternalUI();

        GameSave.Instance.CurrentSave.characterData.Mail["a"] = new MailData();
        Skills.skillPointsUsed[ProfessionType.Mining] = 1;
        Skills.free.Add(ProfessionType.Mining);
        log.Add("hurry", new Quest { questAsset = new QuestAsset { questName = "Hurry", daysToDo = 1 }, progress = new Dictionary<string, byte[]> { { "Days", BitConverter.GetBytes(1f) } } });
        log.Add("board", new Quest { questAsset = new QuestAsset { questName = "Apples" } });
        log.Add("story", new Quest { questAsset = new QuestAsset { questName = "Story" } }).complete = true;
        log.Add("TrackAnything x", new Quest { questAsset = new QuestAsset { questName = "Ours" } }).complete = true;
        log.Add("secret", new Quest { questAsset = new QuestAsset { questName = "Secret", hidden = true, daysToDo = 1 } }).complete = true;
        HandInAnywhere.Plugin.ready.Add("board");
        Meet("Lynn", "LynnQuest");
        Meet("Kitty", "board");
        FarmRounds.Plugin.jobs.Add(new[] { "Nel'Vari: dry crops", "12 dry crops", "Nel'Vari", "NelvariFarm", "10.5", "20", "12000", "Dry" });
        FarmRounds.Plugin.jobs.Add(new[] { "Sun Haven: finished stations", "1 finished station", "Sun Haven", "2playerfarm", "1", "2", "10690", "Craft" });
        FarmRounds.Plugin.jobs.Add(new[] { "Sun Haven: hungry animals", "2 hungry animals", "Sun Haven", "2playerfarm", "1", "2", "0", "Hungry" });
        CraftingBook.Plugin.finished = new[] { "2", "Sun Haven, Nel'Vari", "10690" };
        GiftNotes.Plugin.today.Add(new[] { "Lynn", "Lynn", Soup.ToString(), "" });
        GiftNotes.Plugin.today.Add(new[] { "Kitty", "Kitty", "0", "birthday" });
        Player.Instance.Inventory.held[Bar] = 4;
        TrackAnything.Plugin.broken.Add(new[] { "Stand", "Repair: Sale Stand", "Repair it, Market", "Town10", "3", "4", Bar + ":9,60000:50" });
        TrackAnything.Plugin.broken.Add(new[] { "Bench", "Repair: Bench", "Repair it", "Town10", "3", "4", Bar + ":3" });
        ChestTerminal.Plugin.better.Add("Recipe 3103 - Mithril Pickaxe");
        ItemMarks.Plugin.wants[Bar] = 1;
        Player.Instance.Inventory.held[Soup] = 1;
        FarmRounds.Plugin.leaving.Add("Catch Trout");
        Open();
        Is(Said, string.Join("\n", new[]
        {
            "- Today (4)",
            "Hurry: Last day for this quest! Then see Kitty. [Guide me]",
            "Read your mail: 1 letter waits in the mailbox on your farm. [Add]",
            "Spend your skill points: You have some left in Mining. Spend them in the skills tab.",
            "Kitty's birthday: a gift: You own nothing they are known to like yet. Any gift counts. [Add] [Guide me]",
            "- Hand in (2)",
            "Apples: All done. Hand it in from here and take the reward. [Hand in] [Guide me]",
            "Story: All done. Talk to Kitty. [Guide me]",
            "- Food for good (1)",
            "Eat 1 new dish: The first bite of each makes you stronger for good: Tomato Soup. [Add]",
            "- New quests (1)",
            "Talk to Lynn: Has a new quest for you. You get it by talking to them. [Add] [Guide me] [Ignore]",
            "- Farms (3)",
            "Collect from 2 finished stations: Sun Haven, Nel'Vari. All of it into your bag, from here. [Collect]",
            "Water 12 dry crops: On your Nel'Vari farm. Not watered yet today. [Add] [Guide me]",
            "Feed 2 hungry animals: On your Sun Haven farm. Not fed yet today. [Add] [Guide me]",
            "- Gifts (1)",
            "Give Lynn your Tomato Soup: They like it, you have 1, and today's gift is still open. [Add] [Guide me]",
            "- Repairs (2)",
            "Repair: Bench: You have everything for it. [Add] [Guide me]",
            "Repair: Sale Stand: In Market. Still needs 5 Mithril Bar, 50 gold. [Add] [Guide me]",
            "- Better gear (1)",
            "Craft Mithril Pickaxe: Better than what you have. Made at: Anvil. Still needs 7 Mithril Bar. [Add] [Craft]",
            "- Collections (2)",
            "Give 1 item to the museum: It still wants your Mithril Bar. [Add]",
            "Catch Trout: Still needed, and gone when this season ends. [Add]",
        }), "everything, the pressing first");

        Is(Window.Find("Offset/ScrollPanel/Title/Title_Text").GetComponent<TextMeshProUGUI>().text, "What To Do", "its own name");
        Is(Window.Find("Offset/Filter/Filter").gameObject.activeSelf, false, "no empty search box");
        Is(Summary, "17 things to do", "how much there is");
        // The game's font stands about twice its size, and a line that doesn't fit isn't drawn at all.
        foreach (var words in Lines.SelectMany(l => l.GetComponentsInChildren<TextMeshProUGUI>(true)).Where(w => w.overflowMode == TextOverflowModes.Ellipsis))
            Is(words.GetComponent<RectTransform>().sizeDelta.y >= words.fontSize * 2f, true, "room for " + words.text);

        Press("- Farms", "AddAll");
        Is(Summary, "17 things to do, 2 in your quests", "and how much was picked");
        Is(Ids, "todo farm Nel'Vari: dry crops,todo farm Sun Haven: hungry animals", "a section at once");
        Is(Said.Contains("Not watered yet today. [Remove]"), true, "and it shows");
        Press("Water 12", "Add");
        Is(Ids, "todo farm Sun Haven: hungry animals", "and off again");
        Press("Repair: Bench", "Add");
        Press("Craft Mithril", "Add");
        Is(Ids, "todo farm Sun Haven: hungry animals,Bench,recipe Recipe 3103 - Mithril Pickaxe", "repairs and recipes the way those are tracked anyway");
        Press("- Gifts", "");
        Is(Said.Contains("Give Lynn"), false, "a section folds");
        Window.Find("Offset/Filter/Repairs").GetComponent<Toggle>().isOn = false;
        Is(Said.Contains("Repair:"), false, "or goes");
        Press("Craft Mithril", "Do");
        Is(CraftingBook.Plugin.opened, "Recipe 3103 - Mithril Pickaxe", "crafts in the book, with what it lacks");
        Open();
        Press("Collect from", "Do");
        Is(CraftingBook.Plugin.opened + " " + Said.Contains("Collect from"), "taken False", "takes what is finished, and the line is gone at once");
        Press("Water 12", "Guide");
        Is(QuestGuide.Plugin.led, "Nel'Vari: dry crops|-|NelvariFarm|10.5|20", "leads there");
        Is(Window, null, "out of the way");
        Open();
        QuestGuide.Plugin.can = false;
        Press("Hurry", "Guide");
        Is(QuestGuide.Plugin.led + " " + (Window != null), "hurry True", "a quest of its own, and stays when there is no way");
        Press("Apples", "Do");
        Is(string.Join(",", HandInAnywhere.Plugin.handed.ToArray()) + HandInAnywhere.Plugin.open, "boardFalse", "hands in with the page closed");
        HandInAnywhere.Plugin.stays = true;
        Open();
        Press("Apples", "Do");
        Is(HandInAnywhere.Plugin.open, true, "or open, when no window comes");
        HandInAnywhere.Plugin.stays = false;
    }

    static string Hinted(int item, int days, params int[] more)
    {
        GameSave.Instance.progress.Remove("AcceptedSunHavenTask0");
        QuestManager.Instance = new QuestManager();
        var quest = new QuestAsset { name = "Asked", questName = "Asked", daysToDo = days };
        foreach (var id in new[] { item }.Concat(more))
        {
            var need = new ItemCollectionQuestRequirement();
            need.items2.Add(new SerializedItemDataAmount { id = id, amount = 5 });
            quest.itemRequirements.Add(need);
        }
        QuestManager.Instance.Add(quest);
        Later(4f);
        var line = Said.Split('[')[0].Split('\n');
        return line.Length < 3 ? "" : line[2].Trim();
    }

    static void Hinting()
    {
        World();
        GameSave.Instance.texts["SunHavenTask0"] = "Asked";
        GameSave.Instance.progress.Add("OpenedBulletinBoard");
        new BulletinBoard().Of(BulletinBoardType.SunHaven).Initialize();
        Open();
        var held = Player.Instance.Inventory.held;
        Is(Hinted(Bar, 3), "Made by a recipe you don't have yet.", "a recipe to come");
        GameSave.Instance.progress.Add("MiningLevel20");
        Is(Hinted(Bar, 3), "Make it at the Furnace, still needs 15 Mithril Ore, 5 something.", "a craft");
        held[1110] = 5;
        Is(Hinted(Bar, 3), "Make it at the Furnace, still needs 15 Mithril Ore (mine it, most is on floor 40).", "and the one thing it lacks");
        held[Ore] = 15;
        Is(Hinted(Bar, 3), "Make it at the Furnace, you have all it takes.", "all there");
        Is(Hinted(Bar, 3, 999), "Mithril Bar: make it at the Furnace, you have all it takes. something: no known way to get it.", "one of several each");
        held[Bar] = 5;
        Is(Hinted(Bar, 3), "", "nothing to say of what is there");
        QuestGuide.Plugin.hints[500] = "2|grows only in Fall";
        Is(Hinted(500, 3), "Grows only in Fall.", "not now");
        FarmRounds.Plugin.grown[500] = new[] { 9, 2 };
        Is(Hinted(500, 3), "9 growing, the first ripe in 2 days.", "on its way");
        Is(Hinted(500, 1), "Grows only in Fall.", "but too late");
        FarmRounds.Plugin.grown.Clear();
    }

    static void Boards()
    {
        World();
        var quest = new QuestAsset { name = "ApplesQuest", questName = "Apples for all", daysToDo = 3 };
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = Ore, amount = 5 });
        quest.itemRequirements.Add(need);
        QuestManager.Instance.Add(quest);
        QuestManager.Instance.Add(new QuestAsset { name = "Far", questName = "Far away" });
        GameSave.Instance.texts["SunHavenTask0"] = "ApplesQuest";
        GameSave.Instance.texts["WithergateTask0"] = "Far";
        GameSave.Instance.progress.Add("OpenedBulletinBoard");
        Open();
        Is(Said.StartsWith("Nothing"), true, "no board seen, none told of");
        var board = new BulletinBoard().Of(BulletinBoardType.SunHaven);
        Object.scene.Add(board);
        board.Initialize();
        Later(4f);
        Is(Said, "- New quests (1)\nApples for all: Bring 5 Mithril Ore (you have 0) within 3 days.\nMine it, most is on floor 40. [Accept] [Ignore]", "the one the player has been at");
        Press("Apples", "Ignore");
        Is(Said.StartsWith("Nothing") && Said.EndsWith("\n+ Ignored quests (1)"), true, "ignored, still there to restore");
        Is(Summary, "0 things to do", "and not counted");
        World(true);
        QuestManager.Instance.Add(quest);
        GameSave.Instance.texts["SunHavenTask0"] = "ApplesQuest";
        GameSave.Instance.progress.Add("OpenedBulletinBoard");
        var giver = Meet("Kitty", "Cats");
        Open();
        Is(Said.StartsWith("- New quests (1)\nTalk to Kitty") && Said.EndsWith("+ Ignored quests (1)"), true, "after a restart too");
        Press("Talk to Kitty", "Add");
        Press("Talk to Kitty", "Ignore");
        Is(Ids, "", "off the quests as well");
        giver.offers = "Dogs";
        Later(4f);
        Is(Said.Contains("Talk to Kitty"), true, "their next quest shows");
        giver.offers = null;
        Later(4f);
        Press("+ Ignored", "");
        Is(Said.Contains("Apples for all: Bring 5 Mithril Ore (you have 0) within 3 days.\nMine it, most is on floor 40. [Restore]"), true, "unfolded");
        Press("Apples", "Do");
        Is(Said.StartsWith("- New quests (1)\nApples"), true, "back");
        Object.scene.Add(board);
        Press("Apples", "Do");
        Is(log.HasQuest("ApplesQuest") + " " + GameSave.Instance.progress.Contains("AcceptedSunHavenTask0") + " " + board.shown, "True True 2", "accepted as at the board, which shows it");
        Is(HandInAnywhere.Plugin.fresh, "ApplesQuest", "and Hand In Anywhere is told");
        Is(Said.StartsWith("Nothing"), true, "and gone from here");
        World(true);
        QuestManager.Instance.Add(quest);
        GameSave.Instance.texts["SunHavenTask0"] = "ApplesQuest";
        Open();
        Is(Said.StartsWith("Nothing"), true, "not before the town's own scene about it");
        GameSave.Instance.progress.Add("OpenedBulletinBoard");
        Later(4f);
        Is(Said.Contains("Apples"), true, "known after a restart");
    }

    static void Finishing()
    {
        World();
        var job = new[] { "Sun Haven: ripe crops", "9 ripe crops", "Sun Haven", "2playerfarm", "1", "2", "12000", "Ripe" };
        FarmRounds.Plugin.jobs.Add(job);
        Meet("Lynn");
        GiftNotes.Plugin.today.Add(new[] { "Lynn", "Lynn", Soup.ToString(), "" });
        Open();
        Press("Harvest 9", "Add");
        Press("Give Lynn", "Add");
        Is(TrackAnything.Plugin.last, "Give Lynn your Tomato Soup|They like it, you have 0, and today's gift is still open.|Lynn|-", "with whom it is for");
        UIHandler.Instance.CloseExternalUI();
        World(true);
        FarmRounds.Plugin.jobs = null;
        Later(0f);
        Later(11f);
        Is(TrackAnything.Plugin.ids.Count, 2, "nothing is done while the world still loads");
        Later(30f);
        Is(Ids, "todo farm Sun Haven: ripe crops", "a gift given is off, the farms aren't counted yet");
        FarmRounds.Plugin.jobs = new List<string[]> { job };
        job[1] = "3 ripe crops";
        Later(11f);
        Is(TrackAnything.Plugin.last.Contains("Harvest 3 ripe"), true, "brought up to date");
        FarmRounds.Plugin.jobs.Clear();
        TrackAnything.Plugin.ids.Add("Bench");
        Later(11f);
        Is(Ids, "Bench", "done, and what isn't this mod's stays");
        Is(NotificationStack.Instance.shown.Last(), "Done, off your quests", "said");
    }

    static void Breaking()
    {
        World();
        PSS.Database.items[10684] = new ItemData();
        Open();
        Is(Window, null, "no window to copy");
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown.Last(), "What To Do: the to-do page is off, the game changed", "told once");
        World();
        Open();
        NPCManager.Instance = null;
        GameSave.Instance.CurrentSave.characterData.Relationships["Lynn"] = 1f;
        Later(4f);
        Is(Window, null, "one that breaks while open closes");
    }

    static void Idling()
    {
        World();
        ChestTerminal.Plugin.earned = new[] { "Yesterday: 40 gold", "Last 7 days: 90 gold." };
        Open();
        Is(Said, "Nothing left to do. Go explore, or call it a day.\n- Money (1)\nYesterday: 40 gold: Last 7 days: 90 gold.", "money is no work");
        Is(Summary, "0 things to do", "nor counted as such");
        CraftingBook.Plugin.ideas.Add(new[] { "Recipe 1203", Bar.ToString(), "1200", "600", "Goes into Mithril Pickaxe." });
        Later(5f);
        Is(Said.StartsWith("- Idle stations (1)\nMake 1,200 Mithril Bar: Goes into Mithril Pickaxe. [Make]\n- Money"), true, "what a station could make: " + Said);
        Press("Make 1,200", "Do");
        Is(CraftingBook.Plugin.opened, "Recipe 1203 x600", "started from here");
        CraftingBook.Plugin.ideas.Add(new[] { "Recipe 1103", Ore.ToString(), "1", "1", "Why not." });
        Later(5f);
        Window.GetComponentsInChildren<Transform>(true).First(t => t.gameObject.name == "MakeAll").GetComponent<Button>().onClick.Invoke();
        Is(CraftingBook.Plugin.opened, "all of it", "or all with one click");
    }

    static string Grows { get { Later(5f); return Said; } }

    static void Growing()
    {
        World();
        Settings.DisableSeasonalPests = Settings.DisableSeasonalCropEffects = true;
        foreach (var item in new Dictionary<int, string> { { 11111, "Tier 2 House Permit" }, { 2003, "Plank" }, { 2001, "Stone" }, { 10103, "Barn" }, { 13051, "Chicken" }, { 13050, "Cow" }, { 18020, "Spring Token" }, { 18021, "Summer Token" }, { 279, "Bumblebee Whistle" }, { 20026, "Box Piece" }, { 11000, "Wheat" }, { 10735, "Spring Totem" }, { 10678, "Spring Scarecrow" }, { 1205, "Sun Bar" }, { 10696, "Royal Totem" }, { 3007, "Egg" } }) ItemInfoDatabase.Instance.allItemSellInfos[item.Key] = new ItemSellInfo { name = item.Value };
        plugin.Config.Bind("Sections", "Farm upgrades", true).Value = true;
        var held = Player.Instance.Inventory.held;
        held[2003] = 120;
        Open();
        Is(Said.Contains("Make your house bigger: The second of three sizes. The permit is 10,000 gold from Emmett. Still needs 250 Stone."), true, "the house: " + Said);
        Is(Said.Contains("Build a barn: Room for 8 more animals. The permit is 2,000 gold from Emmett."), true, "a barn");
        Is(Said.Contains("Build a chicken coop: Room for 4 more animals."), true, "a coop");
        Is(Said.Contains("Buy farm animals: Room for 6, big ones take two. New: Chicken 1,200 gold, Cow 2,500 gold."), true, "animals");
        Is(Said.Contains("Get a mount: You have none yet. Or 800 Spring Tokens from Blossom, you have 0. Still needs 100 Box Piece."), true, "a mount");
        Is(Said.Contains("Nel'Vari") || Said.Contains("Withergate") || Said.Contains("Totem"), false, "nothing of places the player hasn't settled, nor totems without crops");
        held[10103] = 1;
        held[18020] = 900;
        GameSave.Instance.world.Add("Tier2House");
        GameSave.Instance.world.Add("Tier3House");
        GameSave.Instance.counts["CoopsPlaced"] = 1;
        NPCManager.Instance.animals[new AnimalPositionData { id = 13050 }] = new Animal();
        Is(Grows.Contains("Build a barn: You have the Barn, use it on your farm."), true, "made already: " + Said);
        Is(Said.Contains("house") || Said.Contains("coop"), false, "what is done");
        Is(Said.Contains("New: Chicken 1,200 gold."), true, "not the kinds there are");
        Is(Said.Contains("Bumblebee Whistle: 800 of your 900 Spring Tokens, from Blossom."), true, "a mount at Blossom's");
        held[279] = 1;
        held.Remove(10103);
        GameSave.Instance.counts["Barn0"] = 1;
        Is(Grows.Contains("Get a mount"), false, "one is enough");
        Is(Said.Contains("Make your barn bigger"), true, "the barn's next size");
        // Crops for totems to stand among.
        SceneSettingsManager.Instance.sceneDictionary[1] = new SceneSettings { sceneName = "2playerfarm" };
        var area = GameSave.Instance.CurrentWorld.Decorations[1] = new Dictionary<DecorationKey, DecorationPositionData>();
        for (var x = 1; x <= 20; x++) area[new DecorationKey { X = (ushort)x }] = new DecorationPositionData { id = 12000 };
        Is(Grows.Contains("Put up a Spring Totem: A better chance of an extra crop."), true, "totems: " + Said);
        Is(Said.Contains("Scarecrow"), false, "nothing against pests that are turned off");
        Settings.DisableSeasonalPests = false;
        foreach (var x in new[] { 10735, 10696, 10733, 10732, 10699, 10692, 10731 }) area[new DecorationKey { X = (ushort)x }] = new DecorationPositionData { id = x };
        Is(Grows.Contains("Put up a Spring Scarecrow: Keeps pests off the crops near it."), true, "unless they aren't");
        FarmRounds.Plugin.jobs.Clear();
        Replant.Plugin.free = new[] { "3", "2 Tomato Seeds for a Snaccoon, 1 Melon Seeds to sell", "30 gold", "0" };
        Is(Grows.Contains("Plant 3 free beds here: 2 Tomato Seeds for a Snaccoon, 1 Melon Seeds to sell. Buys seeds for 30 gold. Till more ground for more. [Plant]"), true, "what would fill the free beds");
        Press("Plant 3", "Do");
        Is(Replant.Plugin.planted, true, "on a click");
        Replant.Plugin.free = null;
    }

    static void GoingRound()
    {
        World();
        FarmRounds.Plugin.farms.Add(new[] { "Sun Haven", "3 ripe crops, 2 dry crops", "" });
        GiftNotes.Plugin.round = new[] { "4", "3", "on" };
        Open();
        Is(Said, "- Farms (1)\nDo all of Sun Haven: Leads you from one to the next, nearest first: 3 ripe crops, 2 dry crops. [Start]\n- Gifts (1)\nGift round, 4 people: Leads you past everyone without a gift today, nearest first. You have something they like for 3. [Stop]", "both rounds");
        Press("Gift round", "Do");
        Is(GiftNotes.Plugin.started && Window != null, true, "stopping one leaves the page open");
        FarmRounds.Plugin.can = false;
        Press("Do all", "Do");
        Is(Window != null, true, "nothing to show it on");
        FarmRounds.Plugin.can = true;
        Press("Do all", "Do");
        Is(FarmRounds.Plugin.started + (Window == null), "Sun HavenTrue", "and off");
        GiftNotes.Plugin.round = new[] { "1", "1", "" };
        FarmRounds.Plugin.forage = new[] { "12", "9 Berry, 3 chests, in 4 areas", "" };
        Open();
        Is(Said.Contains("Gift round"), false, "one person is no round");
        Is(Said.Contains("- Foraging (1)\nForage 12 things: Leads you from one to the next, nearest first: 9 Berry, 3 chests, in 4 areas. [Start]"), true, "what lies about");
        Press("Forage 12", "Do");
        Is(FarmRounds.Plugin.foraging, true, "starts");
        FarmRounds.Plugin.forage = null;
        FarmRounds.Plugin.sorts.Add(new[] { Ore.ToString(), "Log", "38", "chop", "in 4 areas", Ore.ToString(), "" });
        FarmRounds.Plugin.sorts.Add(new[] { Bar.ToString(), "Berry", "1", "pick", "in 1 area", Bar.ToString(), "on" });
        FarmRounds.Plugin.sorts.Add(new[] { "-1", "Chest", "1", "open", "in 1 area", "0", "" });
        Open();
        Is(Said.Contains("- Foraging (3)\nChop 38 trees for Log: Only these, in 4 areas, nearest first. You have 0. [Start]\nPick up 1 Berry: Only these, in 1 area, nearest first. You have 0. [Stop]\nOpen 1 chest: Only these, in 1 area, nearest first. [Start]"), true, "one thing at a time: " + Said);
        Press("Chop 38", "Do");
        Is(FarmRounds.Plugin.sort, Ore + " Log", "led to that alone");
        FarmRounds.Plugin.sorts.Clear();
        FarmRounds.Plugin.trip = new[] { "2", "Bluegill (museum), Something new (quest)", "" };
        Open();
        Is(Said.Contains("- Fishing (1)\nFishing trip, 2 kinds you need: Leads you to the water with the most of them, then the next. Bring a rod: Bluegill (museum), Something new (quest). [Start]"), true, "fish to catch");
        Press("Fishing trip", "Do");
        Is(FarmRounds.Plugin.fishing, true, "starts too");
        FarmRounds.Plugin.trip = null;
        Open();
    }

    static void OnSomeDays()
    {
        World();
        DayCycle.Instance = new DayCycle { Season = Season.Summer };
        // A Tuesday, the second of its month's first week.
        DayCycle.Day = 28 + 3;
        GameSave.Instance.world.Add("DizzyCanSpawn");
        Open();
        Is(Said.StartsWith("Nothing"), true, "nothing the player hasn't met");
        foreach (var place in new[] { "arena", "MineBoss", "WishingWell" })
        {
            ScenePortalManager.ActiveSceneName = place;
            Later(1f);
        }
        ScenePortalManager.ActiveSceneName = "2playerfarm";
        Later(4f);
        Is(Said, string.Join("\n", new[]
        {
            "- Today (3)",
            "Fight in the arena: Open today, on Tuesdays and Saturdays only. [Add] [Guide me]",
            "Defeat Dizzy in the mine: Comes back once a week. [Add] [Guide me]",
            "Make a wish at the wishing well: Once a week, and worth 5 more mana for good. [Add] [Guide me]",
        }), "once they have been there");
        DayCycle.Day++;
        GameSave.Instance.world.Add("DizzyDefeated");
        GameSave.Instance.progress.Add("UsedWishingwell");
        Later(4f);
        Is(Said.StartsWith("Nothing"), true, "another day, and done");

        World();
        DayCycle.Instance = new DayCycle { Season = Season.Summer };
        DayCycle.Day = 28 + 7;
        GameSave.Instance.progress.Add("QuarryCutscene1");
        GameSave.Instance.world.Add("WeedilCanSpawn");
        log.Add("PetFestival2Quest", new Quest { questAsset = new QuestAsset { questName = "Pets" } });
        log.Add("Witherball1Quest", new Quest { questAsset = new QuestAsset { questName = "Ball" } });
        Open();
        Is(Said, "- Today (2)\nPets: A festival, today only, from noon. Its stalls take gold. Have 2,600 gold ready for 3 new foods there that make you stronger for good (13,000 for every bite that counts, you have " + GameSave.Coins.ToString("N0") + "). [Guide me]\nFight in the arena: Open today, on Tuesdays and Saturdays only. [Add] [Guide me]", "a festival on its day, and the arena on Saturday for who knows it");
        GameSave.Instance.progress.Add("WeedilMorningCutscene");
        GameSave.Instance.world.Add("CompleteArenaBoss");
        Later(4f);
        Is(Said.Contains("Defeat Weedil: Here for a few days only. [Add]") && !Said.Contains("arena"), true, "a boss the morning has shown, and the arena won");

        World();
        QuestManager.Instance.Add(new QuestAsset { name = "Slay", questName = "Slay slimes" });
        GameSave.Instance.texts["barrackstask"] = "Slay";
        GameSave.Instance.progress.Add("OpenedBulletinBoard");
        new BulletinBoard().Of(BulletinBoardType.Barracks).Initialize();
        Open();
        Press("Slay", "Do");
        Is(log.HasQuest("Slay") + " " + GameSave.Instance.progress.Contains("AcceptedBarracksTask0"), "True True", "the barracks' commission");
    }

    static string Tick(int hour)
    {
        DayCycle.Instance.Time = new DateTime(1, 2, 1, hour, 0, 0);
        NotificationStack.Instance.shown.Clear();
        QuestGuide.Plugin.led = null;
        Later(100f);
        return string.Join("|", NotificationStack.Instance.shown.ToArray());
    }

    static void Celebrating()
    {
        World();
        QuestGuide.Plugin.shown = null;
        DayCycle.Instance = new DayCycle { Season = Season.Summer };
        DayCycle.Day = 28 + 13;
        Is(Tick(12), "", "not before the evening");
        var ate = GameSave.Instance.CurrentSave.characterData.FoodStats;
        foreach (var id in new[] { 3927, 3928, 3929, 3930 }) ate[id] = 5;
        Is(Tick(18), "Tomorrow from noon: Music Festival. Its stalls take gold.", "the evening before");
        Is(Tick(19), "", "once");
        Open();
        Is(Said, "- Today (1)\nTomorrow: Music Festival: From noon. Its stalls take gold.", "and on the page");
        ate[3927] = 0;
        ate[3928] = 2;
        Later(4f);
        Is(Said, "- Today (1)\nTomorrow: Music Festival: From noon. Its stalls take gold. Have 1,750 gold ready for a new food there that makes you stronger for good (14,000 for every bite that counts, you have " + GameSave.Coins.ToString("N0") + ").", "what its food costs: " + Said);
        ate[3927] = 4;
        Later(4f);
        Is(Said.Contains("Have 7,000 gold ready for more of the food there"), true, "nothing new, only more");
        Player.Instance.Inventory.held[3928] = 3;
        Later(4f);
        Is(Said.Contains("Have 1,750 gold ready"), true, "besides what is there already");
        Player.Instance.Inventory.held.Remove(3928);
        foreach (var id in new[] { 3927, 3928 }) ate[id] = 5;
        DayCycle.Day++;
        log.Add("MusicFestival2Quest", new Quest { questAsset = new QuestAsset { questName = "Music" } });
        Is(Tick(9), "", "nothing in the morning");
        Is(Tick(12) + QuestGuide.Plugin.led, "The Music Festival has started, until 11 pm. Follow the arrowMusicFestival2Quest", "leads there when it starts");
        Is(Tick(13) + QuestGuide.Plugin.led, "", "once");
        DayCycle.Day += 28;
        QuestGuide.Plugin.shown = "Talk to Anne";
        Is(Tick(12) + QuestGuide.Plugin.led, "The Music Festival has started, until 11 pm", "what is followed stays");
        QuestGuide.Plugin.shown = null;
        log.questLog.Clear();
        DayCycle.Day += 28;
        Is(Tick(14), "", "been there already");

        World();
        ItemInfoDatabase.Instance.allItemSellInfos[18013] = new ItemSellInfo { name = "Community Token" };
        Player.Instance.Inventory.held[18013] = 12;
        DayCycle.Instance = new DayCycle { Season = Season.Summer };
        DayCycle.Day = 27;
        Tick(9);
        Is(Tick(20), "Tomorrow from noon: Beach Barbecue. Its stalls take gold and Community Token (you have 12). Have 15,700 gold ready for 12 new foods there that make you stronger for good (78,500 for every bite that counts, you have " + GameSave.Coins.ToString("N0") + ").", "with what else they take");
        DayCycle.Instance = new DayCycle { Season = Season.Fall };
        DayCycle.Day = 28 + 6;
        Is(Tick(20), "", "nothing of one whose town is still unknown");
        log.Add("Witherball0Quest", new Quest { questAsset = new QuestAsset { questName = "Ball" } });
        DayCycle.Day += 28;
        Is(Tick(20), "Tomorrow from 6 pm: Witherball. Its stalls take tickets.", "until the game has told of it");
    }

    static void Hunts()
    {
        World();
        var hunt = new Quest { questAsset = new QuestAsset { questName = "Bounty", daysToDo = 5 } };
        hunt.questAsset.killRequirements.Add(new QuestKillRequirement { enemy = "Phantome", killAmount = 10 });
        hunt.questAsset.killRequirements.Add(new QuestKillRequirement { enemy = "Shadeclaw", killAmount = 5 });
        log.Add("CordeliasBountyQuest", hunt);
        GameSave.Instance.floats["Phantomekilled"] = 7f;
        hunt.progress["Phantome"] = BitConverter.GetBytes(4f);
        hunt.progress["Days"] = BitConverter.GetBytes(2f);
        Open();
        Is(Said, "- Bounties (1)\nBounty: Defeat 7 more Phantome, 5 more Shadeclaw, within 3 days. [Guide me]", "what is left to hunt");
        GameSave.Instance.floats["Phantomekilled"] = 14f;
        GameSave.Instance.floats["Shadeclawkilled"] = 5f;
        Later(4f);
        Is(Said.StartsWith("Nothing"), true, "done");
    }

    static int Main()
    {
        Lists();
        Eating();
        Idling();
        GoingRound();
        Growing();
        Boards();
        Hinting();
        OnSomeDays();
        Celebrating();
        Hunts();
        Finishing();
        Breaking();
        return Done();
    }
}
