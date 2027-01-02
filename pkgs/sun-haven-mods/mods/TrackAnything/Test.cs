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

namespace CraftFromAnyFarm
{
    // The other mod, as far as this one asks it.
    static class Plugin
    {
        internal static int chests;
        public static int Reach(int id) { return Player.Instance.Inventory.GetAmount(id) + (id == 2003 ? chests : 0); }
    }
}

static class Test
{
    const int Plank = 2003, Wheat = 11000, Potato = 11001, Bar = 1200, Gold = 60000;
    static TrackAnything.Plugin plugin;
    static QuestList log;
    static NotificationStack stack;

    static void World(bool keep = false)
    {
        var data = Path.Combine(Directory.GetCurrentDirectory(), "data");
        if (!keep && Directory.Exists(data)) Directory.Delete(data, true);
        Application.persistentDataPath = data;
        plugin = Launch<TrackAnything.Plugin>(TrackAnything.Plugin.Id);
        log = new QuestList();
        Player.Instance = new Player { QuestList = log };
        stack = NotificationStack.Instance = new NotificationStack();
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" }, CurrentWorld = new WorldData() };
        NPCManager.Instance = new NPCManager();
        QuestManager.Instance = new QuestManager();
        DialogueController.Instance = new DialogueController();
        DayCycle.Instance = new DayCycle();
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        Item(Plank, "Wood Plank");
        Item(Wheat, "Wheat");
        Item(Potato, "Potato");
        Item(Bar, "Copper Bar");
        Item(Gold, "Gold");
        SceneSettingsManager.Instance = new SceneSettingsManager();
        SceneSettingsManager.Instance.sceneNameDictionary["NorthTownCenter"] = new SceneSettings { formalSceneName = "Sun Haven North" };
        ScenePortalManager.ActiveSceneName = "NorthTownCenter";
    }

