using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using static Testing;

namespace TrackAnything
{
    static class Plugin
    {
        internal static Dictionary<string, string> who = new Dictionary<string, string>();
        public static string Whom(string quest)
        {
            string npc;
            return who.TryGetValue(quest, out npc) ? npc : null;
        }
    }
}

static class Test
{
    const int Medicine = 21010;
    static QuestList log;
    static NPCAI doctor;
    static QuestGuide.Plugin plugin;

    static void World(string scene)
    {
        plugin = Launch<QuestGuide.Plugin>(QuestGuide.Plugin.Id);
        log = new QuestList();
        Player.Instance = new Player { QuestList = log };
        doctor = Npc("Hospital", 50f, 60f);
        doctor.LocalizedActualNPCName = "Dr. Wornhardt";
        NPCManager.Instance = new NPCManager();
        NPCManager.Instance.npcs["Wornhardt"] = doctor;
        NPCManager.Instance.npcs["Kitty"] = Npc("Town10", 100f, 0f);
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        ItemInfoDatabase.Instance.allItemSellInfos[Medicine] = new ItemSellInfo { name = "Medicine" };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        Named("Town10", "Sun Haven");
        Named("Hospital", "Hospital");
        Named("HerbStore", "Catherine's Store");
        GameSave.Instance = new GameSave();
        UIHandler.Instance = new UIHandler();
        UIHandler.InventoryOpen = true;
        DayCycle.Day = 5;
        DayCycle.Instance = new DayCycle();
        QuestTracker.Instance = new QuestTracker();
        QuestTracker.Instance.transform.SetParent(new Transform(), false);
        Enter(scene);
    }

    static NPCAI Npc(string scene, float x, float y)
    {
        var npc = new NPCAI { Scene = scene, LocalizedActualNPCName = "Kitty" };
        npc.transform.position = new Vector3(x, y, 0f);
        return npc;
    }

    static void Named(string scene, string name)
    {
        SceneSettingsManager.Instance.sceneNameDictionary[scene] = new SceneSettings { formalSceneName = name };
    }

    // Each exit is "scene x y".
    static void Enter(string scene, params string[] exits)
    {
        ScenePortalManager.ActiveSceneName = scene;
        UnityEngine.Object.scene.Clear();
        foreach (var e in exits)
        {
            var f = e.Split(' ');
            var portal = new ScenePortalSpot();
            portal.LeadTo(f[0]);
            portal.transform.position = new Vector3(float.Parse(f[1]), float.Parse(f[2]), 0f);
            UnityEngine.Object.scene.Add(portal);
        }
    }

    static QuestBundle Add(string name, QuestAsset asset)
    {
        asset.name = name;
        asset.questName = name;
        var b = log.Add(name, new Quest { questAsset = asset });
        log.Refresh();
        return b;
    }

    static QuestAsset Fetch()
    {
        var asset = new QuestAsset { npcToTurnInTo = "Wornhardt" };
        var need = new ItemCollectionQuestRequirement();
        need.items2.Add(new SerializedItemDataAmount { id = Medicine });
        asset.itemRequirements.Add(need);
        return asset;
    }

    static QuestAsset Steps(string end, params string[] steps)
    {
        var asset = new QuestAsset { npcToTurnInTo = "", endTex = end };
        foreach (var s in steps)
        {
            var need = new QuestProgressRequirement { progressName = "Do " + s };
            need.questProgress.Add(new QuestProgress { progress = s });
            asset.questProgressRequirements.Add(need);
        }
        return asset;
    }

    static GameObject Button(QuestBundle b)
    {
        var t = b.questPanel.transform.Find(QuestGuide.Plugin.ButtonName);
        return t && t.gameObject.activeSelf ? t.gameObject : null;
    }

    static string Label(QuestBundle b) { return Button(b).transform.Find("Label").GetComponent<TextMeshProUGUI>().text; }
    static void Click(QuestBundle b) { Button(b).GetComponent<Button>().onClick.Invoke(); }

    static string Tick()
    {
        Time.unscaledTime += 1f;
        Call(plugin, "Update");
        return QuestGuide.Plugin.Shown;
    }

