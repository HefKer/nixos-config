using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using static Testing;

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
        b.quest.progress["start"] = 5f;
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
        b.quest.progress["notebook"] = 1f;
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

    static QuestTrackingDescription Card()
    {
        var t = QuestTracker.Instance.transform.parent.Find("QuestGuide");
        var c = t ? t.GetComponent<QuestTrackingDescription>() : null;
        return c && !c.gameObject.destroyed && c.gameObject.activeSelf ? c : null;
    }

    static Sprite ArrowOn(QuestTrackingDescription card) { return card.transform.Find("Arrow").GetComponent<Image>().sprite; }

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
        Is(places.Item("R", 7)[0].Npc, "Old Man", "else a shop");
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
        Screen();
        ArrowPicture();
        Breaking();
        return Done();
    }
}
