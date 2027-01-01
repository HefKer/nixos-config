using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Rusty = 1250, Copper = 1251, Iron = 1252, Glorite = 1256, Kings = 1257;
    static MineKeysAnywhere.Plugin plugin;
    static NotificationStack stack;
    static Inventory bag;
    static MineGate gate;
    static MineLock mineLock;
    static Cart cart;

    static void Floor(int tier, string room, int key, params string[] unlocked)
    {
        plugin = Launch<MineKeysAnywhere.Plugin>(MineKeysAnywhere.Plugin.Id);
        stack = NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player { mounted = true };
        bag = Player.Instance.Inventory;
        foreach (var id in new[] { Rusty, Copper, Iron, Glorite, Kings }) bag.held[id] = 2;
        GameSave.Instance = new GameSave();
        foreach (var u in unlocked) GameSave.Instance.world.Add("minesUnlock" + u);
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        ItemInfoDatabase.Instance.allItemSellInfos[key] = new ItemSellInfo { name = "Right Key" };
        UIHandler.Instance = new UIHandler();
        UIHandler.InventoryOpen = true;
        GameManager.SceneTransitioning = false;
        MineGenerator2.Instance = new MineGenerator2 { tier = tier, room = room, canDropRustyKey = room == "" && tier <= 50 };
        Cart.currentRoom = tier;
        gate = new MineGate();
        mineLock = new MineLock();
        mineLock.Set(key, gate);
        cart = new Cart();
        cart.SetPortals(new ScenePortalSpot(), new ScenePortalSpot());
        Object.scene.Clear();
        // Most floors carry a leftover lock that belongs to no gate.
        Object.scene.Add(new MineLock());
        Object.scene.Add(mineLock);
        Object.scene.Add(cart);
    }

    // True when the game's own right click ran.
    static bool Click(int key, UIMoveType type = UIMoveType.Open, Inventory from = null)
    {
        var icon = new ItemIcon { itemData = new ItemData { id = key }, slot = new Slot { inventory = from ?? bag } };
        icon.Click(type);
        return icon.pickedUp > 0;
    }

    static string Told() { return string.Join("|", stack.shown.ToArray()); }

    static void Opening()
    {
        Floor(12, "", Iron, "11");
        Is(Click(Rusty), false, "a rusty key is used, not picked up");
        Is(bag.held[Rusty], 1, "one spent");
        Is(GameSave.Instance.world.Contains("minesUnlockTemp12"), true, "open for the day");
        Is(cart.rideTo, "Mines13", "off to the next floor");
        Is(Cart.currentRoom, 13, "which the cart menu knows");
        Is(UIHandler.InventoryOpen || Player.Instance.mounted, false, "bag closed, off the mount");
        Is(gate.opened, 0, "the gate left behind doesn't animate");

        Floor(12, "", Iron, "11");
        Click(Iron);
        Is(GameSave.Instance.world.Contains("minesUnlock12") && bag.held[Iron] == 1, true, "the real key opens it for good");

        Floor(12, "", Iron, "Temp12");
        Click(Iron);
        Is(bag.held[Iron], 2, "an open gate costs no key");
        Is(cart.rideTo, "Mines13", "and still takes you on");
    }

    static void Floors()
    {
        Floor(10, "", Copper, "9");
        Click(Copper);
        Is(cart.rideTo, "Mines10A", "the treasure room comes after floor 10");
        Floor(10, "A", Copper, "10");
        Click(Copper);
        Is(cart.rideTo, "Mines11", "then floor 11");
        Is(GameSave.Instance.world.Contains("minesUnlock10A"), true, "with the room's own gate open");
        Floor(50, "", 1255, "49");
        Click(Rusty);
        Is(cart.rideTo, "MineBoss", "the boss after floor 50");
        Floor(51, "", Glorite);
        Click(Glorite);
        Is(cart.rideTo + " " + Cart.currentRoom, "GloriteMines2 52", "the glorite mine counts from 51");
    }

    static void Refusing()
    {
        Floor(12, "", Iron, "11");
        Is(Click(Copper), false, "a key for other floors");
        Is(Told(), "This gate takes: Right Key", "says which it takes");
        Floor(12, "", Iron, "Temp11");
        Click(Iron);
        Is(Told(), "Open floor 11 with its own key first, rusty keys last a day", "the game's rule for lasting keys");
        Floor(10, "A", Copper, "10");
        Click(Rusty);
        Is(Told(), "Rusty keys don't open this gate. It takes: Right Key", "treasure rooms take no rusty key");
        Is(bag.held[Rusty] == 2 && cart.rideTo == null && UIHandler.InventoryOpen, true, "nothing spent, still here");
        Floor(12, "", Iron, "11");
        GameManager.SceneTransitioning = true;
        Is(Click(Rusty), false, "already leaving");
        Is(bag.held[Rusty], 2, "no second key spent");
    }

    static void LeftAlone()
    {
        Floor(12, "", Iron, "11");
        Is(Click(Rusty, UIMoveType.Submit), true, "a left click");
        Is(Click(Kings), true, "the king's key");
        Is(Click(16000), true, "any other item");
        Is(Click(Rusty, UIMoveType.Open, new Inventory()), true, "a key in a chest");
        ItemIcon.ExternalInventory = new Inventory();
        Is(Click(Rusty), true, "a chest open beside the bag");
        ItemIcon.ExternalInventory = null;
        Inventory.CurrentItemIcon = new ItemIcon();
        Is(Click(Rusty), true, "an item in hand");
        Inventory.CurrentItemIcon = null;
        Input.shift = true;
        Is(Click(Rusty), true, "with shift");
        Input.shift = false;
        Object.scene.Remove(mineLock);
        Is(Click(Rusty), true, "a floor without a gate");
        MineGenerator2.Instance = null;
        Is(Click(Rusty), true, "outside the mines");
        Is(bag.held[Rusty], 2, "none spent");
    }

    static void MoreKeys()
    {
        Floor(12, "", Iron);
        var floor = MineGenerator2.Instance;
        for (var i = 0; i < 33; i++) floor.Mine();
        Is(floor.keys, 3, "a key, then the same wait for the next");
        plugin = Launch<MineKeysAnywhere.Plugin>(MineKeysAnywhere.Plugin.Id, "[Rusty keys]\nMore than one per floor = false\n");
        for (var i = 0; i < 33; i++) floor.Mine();
        Is(floor.keys, 4, "one per floor when turned off");
        GameSave.Instance = new GameSave();
        plugin = Launch<MineKeysAnywhere.Plugin>(MineKeysAnywhere.Plugin.Id);
        GameSave.Instance.onCharacter = p => { if (!p.Value) throw new System.InvalidOperationException("save"); };
        for (var i = 0; i < 22; i++) floor.Mine();
        Is(floor.keys, 5, "a failure leaves the game's own rule");
        Call(plugin, "Update");
        Is(Told(), "Mine Keys Anywhere: more rusty keys is off, the game changed", "told");
        Is(Click(Rusty), false, "keys still open gates");
    }

    static void KeepingKeys()
    {
        const int Orb = 1259;
        Floor(12, "", Iron);
        bag.held[Orb] = 1;
        Player.Instance.Initialize();
        Is(bag.GetAmount(Rusty), 2, "rusty keys come along to the next floor");
        Is(bag.held.ContainsKey(Orb), false, "the game still takes its other passing item");
        bag.RemoveAll(Rusty);
        Is(bag.GetAmount(Rusty), 0, "only on arriving");
        bag.held[Rusty] = 2;
        Player.Instance.breaksArriving = true;
        try { Player.Instance.Initialize(); }
        catch (System.InvalidOperationException) { }
        bag.RemoveAll(Rusty);
        Is(bag.GetAmount(Rusty), 0, "even if arriving fails midway");
        Player.Instance.breaksArriving = false;
        bag.held[Rusty] = 2;
        plugin = Launch<MineKeysAnywhere.Plugin>(MineKeysAnywhere.Plugin.Id, "[Rusty keys]\nKeep them = false\n");
        Player.Instance.Initialize();
        Is(bag.GetAmount(Rusty), 0, "taken when turned off");
    }

    static Inventory Store(params int[] keys)
    {
        var slots = new Inventory();
        foreach (var id in keys) slots.Items.Add(new SlotItemData(new NormalItem(id), 1, slots.Items.Count, new Slot()));
        slots.maxSlots = slots.Items.Count;
        ChestManager.associatedChests[slots] = null;
        Object.scene.Add(new Chest { sellingInventory = slots });
        Time.unscaledTime += 10f;
        return slots;
    }

    static void StoredKeys()
    {
        Floor(12, "", Iron, "11");
        SceneSettingsManager.Instance = new SceneSettingsManager();
        GameSave.Instance.CurrentWorld = new WorldData();
        bag.held.Clear();
        ItemInfoDatabase.Instance.allItemSellInfos[Iron].stackSize = 99;
        var locked = new OneTimeChest().Takes(Iron);
        Is(locked.Sign, "Locked", "no key anywhere");
        locked.Interact(0);
        Is(locked.refused + " " + locked.opened, "1 0", "the game says so");
        var store = Store(Iron);
        Is(locked.Sign, "Open", "a key in a chest at home");
        locked.Interact(0);
        Is(locked.opened + " " + store.Items[0].amount, "1 0", "is used");
        Is(Told(), "Used the Right Key from your chests", "and told");
        locked.Interact(0);
        Is(locked.opened, 1, "once");
        Is(new OneTimeChest().Takes(0).Sign, "Open", "a chest without a lock");
        store = Store(Iron);
        bag.held[Iron] = 1;
        new OneTimeChest().Takes(Iron).Interact(0);
        Is(bag.GetAmount(Iron) + " " + store.Items[0].amount, "0 1", "the bag's key goes first");
        plugin = Launch<MineKeysAnywhere.Plugin>(MineKeysAnywhere.Plugin.Id, "[Keys]\nFrom your chests = false\n");
        Is(new OneTimeChest().Takes(Iron).Sign, "Locked", "turned off");
    }

    static void Trips()
    {
        const int Mithril = 1254;
        Floor(12, "", Mithril, "11");
        SceneSettingsManager.Instance = new SceneSettingsManager();
        GameSave.Instance.CurrentWorld = new WorldData();
        bag.held.Clear();
        ItemInfoDatabase.Instance.allItemSellInfos[Mithril].stackSize = 99;
        var wilt = new WiltMinesCutscene();
        Is(wilt.Ask(Mithril, 1) + " " + wilt.Give(1), "<color=\"red\">A key False", "no key anywhere");
        var store = Store(Mithril);
        Is(wilt.Ask(Mithril, 1), "A key", "one in a chest at home");
        Is(wilt.Give(1) + " " + store.Items[0].amount, "True 0", "pays for the trip");
        Is(Told(), "Used the Right Key from your chests", "and told");
        Is(wilt.Ask(Mithril, 1) + " " + wilt.Give(1), "<color=\"red\">A key False", "once");
        store = Store(Mithril);
        bag.held[Mithril] = 1;
        wilt.Ask(Mithril, 1);
        wilt.Give(1);
        Is(bag.GetAmount(Mithril) + " " + store.Items[0].amount, "0 1", "the bag's key goes first");
        plugin = Launch<MineKeysAnywhere.Plugin>(MineKeysAnywhere.Plugin.Id, "[Keys]\nFrom your chests = false\n");
        Is(wilt.Ask(Mithril, 1), "<color=\"red\">A key", "turned off");
    }

    static void Breaking()
    {
        Floor(12, "", Iron, "11");
        cart.stuck = true;
        Click(Rusty);
        Is(gate.opened, 1, "no ride: the gate opens here");
        Is(Cart.currentRoom, 12, "and the cart menu still knows the floor");
        Floor(12, "", Iron, "11");
        Object.scene.Remove(cart);
        Click(Rusty);
        Is(gate.opened, 1, "no cart: the same");

        Floor(12, "", Iron, "11");
        mineLock.throws = true;
        Is(Click(Rusty), true, "a failure leaves the click to the game");
        mineLock.throws = false;
        Is(Click(Rusty), true, "and every one after");
        gate.Open();
        Is(gate.opened, 1, "gates open as ever");
        Call(plugin, "Update");
        Call(plugin, "Update");
        Is(Told(), "Mine Keys Anywhere: using mine keys from the bag is off, the game changed", "told once");
    }

    static int Main()
    {
        Opening();
        Floors();
        Refusing();
        LeftAlone();
        MoreKeys();
        KeepingKeys();
        StoredKeys();
        Trips();
        Breaking();
        return Done();
    }
}