    static string Target()
    {
        var t = QuestGuide.Plugin.Target;
        return t.HasValue ? t.Value.x + " " + t.Value.y : "none";
    }

    static void FetchQuest()
    {
        World("Town10");
        Enter("Town10", "Hospital 10 20", "HerbStore 30 40", "HerbStore 3 4");
        var b = Add("JustWhatTheDoctorOrderedQuest", Fetch());
        Is(Label(b), "Guide me", "a quest with a known place gets a button");
        Click(b);
        Is(UIHandler.InventoryOpen, false, "the log closes");
        Is(Tick(), "Get Medicine from Herb Merchant | Catherine's Store", "first the shop");
        Is(Target(), "3 4", "through its nearest door");
        log.Refresh();
        Is(Label(b), "Stop", "the button now stops it");
        Enter("HerbStore", "Town10 0 0");
        Is(Tick(), "Get Medicine from Herb Merchant | ", "inside the shop");
        Is(Target(), "87.7 77.3", "to the merchant");
        Player.Instance.Inventory.held[Medicine] = 1;
        Is(Tick(), "Talk to Dr. Wornhardt | Hospital, through Sun Haven", "with the item, on to the doctor");
        Is(Target(), "0 0", "out of the shop");
        Enter("Hospital");
        Tick();
        Is(Target(), "50 60", "to the doctor");
        doctor.transform.position = new Vector3(55f, 66f, 0f);
        Tick();
        Is(Target(), "55 66", "who walks around");
        Player.Instance.Inventory.held.Clear();
        Is(Tick().StartsWith("Get Medicine"), true, "back to the shop when the item is gone");
        Click(b);
        Is(Tick(), null, "stopped by hand");
        Click(b);
        log.questLog.Remove(b.quest.name);
        Is(Tick(), null, "and over when the quest is");
    }

    static void OtherQuests()
    {
        World("Town10");
        var fish = Fetch();
        fish.itemRequirements[0].items2[0].id = 5;
        Is(Button(Add("fish", fish)), null, "an item with no known place: no button");
        var b = Add("Wait", Steps("", "wait"));
        Is(Button(b), null, "a step with no known place");
        b = Add("board", new QuestAsset());
        Is(Label(b), "Guide me", "a finished board quest");
        b.quest.done = false;
        log.Refresh();
        Is(Button(b), null, "monsters still to kill");
        Is(Button(Add("absent", new QuestAsset { npcToTurnInTo = "Nobody" })), null, "an NPC not in the world");
        var parked = Add("parked", new QuestAsset { npcToTurnInTo = "Wornhardt" });
        doctor.transform.position = new Vector3(-2000f, 0f, 0f);
        log.Refresh();
        Is(Button(parked), null, "an NPC who isn't out");

        b = Add("LynnHangout1Quest", Steps("", "meet"));
        b.quest.progress["start"] = BitConverter.GetBytes(5f);
        Click(b);
        Is(Tick(), "Meet at 10:00-12:00, from tomorrow | ", "a hangout");
        DayCycle.Day = 6;
        Is(Tick(), "Meet at 10:00-12:00 | ", "the next day");
        Is(Target(), "259.8 233.7", "at its spot");

        b = Add("TopisStudiesQuest", Steps("Thanks!", "notebook"));
        b.quest.questAsset.npcToTurnInTo = "Kitty";
        Click(b);
        Is(Tick(), "Do notebook | ", "something to pick up");
        Is(Target(), "289.9 252.6", "where it lies");
        b.quest.progress["notebook"] = BitConverter.GetBytes(1f);
        Is(Tick(), "Talk to Kitty | ", "then the NPC");

        b.quest.questAsset.nextQuest = new QuestAsset { name = "board" };
        Tick();
        log.questLog.Remove("TopisStudiesQuest");
        Is(Tick(), "No place to point at for this step | ", "goes on with the story's next quest");
        Enter("Nowhere");
        log.GetQuest("board").done = true;
        Is(Tick(), "Talk to Kitty | Sun Haven, no way there on foot", "from a place without known exits");
        Enter("");
        Tick();
        Player.Instance = null;
        Tick();
    }