    static void Item(int id, string name, int stack = 1) { ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = name, stackSize = stack }; }
    static void Hold(int id, int amount) { Player.Instance.Inventory.held[id] = amount; }
    static DialogueController Talk { get { return DialogueController.Instance; } }
    static string Logged { get { log.Refresh(); return string.Join("|", log.questLog.Values.Select(q => q.quest.questAsset.questName).OrderBy(n => n).ToArray()); } }
    static QuestBundle First { get { return log.questLog.Values.First(); } }
    static string Needs { get { return string.Join(",", First.quest.questAsset.itemRequirements[0].items2.Select(i => i.id + "x" + i.amount).ToArray()); } }
    static int Saved { get { return GameSave.Instance.CurrentSave.characterData.QuestData.Count; } }

    static RepairSign Sign(string progress = "RestoringCafe")
    {
        var sign = new RepairSign();
        sign.Set(progress, 6000, "<i>The old Café needs some renovations.</i>[]Soon.", new ItemInfo { item = new ItemData { id = Plank }, amount = 80 });
        sign.transform.position = new Vector3(156f, 141.3f, 0f);
        return sign;
    }

    static void Repairs()
    {
        World();
        var sign = Sign();
        sign.Interact(0);
        Is(Talk.Options, "Repair for 6000|Add to my quests|Not right now.", "a third answer, before the way out");
        Talk.Pick(3);
        Is(sign.ended, 1, "the way out still works");
        Is(Logged, "", "nothing tracked by itself");
        sign.Interact(0);
        Talk.Pick(2);
        Is(sign.ended, 2, "the sign is let go");
        Is(Logged, "Repair: Café", "in the log");
        Is(stack.shown[0], "Added to your quests: Repair: Café", "and said so");
        Is(Needs, "2003x80,60000x6000", "materials and gold");
        Is(First.quest.questAsset.questDescription, "The old Café needs some renovations. Soon. Where: Sun Haven North.", "what and where");
        Is(First.quest.questAsset.overrideTurnInText, "80 Wood Plank\n - 6,000 Gold\n - Get from your chests: 80 Wood Plank, 6,000 Gold\n - Repair it, Sun Haven North", "the whole list, and what isn't in the bag");
        Is(First.quest.questAsset.turnInMap, "NorthTownCenter", "the place for Quest Guide");
        Near(First.quest.questAsset.turnInLocation.y, 141.3f, "the very spot");
        Is(First.questTrackingDescription.gameObject.activeSelf, true, "on screen");
        Is(Saved, 0, "never in the save");
        Is(log.started[0], true, "started without the game's writing");
        log.Refresh();
        Is(First.complete, false, "not enough yet");
        Hold(Plank, 80);
        Hold(Gold, 6000);
        log.Refresh();
        Is(First.complete, true, "enough");
        Is(First.quest.questAsset.overrideTurnInText, "80 Wood Plank\n - 6,000 Gold\n - Repair it, Sun Haven North", "the list stays once it is all in the bag");

        Hold(Plank, 30);
        CraftFromAnyFarm.Plugin.chests = 50;
        log.Refresh();
        Is(First.quest.questAsset.overrideTurnInText, "80 Wood Plank\n - 6,000 Gold\n - Repair it, Sun Haven North", "nothing to fetch when the repair takes from chests");
        CraftFromAnyFarm.Plugin.chests = 40;
        log.Refresh();
        Is(First.quest.questAsset.overrideTurnInText.Contains("Get from your chests: 10 Wood Plank\n"), true, "only what is out of its reach");
        CraftFromAnyFarm.Plugin.chests = 0;
        Hold(Plank, 80);

        sign.Interact(0);
        Is(Talk.Options, "Repair for 6000|Take off my quests|Not right now.", "tracked ones come off the same way");
        var panel = First.questPanel;
        Talk.Pick(2);
        Is(Logged, "", "off the log");
        Is(panel.gameObject.destroyed, true, "with its panel");
        sign.Interact(0);
        Talk.Pick(2);
        GameSave.Instance.world.Add("RestoringCafe");
        Is(Logged, "", "gone once repaired");
        GameSave.Instance.world.Clear();
        Is(Logged, "", "for good");

        Sign(null).Interact(0);
        Is(Talk.Options, "Repair for 6000|Not right now.", "a sign the game keeps no progress for stays as it was");
        sign.building = true;
        sign.Interact(0);
        Is(Talk.Options, "", "so does one under construction");
        Talk.PushDialogue(new DialogueNode());
        Is(Talk.Options, "", "and anyone else's words");
        foreach (var name in new[] { "RestoringSaleStandOne Sale Stand One", "RepairedMiyeonTransBench Bench", "RepairedTown10Bench Bench" })
        {
            World();
            Sign(name.Split(' ')[0]).Interact(0);
            Talk.Pick(2);
            Is(Logged, "Repair: " + name.Substring(name.IndexOf(' ') + 1), "named");
        }
    }

    static void LogButtons()
    {
        World();
        Sign().Interact(0);
        Talk.Pick(2);
        First.quest.SetProgress("tracking", 0f);
        First.quest.SetProgress("Days", 3f);
        Is(First.quest.GetProgress("Days"), 3f, "the game's daily count, without the save");
        World(true);
        Is(Logged, "Repair: Café", "still there after a restart");
        Is(First.questTrackingDescription.gameObject.activeSelf, false, "off the screen, as left");
        Is(Saved, 0, "still not in the save");
        log.AbandonQuest(First.quest.name);
        Is(Logged, "", "the log's own Abandon");
        Is(log.abandoned, 0, "without the game noting it");
        World(true);
        Is(Logged, "", "stays off");

        Sign().Interact(0);
        Talk.Pick(2);
        GameSave.Instance.CurrentSave = new GameSaveData { fileName = "Other.save" };
        Is(Logged, "", "another character has their own");
        GameSave.Instance.CurrentSave = new GameSaveData { fileName = "Fire Boah.save" };
        Is(Logged, "Repair: Café", "and the first keeps theirs");
        QuestManager.Instance = new QuestManager();
        Is(Logged, "Repair: Café", "a new scene's quest manager knows it too");

        var theirs = new QuestAsset { name = "TheirsQuest", questName = "Theirs" };
        GameSave.Instance.CurrentSave.characterData.QuestData["TheirsQuest"] = new System.Collections.Generic.Dictionary<string, byte[]>();
        var quest = new Quest { name = "TheirsQuest", questAsset = theirs };
        quest.SetProgress("a", 1f);
        Is(GameSave.Instance.CurrentSave.characterData.QuestData["TheirsQuest"].Count, 1, "the game's own quests are saved as ever");
        log.AbandonQuest("TheirsQuest");
        Is(log.abandoned, 1, "and abandoned as ever");
        File.WriteAllText(Path.Combine(Application.persistentDataPath, "TrackAnything/Odd.txt"), "nonsense\n\t\t\n");
        GameSave.Instance.CurrentSave = new GameSaveData { fileName = "Odd.save" };
        Is(Logged, "", "a broken list is an empty one");
    }

    static HungryMonster Snaccoon(string progress, int had)
    {
        var s = new HungryMonster { progressTokenWhenFull = new Progress { progressID = progress }, sellingInventory = new Inventory() };
        s.sellingInventory.SetSlots(Slot(Wheat, 10, had), Slot(Potato, 10, 0));
        return s;
    }

    // From the bag, then the chests around the player.
    static void FedFromChests()
    {
        World();
        Item(Wheat, "Wheat", 999);
        Item(Potato, "Potato", 999);
        Player.Instance.Inventory.SetSlots(Enumerable.Range(0, 50).Select(i => new SlotItemData(new NormalItem(i == 12 ? Wheat : 0), i == 12 ? 2 : 0, i, new Slot()) { id = i == 12 ? Wheat : 0 }).ToArray());
        var chest = new Chest { sellingInventory = new Inventory() };
        chest.sellingInventory.SetSlots(new SlotItemData(new NormalItem(Wheat), 30, 0, new Slot()) { id = Wheat }, new SlotItemData(new NormalItem(Potato), 4, 1, new Slot()) { id = Potato });
        ChestManager.associatedChests[chest.sellingInventory] = chest;
        UnityEngine.Object.scene.Add(chest);
        Prefabs.Instance = new Prefabs { ItemIcon = new ItemIcon() };
        var s = Snaccoon("QuarrySnaccoon", 4);
        s.Interact(0);
        Is(Talk.Options, "Feed it what you have|See what it wants|Add to my quests|Not right now.", "offered");
        Talk.Pick(0);
        Is(s.opened, 0, "without its window");
        Is(string.Join(",", s.sellingInventory.Items.Select(i => i.id + "x" + i.amount).ToArray()), Wheat + "x10," + Potato + "x4", "never more than it wants");
        Is(string.Join(",", chest.sellingInventory.Items.Select(i => i.id + "x" + i.amount).ToArray()), Wheat + "x26,0x0", "the bag gives first");
        Is(Player.Instance.Inventory.GetAmount(Wheat), 0, "all it had");
        Is(s.saves + "/" + chest.saves + "/" + s.closed, "1/2/1", "both saved, and it looks whether it is full");
        s.Interact(0);
        Is(Talk.Options, "See what it wants|Add to my quests|Not right now.", "nothing left it wants");
        UnityEngine.Object.scene.Clear();
        ChestManager.associatedChests.Clear();
    }

    static SlotItemData Slot(int item, int wants, int has)
    {
        return new SlotItemData { id = has > 0 ? item : 0, item = new NormalItem(has > 0 ? item : 0), amount = has, slot = new Slot { onlyAcceptSpecificItem = true, numberOfItemToAccept = wants, serializedItemToAccept = new SerializedItemData { id = item } } };
    }

    static string Fed { get { return string.Join(",", TrackAnything.Plugin.Feeding().OrderBy(f => f.Key).Select(f => f.Key + ":" + f.Value).ToArray()); } }

    static void Snaccoons()
    {
        World();
        var s = Snaccoon("QuarrySnaccoon", 4);
        s.Interact(0);
        Is(Talk.Options, "See what it wants|Add to my quests|Not right now.", "the Snaccoon gets answers");
        Is(Fed, "11000:6,11001:10", "what one spoken to wants, for Replant");
        Talk.Pick(1);
        Is(s.opened, 1, "the game's own window");
        s.Interact(0);
        Talk.Pick(3);
        Is(s.opened, 1, "or not");
        s.Interact(0);
        Talk.Pick(2);
        Is(s.opened, 1, "nor when tracking");
        Is(Logged, "Feed the Snaccoon", "in the log");
        Is(Needs, "11000x6,11001x10", "what it hasn't had yet");
        First.quest.SetProgress("tracking", 0f);
        s.sellingInventory.SetSlots(Slot(Wheat, 10, 10), Slot(Potato, 10, 1));
        s.EndInteract(0);
        log.Refresh();
        Is(Needs, "11001x9", "less after feeding");
        World(true);
        Is(Logged, "Feed the Snaccoon", "after a restart");
        Is(Needs, "11001x9", "with the rest");
        Is(First.questTrackingDescription.gameObject.activeSelf, false, "feeding didn't put it back on screen");
        GameSave.Instance.world.Add("QuarrySnaccoon");
        Is(Logged, "", "gone once full");
        s.EndInteract(0);
        Is(Logged, "", "and closing its window doesn't bring it back");

        World();
        s = Snaccoon("BeachPierSnaccoon", 0);
        s.hasSetSeason = true;
        s.setSeason = Season.Summer;
        DayCycle.Instance.Season = Season.Summer;
        s.Interact(0);
        Talk.Pick(2);
        Is(Logged, "Feed the Snaccoon", "in its season");
        World();
        s = Snaccoon("BeachPierSnaccoon", 0);
        s.hasSetSeason = true;
        s.setSeason = Season.Summer;
        DayCycle.Instance.Season = Season.Fall;
        s.Interact(0);
        Is(Fed, "", "nothing for one that is away");
        World(true);
        DayCycle.Instance.Season = Season.Summer;
        Is(Fed != "", true, "remembered until it is back");
        GameSave.Instance.world.Add("BeachPierSnaccoon");
        Is(Fed, "", "and until it is full");
        GameSave.Instance.world.Clear();
        s.Interact(0);
        Talk.Pick(2);
        DayCycle.Instance.Season = Season.Fall;
        Is(Logged, "", "away when it is");
        DayCycle.Instance.Season = Season.Summer;
        Is(Logged, "Feed the Snaccoon", "back next year");

        World();
        s = Snaccoon("NorthTownMonster", 0);
        s.Interact(0);
        Talk.Pick(2);
        Is(Logged, "Feed the Snaccoon", "the story's, before the story asks");
        log.Add("NewJourneyToWithergate2Quest", new Quest { questAsset = new QuestAsset { questName = "Hungry Roadblock" } });
        ((System.Collections.Generic.Dictionary<string, QuestAsset>)HarmonyLib.AccessTools.Field(typeof(QuestManager), "questDictionary").GetValue(QuestManager.Instance))["NewJourneyToWithergate2Quest"] = new QuestAsset();
        Is(Logged, "Hungry Roadblock", "then only the game's quest");
        s.Interact(0);
        Is(Talk.Options, "", "and the Snaccoon speaks as ever");
        Talk.Pick(1);
        Is(s.opened, 1, "straight to its window");

        var museum = new HungryMonster { bundleType = BundleType.MuseumBundle, progressTokenWhenFull = new Progress { progressID = "GemBundle" }, sellingInventory = new Inventory() };
        museum.Interact(0);
        Is(Talk.Options, "", "museum displays aren't Snaccoons");
        museum.EndInteract(0);
    }

    static string Button(CraftingPanel panel)
    {
        var b = panel.buy20Button.transform.parent.Find(TrackAnything.Plugin.ButtonName);
        return b && b.gameObject.activeSelf ? b.Find("Label").GetComponent<TextMeshProUGUI>().text : null;
    }

    static void Click(CraftingPanel panel)
    {
        panel.buy20Button.transform.parent.Find(TrackAnything.Plugin.ButtonName).GetComponent<Button>().onClick.Invoke();
    }

    static Recipe Recipe(Recipe recipe = null)
    {
        recipe = recipe ?? new Recipe();
        recipe.name = "RecipeWheatfield";
        recipe.output2 = new SerializedItemDataNamedAmount { id = Potato };
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = Plank, amount = 5, name = "Wood Plank" });
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = 60003, amount = 20, name = "Mana" });
        return recipe;
    }

    // Crafting Book tracks a recipe without its station.
    static void FromElsewhere()
    {
        World();
        Action track = () => TrackAnything.Plugin.Track("Recipe 1200 - Potato", "Potato", new System.Collections.Generic.Dictionary<int, int> { { Plank, 4 } }, "Furnace, Nel'Vari", "", 0f, 0f);
        track();
        Is(TrackAnything.Plugin.Tracks("Recipe 1200 - Potato") + " " + Logged + " " + Needs, "True Craft: Potato 2003x4", "tracked from another mod");
        track();
        Is(TrackAnything.Plugin.Tracks("Recipe 1200 - Potato") + Logged, "False", "and off");
    }

    // As What To Do puts them there.
    static void Todo()
    {
        World();
        Action<string> put = title => TrackAnything.Plugin.Put("todo gift Lynn", title, "They like your Tea", "Give it", "Lynn", null, 0f, 0f, new Dictionary<int, int>());
        put("A gift for Lynn");
        Is(Logged + " " + Saved, "A gift for Lynn 0", "in the log, not in the save");
        var quest = First.quest;
        Is(quest.questAsset.questProgressRequirements.Single().progressName, "Give it", "with what is left to do");
        Is(TrackAnything.Plugin.Whom(quest.name), "Lynn", "and with whom");
        Is(TrackAnything.Plugin.Whom("another"), null, "nobody for a quest of the game");
        put("A gift for Lynn!");
        Is(Logged, "A gift for Lynn!", "brought up to date, not doubled");
        World(true);
        Call(plugin, "Update");
        Is(string.Join(",", TrackAnything.Plugin.Chosen().ToArray()), "todo gift Lynn", "there after a restart");
        TrackAnything.Plugin.Drop("todo gift Lynn");
        TrackAnything.Plugin.Drop("todo gift Lynn");
        Is(Logged + TrackAnything.Plugin.Chosen().Count, "0", "off");
    }

    static void Signs()
    {
        World();
        UnityEngine.Object.scene.Clear();
        ScenePortalManager.ActiveSceneIndex = 7;
        var soon = Sign("Later");
        soon.Usable(false);
        UnityEngine.Object.scene.AddRange(new UnityEngine.Object[] { Sign(), Sign(null), soon });
        Call(plugin, "Update");
        Is(TrackAnything.Plugin.Broken().Count, 0, "none seen yet");
        Time.unscaledTime += 3f;
        Call(plugin, "Update");
        var searches = UnityEngine.Object.searches;
        Time.unscaledTime += 30f;
        Call(plugin, "Update");
        Is(UnityEngine.Object.searches, searches, "looked for once");
        World(true);
        UnityEngine.Object.scene.Clear();
        var one = TrackAnything.Plugin.Broken().Single();
        Is(one[3] + " " + one[6].Contains(Plank + ":80") + " " + one[6].Contains(Gold + ":6000"), "NorthTownCenter True True", "remembered, but not one that can't be repaired yet");
        TrackAnything.Plugin.ToggleRepair(one[0]);
        Is(TrackAnything.Plugin.Chosen().Single(), one[0], "tracked from afar");
        GameSave.Instance.world.Add("RestoringCafe");
        Is(TrackAnything.Plugin.Broken().Count, 0, "gone once repaired");
    }

    static void Recipes()
    {
        World();
        Hold(60003, 50);
        var table = new CraftingTable();
        table.Title("Basic Furniture");
        var recipe = Recipe();
        recipe.cheaper = 1;
        var panel = new CraftingPanel();
        panel.Initialize(table, recipe);
        Is(Button(panel), "Track", "a recipe out of reach");
        Click(panel);
        Is(Button(panel), "Stop", "tracked");
        Is(Logged, "Craft: Potato", "in the log");
        Is(Needs, "2003x4", "at the player's own price, without mana");
        Is(First.quest.questAsset.overrideTurnInText, "4 Wood Plank\n - Craft it, Basic Furniture, Sun Haven North", "a table takes from chests by itself, and where to make it");
        Click(panel);
        Is(Logged, "", "and off");
        Click(panel);
        table.Craft(recipe);
        Is(Logged, "Craft: Potato", "a craft that can't be paid doesn't count");
        Hold(Plank, 9);
        panel.Initialize(table, recipe);
        Is(Button(panel), "Stop", "still there with everything in the bag");
        table.Craft(recipe);
        Is(table.crafted, 1, "made");
        Is(Logged, "", "so it goes");
        Is(table.refreshes, 1, "and the window catches up");
        panel.Initialize(table, recipe);
        Is(Button(panel), null, "nothing to track while it can be made");
        var tome = new CraftingPanel();
        Hold(Plank, 0);
        tome.Initialize(table, Recipe(new SkillTomeRecipe()));
        Is(Button(tome), null, "skill tomes want something else each day");
    }

    static void Breaking()
    {
        World();
        ItemInfoDatabase.Instance.allItemSellInfos.Remove(Gold);
        Sign().Interact(0);
        Talk.Pick(2);
        Is(Logged, "Repair: Café", "an item the game doesn't know");
        Is(Needs, "2003x80", "is left out");
        NPCManager.Instance = null;
        log.Refresh();
        NPCManager.Instance = new NPCManager();

        var broken = Snaccoon("QuarrySnaccoon", 0);
        broken.sellingInventory = null;
        broken.Interact(0);
        Is(Talk.Options, "", "a Snaccoon that can't be read");
        Talk.Pick(1);
        Is(broken.opened, 1, "still opens");
        Call(plugin, "Update");
        Is(stack.shown.Last(), "Track Anything: tracking Snaccoons is off, the game changed", "told");
        Is(Logged, "Repair: Café", "the others go on");

        QuestManager.Instance = null;
        World(true);
        var folder = Path.Combine(Application.persistentDataPath, "TrackAnything");
        Is(Logged, "Repair: Café", "before the disk fails");
        Directory.Delete(folder, true);
        File.WriteAllText(folder, "in the way");
        Sign("RestoringSalon").Interact(0);
        Talk.Pick(2);
        Call(plugin, "Update");
        Is(stack.shown.Last(), "Track Anything: tracking is off, the game changed", "a list that can't be written");
        Is(Logged, "", "takes its quests out of the log");
        Is(Saved, 0, "and leaves nothing behind");
    }

    static int Main()
    {
        Repairs();
        LogButtons();
        Snaccoons();
        FedFromChests();
        Recipes();
        Todo();
        Signs();
        FromElsewhere();
        Breaking();
        return Done();
    }
}
