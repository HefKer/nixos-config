using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Wish;
using static Testing;

static class Test
{
    const int Pie = 10, Coal = 11, Beer = 12, Tea = 13, Ring = 6107;
    static GiftNotes.Plugin plugin;
    static QuestList log;
    static Relationships tab;
    static NPCAI lynn, wesley;

    static void World(string settings = "", bool keep = false)
    {
        var data = Path.Combine(Directory.GetCurrentDirectory(), "data");
        if (!keep && Directory.Exists(data)) Directory.Delete(data, true);
        Application.persistentDataPath = data;
        plugin = Launch<GiftNotes.Plugin>(GiftNotes.Plugin.Id, settings);
        LocalizeText.terms.Clear();
        log = new QuestList();
        Player.Instance = new Player { QuestList = log };
        tab = new Relationships();
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" } };
        NPCManager.Instance = new NPCManager();
        lynn = Npc("Lynn", 10);
        wesley = Npc("Wesley", 18);
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        Item(Pie, "Pot Pie");
        Item(Coal, "Coal");
        Item(Beer, "Bitter Beer");
        Item(Tea, "Tea");
        DayCycle.Instance = new DayCycle();
        DayCycle.Day = 5;
    }

    static void Item(int id, string name) { ItemInfoDatabase.Instance.allItemSellInfos[id] = new ItemSellInfo { name = name }; }

    static NPCAI Npc(string name, int birthday)
    {
        var table = new NPCGiftTable { birthDay = birthday };
        table.tastes[Pie] = 4;
        table.tastes[Coal] = -1;
        table.tastes[Tea] = 3;
        var npc = new NPCAI { LocalizedActualNPCName = name };
        npc.Setup(name, table);
        NPCManager.Instance._npcs[name] = npc;
        GameSave.Instance.CurrentSave.characterData.Relationships[name] = 5f;
        return npc;
    }

    static void Give(NPCAI npc, int item, int hearts = 1)
    {
        bool answered;
        npc.GiftResponse(new ItemData { id = item, hearts = hearts }, out answered);
    }

    static void Inspect(string key, string text, Inspectable what = null)
    {
        what = what ?? new Inspectable();
        what.keyInspectionText = key;
        what.inspectionText = LocalizeText.terms[key] = text;
        what.Interact(0);
    }

    // As the player reads it, without the colours.
    static string Tip(string npc)
    {
        var popup = tab.Open(npc).npcImage.gameObject.GetComponent<Popup>();
        return popup ? popup.description.Replace("<color=#FFFFFF>", "").Replace("</color>", "") : null;
    }

    static QuestTrackingDescription Card()
    {
        log.Refresh();
        var t = log.Tracked.Find("Birthday");
        return t && !t.gameObject.destroyed ? t.GetComponent<QuestTrackingDescription>() : null;
    }

    static void Gifts()
    {
        World();
        Is(Tip("Lynn"), "Nothing known yet. Give a gift, or look around their home.", "nothing is told before it is found out");
        Is(tab.Open("Lynn").npcImage.gameObject.GetComponent<Popup>().text, "Gifts for Lynn", "whose notes");
        Give(lynn, Pie);
        Give(lynn, Coal);
        Give(lynn, Beer);
        Give(lynn, Tea);
        Give(lynn, Pie);
        Give(lynn, Ring);
        Is(Tip("Lynn"), "Loves: Pot Pie\nLikes: Tea\nOkay with: Bitter Beer\nDislikes: Coal", "each gift by how it was taken");
        Is(Tip("Wesley").StartsWith("Nothing"), true, "only about who got it");
        wesley.rejects = true;
        Give(wesley, Pie);
        Is(Tip("Wesley").StartsWith("Nothing"), true, "a refused gift says nothing");
        World("", true);
        Is(Tip("Lynn").StartsWith("Loves: Pot Pie\n"), true, "remembered after a restart");
        GameSave.Instance.CurrentSave = new GameSaveData { fileName = "Other.save" };
        Is(Tip("Lynn").StartsWith("Nothing"), true, "per character");
        GameSave.Instance.CurrentSave = new GameSaveData();
        GameSave.Instance.CurrentSave.characterData.characterName = "New/One";
        Give(lynn, Pie);
        Is(Tip("Lynn"), "Loves: Pot Pie", "a character not saved yet");
    }