    // For Gift Notes and Crafting Book.
    static void LedElsewhere()
    {
        World("Town10");
        Enter("Town10", "Hospital 10 20");
        Is(QuestGuide.Plugin.Lead("Gift for Dr. Wornhardt", "Give them a gift", "Wornhardt", null, 0f, 0f), false, "no quest whose card it could copy");
        var b = Add("board", new QuestAsset());
        UIHandler.InventoryOpen = true;
        Is(QuestGuide.Plugin.Lead("Gift for Dr. Wornhardt", "Give them a gift", "Wornhardt", null, 0f, 0f), true, "to an NPC");
        Is(UIHandler.InventoryOpen, false, "the menu closes");
        Is(Tick(), "Give them a gift | Hospital", "the way there");
        Is(Target(), "10 20", "through the door");
        Is(QuestGuide.Plugin.Leading(), "Gift for Dr. Wornhardt", "which one it is");
        Is(Label(b), "Guide me", "no quest is guided");
        Enter("Hospital");
        Is(Tick(), "Give them a gift | ", "inside");
        Player.Instance.transform.position = new Vector3(49f, 60f, 0f);
        Is(Tick(), null, "over once there");
        QuestGuide.Plugin.Lead("Anvil", "Craft it here", null, "Hospital", 90f, 60f);
        Tick();
        Is(Target(), "90 60", "to a spot");
        Click(b);
        Is(QuestGuide.Plugin.Leading(), null, "a quest takes over");
        Click(b);
        QuestGuide.Plugin.Lead("Anvil", "Craft it here", null, "Hospital", 90f, 60f);
        QuestGuide.Plugin.Lead("Anvil", "Craft it here", null, "Hospital", 90f, 60f);
        Is(Tick(), null, "the same again stops it");

        ItemInfoDatabase.Instance.allItemSellInfos[1100] = new ItemSellInfo { name = "Copper Ore" };
        Player.Instance.Inventory.held[1100] = 2;
        Is(QuestGuide.Plugin.Fetch(1100, 5), true, "to where an item comes from");
        Is(Tick().StartsWith("Mine Copper Ore, floors 1 to 38 of the mines"), true, "said how");
        Player.Instance.Inventory.held[1100] = 7;
        Is(Tick(), null, "until there is enough");
        Is(QuestGuide.Plugin.Fetch(1, 5), false, "not when nobody knows");
    }

    // As Track Anything makes them.
    static void OwnPlace()
    {
        const int Gold = 60000;
        World("Town10");
        ItemInfoDatabase.Instance.allItemSellInfos[Gold] = new ItemSellInfo { name = "Gold" };
        var repair = Fetch();
        repair.npcToTurnInTo = "";
        repair.endTex = null;
        repair.itemRequirements[0].items2.Insert(0, new SerializedItemDataAmount { id = Gold, amount = 100 });
        repair.turnInMap = "Town10";
        repair.turnInLocation = new Vector2(30f, 40f);
        repair.overrideTurnInText = "Repair it";
        Click(Add("repair", repair));
        Is(Tick().StartsWith("Get Medicine"), false, "a source meant for another quest");
        Is(Tick(), "Still lacking Gold | ", "nothing it lacks has a known source: the place itself");
        Is(Target(), "30 40", "where the quest says");
        Player.Instance.Inventory.held[Gold] = 100;
        Player.Instance.Inventory.held[Medicine] = 1;
        Is(Tick(), "Repair it | ", "with everything, back there");
        Is(Target(), "30 40", "to the same spot");
    }

    static void SomeoneOfTheirs()
    {
        World("Town10");
        Enter("Town10", "Hospital 10 20");
        Is(QuestGuide.Plugin.Guide("gift"), false, "no such quest");
        var b = Add("gift", new QuestAsset { npcToTurnInTo = "", endTex = null });
        TrackAnything.Plugin.who["gift"] = "Wornhardt";
        Is(QuestGuide.Plugin.Guide("gift"), true, "to whom Track Anything says");
        Tick();
        Is(Target(), "10 20", "through the door");
        TrackAnything.Plugin.who.Clear();
    }

