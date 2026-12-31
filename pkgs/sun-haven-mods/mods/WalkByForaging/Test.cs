using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Berry = 600, Log = 601;
    static WalkByForaging.Plugin plugin;

    static void Wood(string settings = "")
    {
        plugin = Launch<WalkByForaging.Plugin>(WalkByForaging.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        GameManager.SceneTransitioning = false;
        Cutscene.Active = false;
        GameSave.Exploration = new Profession();
        PSS.Database.items[Berry] = new ItemData { id = Berry };
        PSS.Database.items[Log] = new ItemData { id = Log };
        UnityEngine.Object.scene.Clear();
        Time.unscaledTime += 100f;
    }

    static Forageable Lies(int id, float x, float y, bool there = true)
    {
        var plant = new Forageable { center = new Vector3(x, y, 0f) }.Of(id, there);
        UnityEngine.Object.scene.Add(plant);
        return plant;
    }

    static int Walk(float x, float y = 0f)
    {
        Player.Instance.transform.position = new Vector3(x, y, 0f);
        Call(plugin, "Update");
        return Player.Instance.Inventory.GetAmount(Berry);
    }

    static int Main()
    {
        Wood();
        Lies(Berry, 10f, 0f);
        Lies(Berry, 10.5f, 0f);
        Lies(Berry, 10f, 0.5f, false);
        Is(Walk(5f), 0, "too far");
        Is(Walk(9f), 2, "both as one passes, not what is gone already");
        Is(Player.Instance.waits.Count, 0, "without the game's stop");
        Is(Walk(10f), 2, "once");
        Lies(Berry, 20f, 2f);
        Time.unscaledTime += 2f;
        Is(Walk(20f), 3, "north is nearer than it looks");
        Lies(Log, 30f, 0f).collectionType = ForageCollectType.Breakable;
        Time.unscaledTime += 2f;
        Walk(30f);
        Is(Player.Instance.Inventory.GetAmount(Log), 0, "not what has to be broken");
        Lies(Berry, 40f, 0f);
        Time.unscaledTime += 2f;
        Cutscene.Active = true;
        Is(Walk(40f), 3, "not in a cutscene");
        Cutscene.Active = false;
        Player.Instance.pause = true;
        Is(Walk(40f), 3, "nor while talking");
        Player.Instance.pause = false;
        GameSave.Exploration.nodes["Exploration1c"] = 9;
        Player.Instance.extra = 1f;
        Is(Walk(40f), 6, "with the player's bonuses");
        Player.Instance.Pickup(Log);
        Is(Player.Instance.waits.Count > 0, true, "by hand as before");
        Wood("[Forage]\nPick up as you pass = false\n");
        Lies(Berry, 10f, 0f);
        Is(Walk(10f), 0, "turned off");
        Wood();
        Lies(Berry, 10f, 0f);
        PSS.Database.items.Remove(Berry);
        Walk(10f);
        Call(plugin, "Update");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Walk-By Foraging: picking up as you pass is off, the game changed", "a failure is told");
        return Done();
    }
}