    static void Read()
    {
        World();
        Inspect("Lynn.Examinable03", "They smell like <color=#39CCFF>Cream Seltzer</color>. Remains of <color=#39CCFF>Egg Hash.</color>");
        Inspect("Lynn.Examinable05", "Just a chair.");
        Inspect("WG.Examinable.46", "Advertising <color=#39CCFF>Christine's Seed Stall</color>");
        Inspect("Claude.Examinable04", "<color=#39CCFF>Steak</color>. Absolutely vile.");
        Is(Tip("Lynn"), "Seen at their home: Cream Seltzer, Egg Hash", "what an object at home hints at");
        Npc("Claude", 24);
        Inspect("Claude.Examinable04", "<color=#39CCFF>Steak</color>. Absolutely vile.");
        Is(Tip("Claude"), "Dislikes: Steak", "a hint against something");
        LocalizeText.terms["RNPC.Lynn.Likes"] = "Pot Pie, Hot Chocolate, and Mithril Bar";
        Inspect("Lynn.Examinable01", "<color=#39CCFF>Copper Bars</color>", new MagazineInspectable());
        Is(Tip("Lynn").Contains("journal"), false, "not before the game says it was read");
        GameSave.Instance.progress.Add("LynnMagazine");
        Is(Tip("Lynn"), "From their journal: Pot Pie, Hot Chocolate, and Mithril Bar\nSeen at their home: Cream Seltzer, Egg Hash", "the journal's list, also when read before the mod");
        World("", true);
        LocalizeText.terms["Lynn.Examinable03"] = "<color=#39CCFF>Cream Seltzer</color>";
        Is(Tip("Lynn"), "Seen at their home: Cream Seltzer", "remembered after a restart");
    }

    static void Birthday()
    {
        World();
        log.Add("quest", new Quest { questAsset = new QuestAsset() });
        Is(Card(), null, "no card on other days");
        DayCycle.Day = 18;
        var card = Card();
        Is(card.questName.text, "Wesley's birthday", "a card on the day");
        Is(card.questDescription.text, "- Give them a gift today", "without spoiling anything");
        Is(card.GetComponent<RectTransform>().anchoredPosition.y, 40f + 33f / 2f, "above the quests");
        Is(log.Tracked.sizeDelta.y, 40f + 33f + 6f, "which make room");
        Is(ReferenceEquals(Card(), card), true, "the same card stays");
        LocalizeText.terms["RNPC.Wesley.Likes"] = "Honey, Snobfish, Grapes, and Tea";
        GameSave.Instance.progress.Add("WesleyMagazine");
        Is(Card().questDescription.text, "- Give them a gift today\n- Likes Honey, Snobfish, Grapes", "ideas from the journal");
        Give(wesley, Tea);
        Give(wesley, Pie);
        Is(Card().questDescription.text, "- Give them a gift today\n- Likes Pot Pie, Tea", "best what was tried");
        wesley.gaveGiftForDay = true;
        Is(Card(), null, "gone after the gift");
        wesley.gaveGiftForDay = false;
        Is(Card() != null, true, "back");
        DayCycle.Instance.Season = Season.Fall;
        Is(Card(), null, "not in another season");
        DayCycle.Instance.Season = Season.Spring;
        GameSave.Instance.CurrentSave.characterData.Relationships.Remove("Wesley");
        Is(Card(), null, "nobody you haven't met");
        GameSave.Instance.CurrentSave.characterData.Relationships["Wesley"] = 0f;
        wesley.rejects = true;
        Is(Card(), null, "nor who takes no gifts yet");
        World("[Birthdays]\nShow birthdays = false\n");
        log.Add("quest", new Quest { questAsset = new QuestAsset() });
        DayCycle.Day = 18;
        Is(Card(), null, "switched off");
        World();
        DayCycle.Day = 18;
        Is(Card(), null, "without quests the game shows no list");
    }

    static void Files()
    {
        World();
        var file = Path.Combine(Application.persistentDataPath, "GiftNotes", "Fire Boah.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, "nonsense\ngift Lynn x 4\ngift Lynn 10 4\nread\n\n");
        Is(Tip("Lynn"), "Loves: Pot Pie", "broken lines are skipped");
        Give(lynn, 99);
        Is(Tip("Lynn"), "Loves: Pot Pie", "an item the game no longer has");
    }

    static void Breaking()
    {
        World();
        log.Add("quest", new Quest { questAsset = new QuestAsset() });
        DayCycle.Day = 18;
        var stack = NotificationStack.Instance = new NotificationStack();
        var card = Card();
        DayCycle.Instance = null;
        Is(Card(), null, "the card goes when its part breaks");
        Is(card.gameObject.destroyed, true, "for good");
        Call(plugin, "Update");
        Call(plugin, "Update");
        Is(string.Join("|", stack.shown.ToArray()), "Gift Notes: showing birthdays is off, the game changed", "told once");
        Give(lynn, Pie);
        Is(Tip("Lynn"), "Loves: Pot Pie", "the notes go on");
    }

    static int Main()
    {
        Gifts();
        Read();
        Birthday();
        Files();
        Breaking();
        return Done();
    }
}
