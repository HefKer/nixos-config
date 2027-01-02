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

namespace QuestGuide
{
    // As our own Quest Guide offers it.
    public static class Plugin
    {
        internal static string to;
        internal static readonly List<string> asked = new List<string>();
        public static bool Lead(string heading, string what, string npc, string scene, float x, float y)
        {
            asked.Add(npc);
            to = to == heading ? null : heading;
            return true;
        }
        public static string Leading() { return to; }
        internal static Func<List<string[]>> stops;
        public static bool Tour(string heading, Func<List<string[]>> stops)
        {
            Plugin.stops = stops;
            to = to == heading ? null : heading;
            return true;
        }
    }
}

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
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" }, CurrentWorld = new WorldData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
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

    static string Likers(int item)
    {
        string who;
        return GiftNotes.Plugin.LikedBy().TryGetValue(item, out who) ? who : null;
    }

    static string Meant(params string[] journal)
    {
        LocalizeText.terms["RNPC.Lynn.Likes"] = string.Join(", ", journal);
        return string.Join(" ", GiftNotes.Plugin.LikedBy().Keys.OrderBy(i => i).Select(i => i.ToString()).ToArray());
    }

    static void Liked()
    {
        World();
        Is(Likers(Pie), null, "nobody known to like it: no spoilers");
        Give(lynn, Pie);
        Give(wesley, Pie);
        Give(wesley, Tea);
        Give(lynn, Coal);
        Give(lynn, Beer);
        Is(Likers(Pie), "Lynn (loves), Wesley (loves)", "who a gift showed to love it");
        Is(Likers(Tea), "Wesley (likes)", "or like it");
        Is(Likers(Coal) ?? Likers(Beer), null, "not what they dislike or put up with");
        lynn.gaveGiftForDay = true;
        Is(Likers(Pie), "Wesley (loves), <color=#8C8C8C>Lynn (loves)</color>", "had their gift today: grey, last");
        GameSave.Instance.CurrentSave.characterData.Relationships.Remove("Wesley");
        Is(Likers(Tea), null, "not met by this character");

        World();
        Inspect("Lynn.Examinable03", "Smells of <color=#39CCFF>Pot Pie.</color>");
        Is(Likers(Pie), "Lynn (likes)", "a hint at home");
        Give(lynn, Beer);
        GameSave.Instance.progress.Add("LynnMagazine");
        Is(Meant("Tea", "and Bitter Beer"), Pie + " " + Tea, "the journal, except what a gift disproved");
        Item(20, "Fire Crystal");
        Item(21, "Tuna Sushi");
        Item(22, "Eel Sushi");
        Item(23, "Bush Gloves");
        Item(24, "Small Mana Tome");
        Item(25, "Large Mana Tome");
        Item(26, "Iron Sword");
        Item(27, "Swordfish");
        World("", true);
        foreach (var n in new[] { "20 Fire Crystal", "21 Tuna Sushi", "22 Eel Sushi", "23 Bush Gloves", "24 Small Mana Tome", "25 Large Mana Tome", "26 Iron Sword", "27 Swordfish" })
            Item(int.Parse(n.Substring(0, 2)), n.Substring(3));
        GameSave.Instance.progress.Add("LynnMagazine");
        Is(Meant("Fire Crystals", "All Sushi"), "20 21 22", "one of several, and a whole kind");
        Is(Meant("Any Gloves", "Small and Large Mana Tome"), "23 24 25", "other ways it is put");
        Is(Meant("Swords", "Something Else"), "26", "a kind by its plural, and nothing for unknown words");
        for (var i = 0; i < 8; i++) Give(Npc("Npc" + i, 1), Pie);
        Is(Likers(Pie).EndsWith(" and 2 more"), true, "a long list is cut");
    }

    static string Text(RelationshipPanel panel, string name)
    {
        var t = panel.transform.Find(name);
        return t && t.gameObject.activeSelf ? (t.Find("Label") ?? t).GetComponent<TextMeshProUGUI>().text : null;
    }

    static void TodaysRound()
    {
        World();
        var bag = Player.Instance.Inventory;
        Give(lynn, Pie);
        Give(lynn, Tea);
        bag.SetSlots(new SlotItemData(new NormalItem(Tea), 2, 0, null), new SlotItemData(new NormalItem(Coal), 1, 1, null), new SlotItemData(new NormalItem(Ring), 1, 2, null));
        Is(Tip("Lynn"), "You have for them: Tea\nLoves: Pot Pie\nLikes: Tea\nNot tried yet, in your bag: Coal", "what to give, and what to try");
        Is(Tip("Wesley"), "Nothing known yet. Give a gift, or look around their home.\nNot tried yet, in your bag: Tea, Coal", "someone new");
        ItemInfoDatabase.Instance.allItemSellInfos[Coal].itemType = ItemType.Tool;
        Is(Tip("Lynn").Contains("Coal"), false, "tools aren't gifts");
        var chest = new Chest { sellingInventory = new Inventory() };
        chest.sellingInventory.held[Pie] = 1;
        UnityEngine.Object.scene.Add(chest);
        Time.unscaledTime += 6f;
        Is(Tip("Lynn").StartsWith("You have for them: Pot Pie, Tea\n"), true, "chests around you too, best first");
        UnityEngine.Object.scene.Remove(chest);
        Time.unscaledTime += 6f;

        var panel = tab.Open("Lynn");
        Is(Text(panel, "GiftNotesOwned"), "<color=#92FF86>Tea</color>", "shown on the panel");
        Is(Text(panel, "GiftNotesGuide"), "Guide me", "with the way there");
        panel.transform.Find("GiftNotesGuide").GetComponent<Button>().onClick.Invoke();
        Is(QuestGuide.Plugin.asked.Last() + " " + QuestGuide.Plugin.to, "Lynn Gift for Lynn", "Quest Guide leads");
        Is(Text(tab.Open("Lynn"), "GiftNotesGuide"), "Stop", "and stops");
        Is(Text(tab.Open("Wesley"), "GiftNotesGuide"), "Guide me", "each their own");
        Is(Text(tab.Open("Wesley"), "GiftNotesOwned"), "", "nothing owned they like");
        lynn.gaveGiftForDay = true;
        panel = tab.Open("Lynn");
        Is(Text(panel, "GiftNotesOwned") ?? Text(panel, "GiftNotesGuide"), null, "done for today");
        lynn.gaveGiftForDay = false;
        lynn.rejects = true;
        Is(Text(tab.Open("Lynn"), "GiftNotesGuide"), null, "takes no gifts now");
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

    // As What To Do asks for it.
    static void Today()
    {
        World();
        Func<string> today = () => string.Join(" ", GiftNotes.Plugin.Today().Select(t => string.Join(",", t)).ToArray());
        Is(today(), "", "nothing known, nobody to visit");
        Give(lynn, Pie);
        lynn.gaveGiftForDay = false;
        Player.Instance.Inventory.held[Pie] = 1;
        Is(today(), "Lynn,Lynn," + Pie + ",", "who likes what is there");
        var hearts = GameSave.Instance.CurrentSave.characterData.Relationships;
        hearts["Lynn"] = 50f;
        Is(today() + GiftNotes.Plugin.LikedBy().Count, "0", "nobody who can't like the player more");
        lynn.dating = true;
        Is(today() + GiftNotes.Plugin.LikedBy().Count, "Lynn,Lynn," + Pie + ",1", "dating makes room for more");
        hearts["Lynn"] = 75f;
        Is(today(), "", "full again");
        lynn.married = true;
        Is(today(), "Lynn,Lynn," + Pie + ",", "and marriage");
        hearts["Wesley"] = 50f;
        DayCycle.Day = 18;
        Is(GiftNotes.Plugin.Birthdays().Count, 0, "their birthdays neither");
        hearts["Wesley"] = 5f;
        lynn.gaveGiftForDay = true;
        DayCycle.Day = 18;
        Is(today(), "Wesley,Wesley,0,birthday", "one gift a day, and a birthday even without one");
    }

    static string Stops()
    {
        Time.unscaledTime += 3f;
        return string.Join("|", QuestGuide.Plugin.stops().Select(s => s[0] + ";" + s[1]).ToArray());
    }

    static void GoingRound()
    {
        World();
        QuestGuide.Plugin.to = null;
        Give(lynn, Pie);
        Give(lynn, Tea);
        Give(wesley, Tea);
        Give(wesley, Pie);
        lynn.gaveGiftForDay = wesley.gaveGiftForDay = false;
        Player.Instance.Inventory.held[Pie] = 1;
        Is(string.Join(";", GiftNotes.Plugin.GiftRound()), "2;1;", "one pie does for one");
        Is(GiftNotes.Plugin.StartRound(), true, "starts");
        Is(Stops(), "Give Lynn your Pot Pie;Lynn|Wesley: any gift, nothing known they like;Wesley", "everyone, and what for whom");
        Is(GiftNotes.Plugin.GiftRound()[2], "on", "under way");
        Player.Instance.Inventory.held[Tea] = 1;
        Is(Stops(), "Give Lynn your Pot Pie;Lynn|Give Wesley your Tea;Wesley", "each a gift of their own");
        lynn.gaveGiftForDay = true;
        Is(Stops(), "Give Wesley your Pot Pie;Wesley", "one less");
        wesley.gaveGiftForDay = true;
        Is(Stops(), "", "done");
        QuestGuide.Plugin.to = null;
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
        Is(GiftNotes.Plugin.Birthdays().Count, 0, "nor a name for Farm Rounds");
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
        Is(string.Join(" ", GiftNotes.Plugin.Birthdays().ToArray()), "Wesley", "whose it is, for Farm Rounds");
        Give(wesley, Tea);
        Give(wesley, Pie);
        Is(Card().questDescription.text, "- Give them a gift today\n- Likes Pot Pie, Tea", "best what was tried");
        wesley.gaveGiftForDay = true;
        Is(Card(), null, "gone after the gift");
        Is(GiftNotes.Plugin.Birthdays().Count, 0, "from both");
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

    // Beside a person, the game's second key.
    static string Prompt(NPCAI npc) { return string.Join("|", npc.InteractionPoint.interactionText.ToArray()); }

    static void Hold(params int[] slotItemAmount)
    {
        var slots = Enumerable.Range(0, 50).Select(i => new SlotItemData(new NormalItem(0), 0, i, new Slot())).ToArray();
        for (var i = 0; i < slotItemAmount.Length; i += 3)
            slots[slotItemAmount[i]] = new SlotItemData(new NormalItem(slotItemAmount[i + 1]), slotItemAmount[i + 2], slotItemAmount[i], new Slot()) { id = slotItemAmount[i + 1] };
        Player.Instance.Inventory.SetSlots(slots);
        foreach (var item in ItemInfoDatabase.Instance.allItemSellInfos.Values) item.stackSize = 99;
        Time.unscaledTime += 6f;
    }

    static void Handing()
    {
        World();
        foreach (var id in new[] { Pie, Coal, Beer, Tea }) PSS.Database.items[id] = new ItemData { id = id };
        Prefabs.Instance = new Prefabs { ItemIcon = new ItemIcon() };
        var talk = DialogueController.Instance = new DialogueController();
        Hold(12, Beer, 2);
        Is(Prompt(lynn), "Lynn", "nothing known to like, and too few to try");
        lynn.Interact(1);
        Is(talk.shown, null, "so nothing to ask");

        Hold(12, Beer, 9, 13, Coal, 30);
        Is(Prompt(lynn), "Lynn|Give something new", "there is plenty");
        lynn.Interact(0);
        Is(talk.shown, null, "talking stays the game's");
        lynn.Interact(1);
        Is(talk.Options, "Coal (new, you have 30)|Bitter Beer (new, you have 9)|Not right now.", "the most plentiful first");
        talk.Pick(2);
        Is(lynn.gifts.Count + " " + lynn.gaveGiftForDay, "0 False", "nothing given");

        // Known from earlier days, one of them only in a chest.
        Give(lynn, Pie);
        Give(lynn, Tea);
        Give(lynn, Coal);
        var chest = new Chest { sellingInventory = new Inventory() };
        chest.sellingInventory.SetSlots(new SlotItemData(new NormalItem(Pie), 2, 0, new Slot()) { id = Pie });
        ChestManager.associatedChests[chest.sellingInventory] = chest;
        UnityEngine.Object.scene.Add(chest);
        Hold(12, Beer, 9, 13, Coal, 30, 14, Tea, 1);
        Is(Prompt(lynn), "Lynn|Give a gift: Pot Pie", "the one they love, from a chest");
        lynn.Interact(1);
        Is(talk.Options, "Pot Pie (loves, you have 2)|Tea (likes, you have 1)|Bitter Beer (new, you have 9)|Not right now.", "what they dislike isn't offered");
        lynn.Interact(1);
        talk.Pick(0);
        Is(string.Join(",", lynn.gifts.Select(g => g.ToString()).ToArray()), Pie.ToString(), "given");
        Is(chest.sellingInventory.Items[0].amount + "/" + chest.saves, "1/1", "taken from there");
        Is(talk.shown.dialogueText[0] + " " + ReferenceEquals(talk.bust, lynn), "Oh, a gift! True", "and they answer");
        talk.shown = null;
        Is(Prompt(lynn), "Lynn", "one a day");

        // The game fails: the item comes back.
        lynn.gaveGiftForDay = false;
        lynn.breaksGift = true;
        Time.unscaledTime += 6f;
        lynn.Interact(1);
        talk.Pick(1);
        Is(Player.Instance.Inventory.GetAmount(Tea), 1, "back in the bag");
        Is(Prompt(lynn), "Lynn", "and it is off");
        UnityEngine.Object.scene.Clear();
        ChestManager.associatedChests.Clear();
    }

    static void Waiting()
    {
        World();
        UIHandler.InventoryOpen = Cutscene.Active = GameManager.SceneTransitioning = false;
        foreach (var id in new[] { Coal }) PSS.Database.items[id] = new ItemData { id = id };
        Prefabs.Instance = new Prefabs { ItemIcon = new ItemIcon() };
        var talk = DialogueController.Instance = new DialogueController();
        System.Action<float> pass = seconds => { Time.unscaledTime += seconds; Call(plugin, "Update"); };
        Player.Instance.transform.position = lynn.transform.position = new Vector3(5f, 5f, 0f);
        lynn.FacingDirection = Direction.East;
        Hold(12, Coal, 30);
        lynn.Interact(1);
        Is(lynn.watchingPlayer, true, "stands still over the gift list");
        pass(60f);
        Is(lynn.watchingPlayer, true, "however long it takes");
        talk.Pick(1);
        pass(9f);
        Is(lynn.watchingPlayer, true, "and a while after");
        pass(2f);
        Is(lynn.watchingPlayer + " " + lynn.FacingDirection, "False East", "then goes on, looking as before");

        lynn.talks = wesley.talks = true;
        lynn.Interact(0);
        pass(0f);
        // The game's own end of a talk.
        lynn.watchingPlayer = false;
        pass(1f);
        Is(lynn.watchingPlayer, true, "after a talk too");
        wesley.Interact(0);
        Is(lynn.watchingPlayer + " " + lynn.FacingDirection + " " + wesley.watchingPlayer, "False East True", "one at a time");
        Player.Instance.transform.position = new Vector3(15f, 5f, 0f);
        pass(0f);
        Is(wesley.watchingPlayer, false, "not once the player leaves");
        wesley.Interact(0);
        Cutscene.Active = true;
        pass(20f);
        Is(wesley.watchingPlayer, true, "a scene is left alone");
        Cutscene.Active = false;
        plugin.Config.Bind("People", "Wait for me", true).Value = false;
        lynn.Interact(1);
        Is(lynn.watchingPlayer, false, "switched off");
        talk.shown = null;
        plugin.Config.Bind("People", "Wait for me", true).Value = true;
        lynn.talks = wesley.talks = false;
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
        Today();
        GoingRound();
        Read();
        Liked();
        TodaysRound();
        Birthday();
        Files();
        Handing();
        Waiting();
        Breaking();
        return Done();
    }
}
