using System;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    static CropMarks.Plugin plugin;
    static Crop crop;

    static void Field(string settings = "")
    {
        plugin = Launch<CropMarks.Plugin>(CropMarks.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        UIHandler.Instance = new UIHandler();
        TileManager.Instance = new TileManager();
        Cutscene.Active = false;
        Time.unscaledTime = 100f;
        UnityEngine.Object.scene.Clear();
        crop = Plant(10, 20);
        TileManager.Instance.dry.Add(new Vector2Int(10, 20));
    }

    static Crop Plant(int x, int y)
    {
        var plant = new Crop { Position = new Vector3Int(x * 6, y * 6, 0), center = new Vector3(x + 0.5f, y + 0.7f, 1f) };
        plant.transform.position = new Vector3(x, y, 1f);
        UnityEngine.Object.scene.Add(plant);
        return plant;
    }

    static string Look(Crop of = null)
    {
        var mark = (of ?? crop).transform.Find(CropMarks.Plugin.MarkName);
        if (!mark || !mark.gameObject.activeSelf) return "plain";
        return mark.GetComponent<SpriteRenderer>().sprite == CropMarks.Ground.Blue ? "blue" : "gold";
    }

    static string With(UseItem held, float seconds = 0f)
    {
        Player.Instance.UseItem = held;
        Time.unscaledTime += seconds;
        Call(plugin, "Update");
        return Look();
    }

    static Sword Blade(HitType hit)
    {
        var blade = new Sword();
        blade.Hits(hit);
        return blade;
    }

    static readonly WateringCan can = new WateringCan();
    static readonly Sword scythe = Blade(HitType.Scythe);

    static void Watering()
    {
        Field();
        Is(With(null), "plain", "empty hands");
        Is(With(can), "blue", "dry, at once");
        var mark = crop.transform.Find(CropMarks.Plugin.MarkName);
        Near(mark.localPosition.x, 0.5f, "in the middle of its tile");
        // The game's highest soil layer, water, lies 0.02 up; a plant's first pixel is 0.042.
        Is(mark.localPosition.z < -0.021f && mark.localPosition.z > -0.042f, true, "over every layer of soil, under the plant");
        Near(mark.localPosition.y, 0.7f + mark.localPosition.z, "where the camera sees it in place");
        Is(mark.GetComponent<SpriteRenderer>().sortingOrder, -1, "under the plant");
        TileManager.Instance.dry.Clear();
        Is(With(can), "plain", "gone as soon as it is watered");
        var second = Plant(11, 20);
        TileManager.Instance.dry.Add(new Vector2Int(11, 20));
        With(can, 1f);
        Is(Look(second), "blue", "one planted since");
        second.data.dead = true;
        With(can);
        Is(Look(second), "plain", "a dead one needs none");
        second.data.dead = false;
        second.grown = true;
        With(can);
        Is(Look(second), "plain", "nor a ripe one");
        second.destroyed = true;
        Is(With(can, 1f), "plain", "one taken away");
        Is(With(new Hoe()), "plain", "another tool");
    }

    static void Harvesting()
    {
        Field();
        Is(With(scythe), "plain", "still growing");
        crop.grown = true;
        Is(With(scythe), "gold", "ripe");
        Is(With(can), "plain", "the can shows only dry ones");
        Is(With(Blade(HitType.Normal)), "plain", "a sword is no scythe");
        crop.data.frozen = true;
        Is(With(scythe), "plain", "frozen");
        crop.data.frozen = false;
        crop.data.entangled = true;
        Is(With(scythe), "plain", "in vines");
        crop.data.entangled = false;
        Cutscene.Active = true;
        Is(With(scythe), "plain", "in a cutscene");
        Cutscene.Active = false;
        UIHandler.Instance.IsUIHidden = true;
        Is(With(scythe), "plain", "with the screen cleared");
        Field("[Crops]\nMark dry ones = false\nMark ripe ones = false\n");
        Is(With(can), "plain", "dry ones turned off");
        crop.grown = true;
        Is(With(scythe), "plain", "ripe ones turned off");
    }

    static void Breaking()
    {
        Field();
        Player.Instance = null;
        Call(plugin, "Update");
        Field();
        var loading = Plant(12, 20);
        loading._seedItem = null;
        var bare = Plant(13, 20);
        bare.data = null;
        Is(With(can), "blue", "crops still loading are passed over");
        TileManager.Instance = null;
        Is(With(can), "plain", "a failure clears the ground");
        Call(plugin, "Update");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Crop Marks: marking dry crops is off, the game changed", "told once");
        crop.grown = true;
        Is(With(scythe), "gold", "ripe ones go on");
    }

    static int Main()
    {
        Watering();
        Harvesting();
        Breaking();
        return Done();
    }
}