    static QuestTrackingDescription Card()
    {
        var t = QuestTracker.Instance.transform.parent.Find("QuestGuide");
        var c = t ? t.GetComponent<QuestTrackingDescription>() : null;
        return c && !c.gameObject.destroyed && c.gameObject.activeSelf ? c : null;
    }

    static Sprite ArrowOn(QuestTrackingDescription card) { return card.transform.Find("Arrow").GetComponent<Image>().sprite; }

    // Real lines of places.txt.
    static void Sources()
    {
        const int Peas = 11073, PeaSeeds = 12073, Bar = 1200, Ore = 1100, Log = 2002, Jam = 3060;
        World("Town10");
        NPCManager.Instance.npcs["Herb Merchant"] = Npc("HerbStore", 87f, 77f);
        NPCManager.Instance.npcs["Herb Merchant"].LocalizedActualNPCName = "Catherine";
        foreach (var named in new Dictionary<int, string> { { Peas, "Peas" }, { PeaSeeds, "Pea Seeds" }, { Bar, "Copper Bar" }, { Ore, "Copper Ore" }, { Log, "Log" } })
            ItemInfoDatabase.Instance.allItemSellInfos[named.Key] = new ItemSellInfo { name = named.Value };
        var held = Player.Instance.Inventory.held;
        var fetch = Fetch();
        fetch.itemRequirements[0].items2[0].id = Peas;
        fetch.itemRequirements[0].items2[0].amount = 4;
        Click(Add("PeasAndThankYou", fetch));
        Is(Tick(), "Grow Peas: 12 days, only in Spring\nNone planted yet? Get Pea Seeds from Catherine | Catherine's Store", "a crop starts with its seeds");
        held[PeaSeeds] = 1;
        Is(Tick().StartsWith("Grow Peas: 12 days, only in Spring\nPlant your Pea Seeds | "), true, "then the farm");
        DayCycle.Instance.Season = Season.Fall;
        Is(Tick(), "Grow Peas: 12 days, only in Spring | ", "out of season");
        Is(Target(), "none", "nowhere to go");

        fetch.itemRequirements[0].items2[0].id = Bar;
        Is(Tick().StartsWith("Make Copper Bar (Furnace): 12 Copper Ore, 4 Log\nMine Copper Ore, floors 1 to 38 of the mines"), true, "a craft, then what it lacks");
        Enter("mines20");
        Is(Tick(), "Make Copper Bar (Furnace): 12 Copper Ore, 4 Log\nMine Copper Ore, floors 1 to 38 of the mines\nIt is on this floor | ", "in the mine");
        held[Ore] = 12;
        Is(Tick(), "Make Copper Bar (Furnace): 12 Copper Ore, 4 Log\nGet Log\nChop down trees | ", "the next one");
        held[Log] = 4;
        Is(Tick(), "Make Copper Bar (Furnace): 12 Copper Ore, 4 Log\nYou have it all | ", "all there");
        fetch.itemRequirements[0].items2[0].id = Jam;
        Is(Tick().StartsWith("Make "), true, "jam, over several steps");
        Is(Tick().Split('\n').Length <= 8, true, "not told without end");
        fetch.itemRequirements[0].items2[0].id = 2102;
        Is(Tick().Contains("on the beach"), true, "shells");
    }

