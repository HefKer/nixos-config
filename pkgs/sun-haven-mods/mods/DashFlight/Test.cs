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
        PlayerInput.held = null;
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

    static int Main()
    {
        World();
        Press();
        Press();
        Is(player.dashes, 1, "a jump and a dash, as before");
        Frames(2f);
        Is(player.Grounded + " " + player.Mana, "True 95", "and down again");
        Press();
        Press();
        for (var i = 0; i < 6; i++)
        {
            Press();
            Frames(0.4f);
            Near(Height, 1f, "each at the same height");
        }
        Is(player.dashes + " " + player.Mana, "8 72", "a full dash each time, for its mana");
        Frames(0.1f);
        Is(player.Grounded, false, "carried a while");
        Frames(1.5f);
        Is(player.Grounded, true, "then down");

        Press();
        Press();
        PlayerInput.held = Wish.Button.Jump;
        var before = player.dashes;
        Press();
        Frames(3.4f);
        Is(player.dashes - before, 11, "held, it goes on by itself");
        GameManager.Instance.ground = -2f;
        Frames(1f);
        Is(player.Grounded, false, "up the stairs");
        Near(Height, 3f, "over what is higher");
        GameManager.Instance.ground = 0f;
        Frames(2f);
        Near(Height, 1f, "and down with the ground");
        PlayerInput.held = null;
        Frames(2f);
        Is(player.Grounded, true, "let go to land");

        World();
        player.InJumpZone = true;
        Press();
        Frames(0.2f);
        GameManager.Instance.ground = 5f;
        var high = Height;
        Press();
        Frames(0.5f);
        Is(Height < 0.8f, true, "fallen some after the game's dash");
        for (var i = 0; i < 8; i++)
        {
            Press();
            Frames(0.3f);
        }
        Is(Height >= high, true, "over a pit it gets back what it lost");

        World();
        player.Mana = 12f;
        PlayerInput.held = null;
        Press();
        Press();
        PlayerInput.held = Wish.Button.Jump;
        Press();
        Frames(1f);
        PlayerInput.held = null;
        Frames(2f);
        Is(player.Grounded + " " + player.Mana, "True 1", "until the mana is gone");

        World();
        GameSave.Exploration.nodes["Exploration10a"] = 1;
        Press();
        Press();
        Press();
        Is(player.Mana, 90f, "the game's second dash first, for who learned it");
        Press();
        Is(player.Mana, 87f, "then these");
        Cutscene.Active = true;
        Frames(2f);
        Is(player.Grounded, true, "not in a cutscene");

        World();
        Press();
        Press();
        UIHandler.InventoryOpen = true;
        Press();
        Is(player.dashes, 1, "not from a menu");

        World("[Flight]\nFly by dashing = false\n");
        Press();
        Press();
        Press();
        Is(player.dashes, 1, "turned off");

        World();
        Press();
        Press();
        Press();
        GameManager.Instance = null;
        Call(player, "LateUpdate");
        Call(plugin, "Update");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Dash Flight: flying after a dash is off, the game changed", "a failure is told");
        return Done();
    }
}
