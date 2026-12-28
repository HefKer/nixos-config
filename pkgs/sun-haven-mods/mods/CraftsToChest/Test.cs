using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Bar = 1, Plank = 2, Sword = 3;
    static CraftsToChest.Plugin plugin;
    static CraftingTable table;

    static void Start(string settings = "")
    {
        plugin = Launch<CraftsToChest.Plugin>(CraftsToChest.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        Prefabs.Instance = new Prefabs();
        GameManager.Multiplayer = GameManager.SceneTransitioning = false;
        GameManager.Host = true;
        ChestManager.associatedChests.Clear();
        Pickup.ground.Clear();
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        var infos = ItemInfoDatabase.Instance.allItemSellInfos;
        infos[Bar] = new ItemSellInfo { name = "Copper Bar", stackSize = 100 };
        infos[Plank] = new ItemSellInfo { name = "Plank", stackSize = 100 };
        infos[Sword] = new ItemSellInfo { name = "Sword" };
        table = new CraftingTable();
        table.transform.position = new Vector3(10f, 20f, 3f);
    }

    static void Tick(float seconds = 1f)
    {
        Time.unscaledTime += seconds;
        Call(plugin, "Update");
    }

    // Slots as item, amount pairs; 0, 0 is an empty one.
    static Chest Holding<T>(params int[] slots) where T : Chest, new()
    {
        var chest = new T { sellingInventory = new Inventory() };
        var all = new List<SlotItemData>();
        for (var i = 0; i < slots.Length; i += 2)
        {
            var slot = new SlotItemData { item = new NormalItem(slots[i]), id = slots[i], amount = slots[i + 1], slot = new Slot() };
            if (slots[i] != 0) Object.Instantiate(new ItemIcon(), slot.slot.transform).Initialize(slot);
            all.Add(slot);
        }
        chest.sellingInventory.SetSlots(all.ToArray());
        ChestManager.associatedChests[chest.sellingInventory] = chest;
        return chest;
    }

    // Items as the slots hold them, with what their icons show.
    static string In(Chest chest)
    {
        return string.Join(" ", chest.sellingInventory.Items.Select(s =>
        {
            var icons = s.slot.GetComponentsInChildren<ItemIcon>(true);
            return s.id + "x" + s.amount + (icons.Length == 1 && icons[0].amount == s.amount && icons[0].item.ID() == s.item.ID() || icons.Length == 0 && s.amount == 0 ? "" : "!");
        }).ToArray());
    }

    static string Ground() { return string.Join(" ", Pickup.ground.ToArray()); }
    static string Waiting() { return string.Join(" ", table.Data.completeItems.Select(i => i.item.ID() + "x" + i.amount).ToArray()); }
    static string Told() { return string.Join("|", NotificationStack.Instance.shown.ToArray()); }

    static void Storing()
    {
        Start();
        var other = Holding<Chest>(Plank, 5, 0, 0);
        var chest = Holding<Chest>(0, 0, Bar, 7);
        chest.label = "Bars";
        table.Finish(Bar, 1);
        table.Finish(Bar, 2);
        Tick();
        Is(In(chest), "0x0 1x10", "onto the stack");
        Is(In(other), "2x5 0x0", "not in other chests");
        Is(Waiting() + Ground(), "", "nothing left at the table");
        Is(table.gold, 10, "gold per craft is paid");
        Is(chest.saves > 0, true, "the chest is saved");
        Is(table.Opening, false, "the table is ready again");
        Tick();
        Is(Told(), "Copper Bar in Bars", "told where");
        Is(table.collects, 1, "once");
    }

    static void Bonuses()
    {
        Start();
        var chest = Holding<Chest>(Bar, 95, 0, 0);
        table.bonus = 4;
        table.Finish(Bar, 4);
        Tick();
        Is(In(chest), "1x100 1x3", "the bonus copy too, over into a new slot");
        table.Later(Bar);
        Is(In(chest), "1x100 1x4", "even one the game hands out later");
        Is(Ground(), "", "nothing on the ground");
        Tick(20f);
        table.Later(Bar);
        Is(Ground(), "1x1", "other drops are left alone");
        Pickup.Spawn(50f, 20f, 3f, new NormalItem(Bar), 2);
        Is(Ground(), "1x1 1x2", "wherever they are");
    }

    static void Staying()
    {
        Start();
        table.Finish(Bar, 1);
        table.Finish(Plank, 2);
        Tick();
        Is(table.collects, 0, "no chest has any");
        Holding<Hopper>(Bar, 1, 0, 0);
        Tick();
        Is(table.collects, 0, "a hopper is no chest");
        var chest = Holding<Chest>(Bar, 1, 0, 0);
        Tick();
        Is(In(chest), "1x2 0x0", "a chest that comes later");
        Is(Waiting(), "2x2", "the other keeps waiting");
        Is(string.Join(" ", table.bubbles.ToArray()), "2x2", "with its bubble");
        Is(table.savedItems, 1, "and is saved");

        Start();
        chest = Holding<Chest>(Bar, 99, Plank, 1);
        table.Finish(Bar, 1);
        Tick();
        Is(In(chest) + Waiting(), "1x99 2x11x1", "no room for a bonus: it waits");
        chest = Holding<Chest>(Sword, 1, 0, 0, 0, 0, 0, 0, 0, 0);
        table.Finish(Sword, 1);
        Tick();
        Is(In(chest), "3x1 3x1 0x0 0x0 0x0", "things that don't stack");

        Start("[Crafts]\nPut finished crafts away = false\n");
        Holding<Chest>(Bar, 1);
        table.Finish(Bar, 1);
        Tick();
        Is(table.collects, 0, "switched off");
        Start();
        Holding<Chest>(Bar, 1);
        table.Finish(Bar, 1);
        GameManager.Multiplayer = true;
        GameManager.Host = false;
        Tick();
        Is(table.collects, 0, "only in the host's game");
        GameManager.Multiplayer = false;
        Player.Instance = null;
        Tick();
        Is(table.collects, 0, "no player");
        table.destroyed = true;
        Player.Instance = new Player();
        Tick();
        Is(table.collects, 0, "a table that is gone");
    }

    static void Breaking()
    {
        foreach (var after in new[] { false, true })
        {
            Start();
            var bars = Holding<Chest>(Bar, 1, 0, 0);
            var planks = Holding<Chest>(Plank, 1, 0, 0);
            if (after) table.breaksAfter = Plank;
            else table.breaksBefore = Plank;
            table.Finish(Bar, 1);
            table.Finish(Plank, 3);
            table.Finish(Bar, 5);
            table.Finish(Sword, 1);
            Tick();
            Is(In(bars), "1x2 0x0", "stored before it broke");
            Is(In(planks), after ? "2x4 0x0" : "2x1 0x0", "the one it broke on");
            var left = Waiting().Split(' ').OrderBy(s => s).ToArray();
            Is(string.Join(" ", left), after ? "1x5 3x1" : "1x5 2x3 3x1", "nothing lost or doubled");
            Is(table.Opening, false, "the player can still collect");
            table.Later(Bar);
            Is(Ground(), "1x1", "drops are the game's again");
            Tick();
            Tick();
            Is(Told(), "Crafts To Chest: putting finished crafts away is off, the game changed", "told once");
        }
    }

    static int Main()
    {
        Storing();
        Bonuses();
        Staying();
        Breaking();
        return Done();
    }
}