    static void Screen()
    {
        World("Town10");
        var b = Add("board", new QuestAsset());
        Click(b);
        Tick();
        var card = Card();
        Is(card.questName.text, "board", "the card's title");
        Is(card.questDescription.text, "Talk to Kitty\n<color=#FFD666>100 steps</color>", "and what it says");
        Is(card.GetComponent<CanvasGroup>().blocksRaycasts, false, "clicks go through it");
        Is(card.GetComponent<RectTransform>().anchoredPosition.y, -10f, "at the top of the screen");
        var bar = new HelpObjective();
        UnityEngine.Object.scene.Add(bar);
        Tick();
        Is(card.GetComponent<RectTransform>().anchoredPosition.y, -60f, "under the game's help bar");
        UnityEngine.Object.scene.Add(new HelpObjective());
        Tick();
        Is(card.GetComponent<RectTransform>().anchoredPosition.y, -92f, "under two of them");
        UnityEngine.Object.scene.Clear();
        Tick();
        Is(card.GetComponent<RectTransform>().anchoredPosition.y, -10f, "and back up");
        Is(ReferenceEquals(ArrowOn(card), QuestGuide.Arrow.Pointing(0f)), true, "straight right");
        NPCManager.Instance.npcs["Kitty"].transform.position = new Vector3(0f, 141.42135f, 0f);
        Tick();
        Is(ReferenceEquals(ArrowOn(card), QuestGuide.Arrow.Pointing(90f)), true, "up");
        Is(card.questDescription.text.Contains("100 steps"), true, "a step north counts like one east");
        Enter("Nowhere");
        Tick();
        Is(card.transform.Find("Arrow").gameObject.activeSelf, false, "no arrow without a way there");
        Enter("Town10");
        Cutscene.Active = true;
        Tick();
        Is(Card(), null, "nothing over cutscenes");
        Cutscene.Active = false;
        UIHandler.InventoryOpen = true;
        Tick();
        Is(Card(), null, "nor menus");
        UIHandler.InventoryOpen = false;
        Tick();
        Is(ReferenceEquals(Card(), card), true, "the same card comes back");
        Click(b);
        Tick();
        Is(card.gameObject.destroyed, true, "gone when stopped");
    }

    static void ArrowPicture()
    {
        QuestGuide.Arrow.Pointing(7 * 11.25f - 360f);
        Is(ReferenceEquals(QuestGuide.Arrow.Pointing(359f), QuestGuide.Arrow.Pointing(0f)), true, "a full turn is the start");
        Is(ReferenceEquals(QuestGuide.Arrow.Pointing(-90f), QuestGuide.Arrow.Pointing(270f)), true, "down either way");
        QuestGuide.Arrow.Pointing(22.5f);
        var p = Texture2D.last.pixels;
        var middle = QuestGuide.Arrow.Size / 2;
        Is(p[middle, middle].a, 1f, "filled in the middle");
        Is(p[0, 0].a, 0f, "clear in the corner");
    }

    static void Rules()
    {
        var places = QuestGuide.Places.Read(new StringReader(
            "# a comment\nexit a b\nexit b c key1,key2\nexit a d\nexit d e\nexit e c\nquest Q step:total!one at a 1 2\nquest Q step:total!two at b 3 4\nshop 7 npc Old Man\nquest Q item:7 at c\n"));
        Is(places.Walk("a", k => true)["c"].Count, 2, "the short way");
        Is(places.Walk("a", k => k == "key1")["c"].First, "d", "around a door missing one of its keys");
        Is(places.Walk("z", k => true).Count, 1, "an unknown scene");
        Is(places.Step("Q", "total", p => p == "one")[0].X, 3f, "only the parts not done yet");
        Is(places.Item("Q", 7)[0].Exact, false, "a quest's own source first");
        Is(places.Item("R", 7).Count, 0, "only its own");
        Is(places.Shop(7, 0)[0].Npc, "Old Man", "a shop");
    }

    static void Breaking()
    {
        World("Town10");
        var stack = NotificationStack.Instance = new NotificationStack();
        var b = Add("board", new QuestAsset());
        Click(b);
        NPCManager.Instance = null;
        Tick();
        Tick();
        NPCManager.Instance = new NPCManager();
        Is(string.Join("|", stack.shown.ToArray()), "Quest Guide: guiding to quests is off, the game changed", "told once");
        Is(Card(), null, "and nothing on screen");
        Is(Button(Add("next", new QuestAsset())), null, "no new buttons");
    }

    static int Main()
    {
        Rules();
        FetchQuest();
        OtherQuests();
        OwnPlace();
        SomeoneOfTheirs();
        LedElsewhere();
        Sources();
        Screen();
        ArrowPicture();
        Breaking();
        return Done();
    }
}
