using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    static WalkByWatering.Plugin plugin;
    static WateringCanItem can;
    static int heard;

    static void Field(int water = 10, string settings = "")
    {
        plugin = Launch<WalkByWatering.Plugin>(WalkByWatering.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        GameManager.Instance = new GameManager();
        TileManager.Instance = new TileManager();
        Player.Instance = new Player();
        ItemIcon.PrimaryInventory = null;
        GameManager.SceneTransitioning = Cutscene.Active = false;
        can = new WateringCanItem(3500, water);
        Player.Instance.Inventory.SetSlots(new SlotItemData(new NormalItem(5), 1, 0, new Slot()), new SlotItemData(can, 1, 1, new Slot()));
        heard = 0;
        WateringCan.onWater = crop => heard += crop;
    }

    static Crop Plant(int x, int y, bool dry = true)
    {
        var crop = new Crop { id = 1, Position = new Vector3Int(x * 6, y * 6, 0) };
        GameManager.Instance.objects[crop.Position] = crop;
        if (dry) TileManager.Instance.dry.Add(new Vector2Int(x, y));
        return crop;
    }

    static int Walk(float x, float y)
    {
        Player.Instance.transform.position = new Vector3(x, (y - 0.375f) * 1.4142135f, 0f);
        Call(plugin, "Update");
        return can.WaterAmount;
    }

    static int Main()
    {
        Field();
        for (var x = 10; x < 14; x++) Plant(x, 5);
        Plant(11, 6, false);
        Plant(11, 4).grown = true;
        TileManager.Instance.dry.Add(new Vector2Int(10, 4));
        Is(Walk(5f, 5f), 10, "nothing near");
        Is(Walk(10.5f, 5.5f), 8, "the dry ones beside the player, not wet, grown or bare soil");
        Is(TileManager.Instance.IsWatered(new Vector2Int(11, 5)), true, "watered");
        Is(can.drawn, 8, "and its picture with it");
        Is(Walk(10.5f, 5.5f), 8, "once");
        Is(Walk(12.5f, 5.5f), 6, "the next ones");
        Is(heard + " " + Player.Instance.learned[ProfessionType.Farming], "4 4", "counts as the game's own watering");

        Field();
        var fire = Plant(10, 5, false);
        fire.grown = true;
        fire.data.onFire = true;
        Walk(10.5f, 5.5f);
        Is(fire.data.onFire, false, "a fire goes out");
        Plant(11, 5).data.dead = true;
        Is(Walk(10.5f, 5.5f), 9, "nothing for a dead one");

        Field(1);
        Plant(10, 5);
        Plant(11, 5);
        Is(Walk(10.5f, 5.5f), 0, "as far as the water goes");
        Walk(10.5f, 5.5f);
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Your watering can is empty", "told once");
        can.WaterAmount = 5;
        Is(Walk(10.5f, 5.5f), 4, "goes on when filled");

        Field();
        Player.Instance.Inventory.SetSlots(new SlotItemData(new NormalItem(5), 1, 0, new Slot()));
        Plant(10, 5);
        Walk(10.5f, 5.5f);
        Is(NotificationStack.Instance.shown.Count, 0, "quiet without a can");

        Field();
        Plant(10, 5);
        Player.Instance.pause = true;
        Is(Walk(10.5f, 5.5f), 10, "not in a menu");
        Player.Instance.pause = false;
        Cutscene.Active = true;
        Is(Walk(10.5f, 5.5f), 10, "nor in a cutscene");

        Field(10, "[Water]\nWater as you pass = false\n");
        Plant(10, 5);
        Is(Walk(10.5f, 5.5f), 10, "off");

        Field();
        Plant(10, 5);
        GameManager.Instance = null;
        Walk(10.5f, 5.5f);
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown.Single(), "Walk-By Watering: watering as you pass is off, the game changed", "a failure is told once");
        return Done();
    }
}
