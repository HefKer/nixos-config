using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    static WarpHome.Plugin plugin;

    static void World(string scene, string settings = "")
    {
        plugin = Launch<WarpHome.Plugin>(WarpHome.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        ScenePortalManager.Instance = new ScenePortalManager();
        SceneSettingsManager.Instance = new SceneSettingsManager();
        SceneSettingsManager.Instance.sceneNameDictionary["Tier1House1"] = new SceneSettings { playerMap = true, mapType = MapType.House };
        SceneSettingsManager.Instance.sceneNameDictionary["NelvariFarm"] = new SceneSettings { playerMap = true, mapType = MapType.Farm };
        SceneSettingsManager.Instance.sceneNameDictionary["Town10"] = new SceneSettings();
        DayCycle.Instance = new DayCycle();
        DayCycle.Day = 3;
        Player.Instance = new Player();
        ScenePortalManager.ActiveSceneName = scene;
        PlayerInput.AllowInput = true;
        GameManager.SceneTransitioning = Cutscene.Active = UIHandler.InventoryOpen = false;
        Stand(10f, 20f);
    }

    static void Stand(float x, float y) { Player.Instance.transform.position = new Vector3(x, y, 0f); }

    static string Press(KeyCode key = KeyCode.H)
    {
        var before = ScenePortalManager.Instance.went.Count;
        Input.down = key;
        Call(plugin, "Update");
        Input.down = KeyCode.None;
        return string.Join(",", ScenePortalManager.Instance.went.Skip(before).ToArray());
    }

    static string Told { get { return NotificationStack.Instance.shown.LastOrDefault(); } }

    static int Main()
    {
        World("Mines12");
        Player.Instance.mounted = true;
        Is(Press(KeyCode.LeftShift), "", "not at another key");
        Is(Press(), "2playerfarm 366 124", "home");
        Is(Player.Instance.mounted, false, "on foot");
        ScenePortalManager.ActiveSceneName = "Tier1House1";
        Is(Press(), "Mines12 10 20", "and back from a house at home");
        Is(Press(), "2playerfarm 366 124", "home again");
        Is(Press(), "Mines12 10 20", "and back from the farm");

        World("2playerfarm");
        Is(Press(), "", "home already");
        Is(Told, "You are home already", "says so");
        ScenePortalManager.ActiveSceneName = "Tier1House1";
        Is(Press(), "2playerfarm 366 124", "out of a building of one's own");

        World("Town10");
        Press();
        ScenePortalManager.ActiveSceneName = "NelvariFarm";
        Stand(5f, 6f);
        Is(Press(), "2playerfarm 366 124", "another town's farm isn't home");
        Is(Press(), "NelvariFarm 5 6", "the last place counts");
        Press();
        DayCycle.Day++;
        Is(Press(), "", "forgotten the next day");

        foreach (var place in new[] { "CombatDungeon7", "Arena", "MineBoss", "UnderwaterBossArena", "FlowerMinesLarge" })
        {
            World(place);
            Is(Press(), "2playerfarm 366 124", "out of " + place);
            Is(Press(), "", "but not back into it");
        }

        World("Town10");
        Cutscene.Active = true;
        Is(Press() + Told, "You can't warp from here", "not in a cutscene");
        Cutscene.Active = false;
        DayCycle.Instance.IncrementTime = false;
        Is(Press(), "", "nor at a festival");
        DayCycle.Instance.IncrementTime = true;
        Player.Instance.InCombat = true;
        Is(Press() + Told, "Not in the middle of a fight", "nor in a fight");
        Player.Instance.InCombat = false;
        PlayerInput.AllowInput = false;
        Is(Press(), "", "nor while something is typed");
        PlayerInput.AllowInput = true;
        UIHandler.InventoryOpen = true;
        Is(Press(), "", "nor with the bag open");
        UIHandler.InventoryOpen = false;
        Player.Instance.Grounded = false;
        Is(Press(), "", "nor in the air");
        Player.Instance = null;
        Is(Press(), "", "nor in the main menu");

        World("Town10", "[Warp]\nKey = None\n");
        Is(Press() + Press(KeyCode.None), "", "off");

        World("Town10");
        DayCycle.Instance = null;
        Press();
        DayCycle.Instance = new DayCycle();
        Call(plugin, "Update");
        Is(Told, "Warp Home: warping home and back is off, the game changed", "a failure is told");
        Is(Press(), "", "and turns it off");
        return Done();
    }
}
