using System.Collections.Generic;
using PSS;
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

static class Test
{
    const int Wheat = 11, Corn = 12, Fish = 13, Rock = 14;
    const int Crops = 901, Tank = 902, Bench = 903;
    const short Museum = 5, Aquarium = 6, Farm = 7;
    static MuseumMarks.Plugin plugin;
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
        plugin = Launch<MuseumMarks.Plugin>(MuseumMarks.Plugin.Id);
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
        var mark = icon.transform.Find(MuseumMarks.Plugin.MarkName);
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
        var picture = early.transform.Find(MuseumMarks.Plugin.MarkName).GetComponent<Image>();
        Is(picture.raycastTarget, false, "clicks go through");
        Is(picture.sprite == MuseumMarks.Badge.Sprite, true, "the temple");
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
        Is(Told(), "Museum Marks: marking what the museum needs is off, the game changed", "told once");

        Start();
        Database.items.Clear();
        Tick();
        Is(Told(), "Museum Marks: marking what the museum needs is off, the game changed", "no displays at all is a change");
    }

    static string Told() { return string.Join("|", NotificationStack.Instance.shown.ToArray()); }

    static int Main()
    {
        Marking();
        Donating();
        Tooltip();
        Breaking();
        return Done();
    }
}
