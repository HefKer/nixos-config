using System;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    static ScarecrowRange.Plugin plugin;
    static Scarecrow placed;

    static void Farm(string settings = "")
    {
        plugin = Launch<ScarecrowRange.Plugin>(ScarecrowRange.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        UIHandler.Instance = new UIHandler();
        Cutscene.Active = false;
        Time.unscaledTime = 100f;
        UnityEngine.Object.scene.Clear();
        placed = new Scarecrow { range = 5, center = new Vector3(10.5f, 20.7f, 1f) };
        placed.transform.position = new Vector3(10f, 20f, 1f);
        UnityEngine.Object.scene.Add(placed);
    }

    static void Tick(float seconds = 1f)
    {
        Time.unscaledTime += seconds;
        Call(plugin, "Update");
    }

    static SpriteRenderer Area(Scarecrow of)
    {
        var area = of.transform.Find(ScarecrowRange.Plugin.AreaName);
        return area ? area.GetComponent<SpriteRenderer>() : null;
    }

    static string Look()
    {
        if (!Area(placed).gameObject.activeSelf) return "hidden";
        return Area(placed).sprite == ScarecrowRange.Square.Filled ? "filled" : "outline";
    }

    static string Holding(UseItem held)
    {
        Player.Instance.UseItem = held;
        Tick(0f);
        return Look();
    }

    static void Drawing()
    {
        Farm();
        Tick();
        var area = Area(placed);
        Near(area.size.x, 11f, "five tiles each way and its own");
        Near(area.size.y, 11f, "as deep as wide");
        Near(area.transform.localPosition.x, 0.5f, "around its middle");
        Is(area.transform.localPosition.z < -0.021f && area.transform.localPosition.z > -0.042f, true, "over every layer of soil, under the plants");
        Near(area.transform.localScale.y, 1.4142135f, "tilted like the ground");
        Is(area.sortingOrder, -1, "under the plants");
        Is(area.drawMode, SpriteDrawMode.Sliced, "its edge stays thin");
        Is(area.sprite.border.x, 2f, "both edge pixels");
        Tick();
        Is(ReferenceEquals(Area(placed), area), true, "drawn once");

        var second = new Scarecrow { range = 8 };
        UnityEngine.Object.scene.Add(second);
        Tick();
        Near(Area(second).size.x, 17f, "a new one with its own range");
        second.destroyed = Area(second).destroyed = true;
        Tick();
        Is(Look(), "outline", "one taken away leaves the rest");
    }

    static void Showing()
    {
        Farm();
        Tick();
        Is(Look(), "outline", "always there");
        Is(Holding(new Seeds()), "filled", "with seeds");
        Is(Holding(new Hoe()), "filled", "with a hoe");
        Is(Holding(new Placeable { _decoration = new Scarecrow() }), "filled", "with a scarecrow");
        Is(Holding(new Placeable { _decoration = new Decoration() }), "outline", "with another decoration");
        Is(Holding(new Placeable()), "outline", "with one that places nothing");
        Is(Holding(null), "outline", "empty hands");
        Cutscene.Active = true;
        Is(Holding(null), "hidden", "in a cutscene");
        Cutscene.Active = false;
        UIHandler.Instance.IsUIHidden = true;
        Is(Holding(null), "hidden", "with the screen cleared");

        Farm("[Scarecrows]\nShow = WhileFarming\n");
        Tick();
        Is(Look(), "hidden", "only while farming");
        Is(Holding(new Seeds()), "filled", "which this is");
        Farm("[Scarecrows]\nShow = Sometimes\n");
        Tick();
        Is(Look(), "outline", "a wrong setting is the default");
    }

    static void Breaking()
    {
        Farm();
        Player.Instance = null;
        Tick();
        Is(Area(placed), null, "nothing outside a world");
        Farm();
        Tick();
        var bad = new Bad();
        UnityEngine.Object.scene.Add(bad);
        bad.gameObject.components.Remove(typeof(Transform));
        Tick();
        Is(Look(), "hidden", "a failure clears the ground");
        Tick();
        Tick();
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Scarecrow Range: showing scarecrow ranges is off, the game changed", "told once");
    }

    class Bad : Scarecrow { }

    static int Main()
    {
        Drawing();
        Showing();
        Breaking();
        return Done();
    }
}
