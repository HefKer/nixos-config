using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    static DashFlight.Plugin plugin;
    static Player player;

    static void World(string settings = "")
    {
        plugin = Launch<DashFlight.Plugin>(DashFlight.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        GameManager.Instance = new GameManager();
        GameManager.SceneTransitioning = false;
        Cutscene.Active = false;
        UIHandler.InventoryOpen = false;
        GameSave.Exploration = new Profession();
        Player.Instance = player = new Player { Mana = 100f };
        Time.deltaTime = 0.05f;
    }

    static void Frames(float seconds) { for (var i = 0; i < Mathf.RoundToInt(seconds / Time.deltaTime); i++) Call(player, "LateUpdate"); }

    static void Press()
    {
        PlayerInput.down = Wish.Button.Jump;
        Call(player, "LateUpdate");
        PlayerInput.down = null;
        Frames(0.1f);
    }

    static float Height { get { return -player.transform.position.z; } }
    static float Walk { get { return player.moveSpeedMultipliers.Aggregate(1f, (all, m) => all * m.value); } }

    static void Fly()
    {
        Press();
        Press();
        Press();
    }

    static int Main()
    {
        World();
        Press();
        Press();
        Is(player.AirSkipsUsed + " " + Walk, "1 1", "a jump and a dash, as before");
        Frames(2f);
        Is(player.Grounded, true, "and down again");
        Is(player.Mana, 95f, "for a dash's mana");
        Fly();
        Is(player.AirSkipsUsed, 1, "no second dash");
        Near(Walk, 1.5f, "faster");
        Frames(4f);
        Is(player.Grounded, false, "stays up");
        Near(Height, 0.8f, "at its height");
        Is(player.Mana, 65f, "a dash, and mana for each second begun");
        GameManager.Instance.ground = -2f;
        Frames(1f);
        Is(player.Grounded, false, "up the stairs");
        Near(Height, 2.8f, "over what is higher");
        GameManager.Instance.ground = 0f;
        Frames(2f);
        Near(Height, 0.8f, "and down with the ground");
        player.InJumpZone = true;
        GameManager.Instance.ground = 5f;
        Frames(2f);
        Near(Height, 0.8f, "level over a pit");
        GameManager.Instance.ground = 0f;
        player.InJumpZone = false;
        Press();
        Is(Walk, 1f, "again to stop");
        Frames(1f);
        Is(player.Grounded, true, "lands");

        World();
        player.Mana = 16f;
        Fly();
        Frames(3f);
        Is(player.Grounded + " " + player.Mana + " " + Walk, "True 1 1", "until the mana is gone");
        Fly();
        Is(player.Mana, 1f, "none to start with");

        World();
        GameSave.Exploration.nodes["Exploration10a"] = 1;
        Fly();
        Is(player.AirSkipsUsed + " " + Walk, "2 1", "the second dash first, for who learned it");
        Press();
        Near(Walk, 1.5f, "then flying");
        Cutscene.Active = true;
        Frames(0.1f);
        Is(Walk, 1f, "not in a cutscene");

        World();
        Press();
        Press();
        UIHandler.InventoryOpen = true;
        Press();
        Is(Walk, 1f, "not from a menu");

        World("[Flight]\nFly after a dash = false\n");
        Fly();
        Is(Walk, 1f, "turned off");

        World();
        Fly();
        GameManager.Instance = null;
        Call(player, "LateUpdate");
        Is(Walk, 1f, "a failure drops the player");
        Call(plugin, "Update");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Dash Flight: flying after a dash is off, the game changed", "and is told");
        return Done();
    }
}
