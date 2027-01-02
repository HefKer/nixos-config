using System;
using System.Linq;
using TMPro;
using UnityEngine;
using Wish;
using static Testing;

namespace FarmRounds { static class Plugin { internal static int needed; public static string FishNeed(int fish) { return fish == needed ? "museum" : null; } } }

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
        Camera.main = new Camera();
        Camera.main.transform.position = new Vector3(0f, 0f, -29f);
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

    static float Edge(Crop of)
    {
        TileManager.Instance.dry.Add(new Vector2Int(12, 20));
        With(can, 1f);
        return of.transform.Find(CropMarks.Plugin.MarkName).Find(CropMarks.Plugin.EdgeName).localPosition.z;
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
        var edge = mark.Find(CropMarks.Plugin.EdgeName);
        Is(edge.GetComponent<SpriteRenderer>().sortingOrder, 100, "its outline shows through what stands in front");
        Is(edge.GetComponent<SpriteRenderer>().sprite == CropMarks.Ground.Edge(CropMarks.Ground.Blue), true, "in the same colour");
        Near(edge.localPosition.y * mark.localScale.y, edge.localPosition.z, "at the same place on screen");
        Near(edge.localPosition.z, -10f, "in front of trees");
        Camera.main.transform.position = new Vector3(0f, 0f, -9f);
        With(can, 1f);
        Near(Edge(Plant(12, 20)), -5f, "but never behind a near camera");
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
        second.data.onFire = true;
        With(can);
        Is(Look(second), "blue", "unless it burns");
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

    static void Fishing()
    {
        Field();
        var rod = new FishingRod();
        var fish = new Fish { fishData = new FishData { id = 15104 } };
        UnityEngine.Object.scene.Add(fish);
        Func<string> look = () =>
        {
            var mark = fish.transform.Find(CropMarks.Plugin.MarkName);
            return !mark || !mark.gameObject.activeSelf ? "plain" : mark.GetComponent<SpriteRenderer>().sprite == CropMarks.Ground.Blue ? "blue" : "gold";
        };
        Is(With(can) + look(), "blueplain", "not with a can");
        Is(With(rod) + look(), "plainblue", "a fish, and no crop");
        FarmRounds.Plugin.needed = 15104;
        With(rod, 4f);
        Is(look(), "gold", "one still needed");
        fish.Catch();
        With(rod);
        Is(look(), "plain", "on the hook");
        Field("[Water]\nMark fish = false\n");
        fish = new Fish { fishData = new FishData { id = 15104 } };
        UnityEngine.Object.scene.Add(fish);
        With(rod);
        Is(look(), "plain", "turned off");
    }

    static void Chopping()
    {
        Field();
        var axe = new Axe();
        var tree = Stand(new Wish.Tree(), 14);
        Is(With(axe) + Under(tree), "plainplain", "a young tree");
        tree.data.stage = 7;
        Is(With(axe) + Under(tree), "plainmarked", "grown, and no crop");
        Is(tree.transform.Find(CropMarks.Plugin.MarkName).GetComponent<SpriteRenderer>().sprite == CropMarks.Ground.Gold, false, "wider than the trunk");
        tree.data.fallen = true;
        With(axe);
        Is(Under(tree), "plain", "a stump");
        tree.data.fallen = false;
        tree.axeable = false;
        With(axe);
        Is(Under(tree), "plain", "one that can't be felled");
        tree.axeable = true;
        With(new Hoe());
        Is(Under(tree), "plain", "another tool");
        Field("[Trees]\nMark grown ones = false\n");
        tree = Stand(new Wish.Tree(), 14);
        tree.data.stage = 7;
        With(axe);
        Is(Under(tree), "plain", "turned off");
    }

    static void Mining()
    {
        Field();
        var pick = new Pickaxe();
        var ore = Stand(new Rock(), 14);
        var stone = Stand(new Rock(), 15);
        var gem = Stand(new Rock(), 16);
        var coal = Stand(new Rock(), 17);
        var bare = Stand(new Rock(), 18);
        var shard = Stand(new Rock(), 19);
        ore.Holds(new ItemData { id = 1100, name = "Copper Ore" });
        stone.Holds(new ItemData { id = 2001, name = "Stone" });
        gem.Holds(new ItemData { id = 1001, name = "Ruby", isGem = true });
        coal.Holds(new ItemData { id = 1106, name = "Coal" });
        shard.Holds(new ItemData { id = 18015, name = "Mana Shard" });
        var candy = Stand(new Rock(), 20);
        var elven = Stand(new Rock(), 21);
        candy.Holds(new ItemData { id = 18016, name = "Candy Corn Pieces" });
        elven.Holds(new ItemData { id = 2021, name = "Elven Stone" });
        With(pick);
        Is(Under(candy) + Under(elven), "markedplain", "whatever else a mine is there for, not its stone");
        Is(Under(ore) + Under(stone) + Under(gem) + Under(coal) + Under(bare) + Under(shard), "markedplainmarkedmarkedplainmarked", "ore, gems, coal and mana shards, not stone");
        ore.Dying = true;
        With(pick);
        Is(Under(ore), "plain", "broken");
    }

    static string Counted
    {
        get
        {
            var row = UIHandler.Instance.Bar.Find("OreCount");
            if (!row || !row.gameObject.activeSelf) return "nothing";
            return string.Join(" ", row.GetComponentsInChildren<TextMeshProUGUI>(true).Where(t => t.gameObject).Select(t => t.text + (t.color.a < 1f ? " faint" : "")).ToArray());
        }
    }

    static void Counting()
    {
        Field();
        new GameObject("Amount", typeof(RectTransform), typeof(TextMeshProUGUI)).transform.SetParent(UIHandler.Instance.Bar, false);
        var pick = new Pickaxe();
        ItemData copper = new ItemData { id = 1100, name = "Copper Ore" }, iron = new ItemData { id = 1101, name = "Iron Ore" };
        var rocks = new[] { iron, copper, copper, new ItemData { id = 2001, name = "Stone" } }.Select((drop, i) =>
        {
            var rock = Stand(new Rock(), 14 + i);
            rock.Holds(drop);
            return rock;
        }).ToList();
        rocks[0].Needs(3f);
        With(pick);
        Is(Counted, "2 1 faint", "each kind, faint when the pickaxe is too weak; no stone");
        rocks[1].Dying = true;
        With(pick, 1f);
        Is(Counted, "1 1 faint", "one less");
        var searches = UnityEngine.Object.searches;
        for (var i = 0; i < 10; i++) With(pick, 1f);
        Is(UnityEngine.Object.searches - searches, 0, "without searching everything loaded, which stops the game each time");
        With(can);
        Is(Counted, "nothing", "another tool");
        rocks[0].Dying = rocks[2].Dying = true;
        With(pick, 1f);
        Is(Counted, "nothing", "no ores out in the open");
        MineGenerator2.Instance = new MineGenerator2();
        With(pick, 1f);
        Is(Counted, "No ore left", "a cleared floor");
        MineGenerator2.Instance = null;
        Field("[Rocks]\nCount ores = false\n");
        Stand(new Rock(), 14).Holds(copper);
        With(pick);
        Is(Counted, "nothing", "turned off");
        Field();
        Stand(new Rock(), 14).Holds(copper);
        With(pick);
        Call(plugin, "Update");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Crop Marks: counting ores is off, the game changed", "no toolbar text to copy");
    }

    static T Stand<T>(T thing, int x) where T : Decoration
    {
        thing.center = new Vector3(x + 0.5f, 20.7f, 1f);
        thing.transform.position = new Vector3(x, 20, 1f);
        UnityEngine.Object.scene.Add(thing);
        return thing;
    }

    static string Under(Decoration thing)
    {
        var mark = thing.transform.Find(CropMarks.Plugin.MarkName);
        return mark && mark.gameObject.activeSelf ? "marked" : "plain";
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
        Counting();
        Watering();
        Harvesting();
        Chopping();
        Fishing();
        Mining();
        Breaking();
        return Done();
    }
}
