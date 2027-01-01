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
        Physics2D.walls.Clear();
        Object.scene.Clear();
    }

    static UnityEngine.Tilemaps.Tilemap Map(float depth, int from, int to)
    {
        var map = new UnityEngine.Tilemaps.Tilemap();
        map.transform.position = new Vector3(0f, -depth, depth);
        for (var x = from; x < to; x++) for (var y = 0; y < 3; y++) map.tiles.Add(new Vector3Int(x, y, 0));
        GameManager.Instance.TileMaps.Add(map);
        return map;
    }

    // Ground to 10, a pit to 17, ground to 26 and nothing after. Cliffs along the pit, the far ones a step inland, a wall at the end.
    static void Pit(string settings = "", float zoneFrom = 8f, float zoneTo = 18f)
    {
        World(settings);
        ScenePortalManager.ActiveSceneIndex++;
        Map(0f, 0, 10);
        Map(2.12f, 10, 17);
        Map(0f, 17, 26);
        Map(-2.83f, 0, 40).gameObject.layer = 2;
        Physics2D.walls.Add(new Wall { from = 9.5f, to = 9.9f, layer = 17 });
        Physics2D.walls.Add(new Wall { from = 18f, to = 18.3f });
        Physics2D.walls.Add(new Wall { from = 25.5f, to = 25.8f });
        var zone = new GameObject("JumpZone", typeof(JumpZone), typeof(Collider2D));
        zone.transform.position = new Vector3((zoneFrom + zoneTo) / 2f, 0f, 0f);
        zone.GetComponent<Collider2D>().size = new Vector3(zoneTo - zoneFrom, 20f, 0f);
        Object.scene.Add(zone.GetComponent<JumpZone>());
        body = new Collider2D { of = player };
        player.gameObject.components[typeof(Collider2D)] = body;
        At(8f);
        Frames(0.1f);
        zoned = new Vector2(zoneFrom, zoneTo);
    }

    static Collider2D body;
    static Vector2 zoned;
    static void At(float x) { player.transform.position = new Vector3(x, 1f, player.transform.position.z); }
    static float X { get { return player.transform.position.x; } }

    // Moves like the game's physics: up to what is solid to the player.
    static void Go(float speed, float seconds)
    {
        player.rigidbody.velocity = new Vector2(speed, 0f);
        for (var t = 0f; t < seconds; t += Time.deltaTime)
        {
            player.InJumpZone = X > zoned.x && X < zoned.y;
            Call(player, "LateUpdate");
            var next = X + player.rigidbody.velocity.x * Time.deltaTime;
            var stop = Physics2D.walls.Exists(w => (body.excludeLayers & 1 << w.layer) == 0 && w.from < next + 0.3f && w.to > next - 0.3f);
            if (!stop) At(next);
        }
    }

    static void Crossing()
    {
        Pit();
        Go(10f, 1f);
        Is(X < 9.3f, true, "walking stops at the edge");
        At(8f);
        Press();
        Go(10f, 0.3f);
        Is(X < 9.3f, true, "and so does a jump");
        Press();
        Press();
        PlayerInput.held = Wish.Button.Jump;
        Go(10f, 1.2f);
        PlayerInput.held = null;
        Is(X > 19f, true, "a dash goes over, and out at the other side");
        Go(10f, 2f);
        Is(X > 24f && X < 25.3f, true, "a wall with nothing behind it holds");
        Is(player.Grounded + " " + player.falls + " " + (int)body.excludeLayers, "True 0 0", "landed, and everything solid again");

        Pit();
        Press();
        Press();
        Go(10f, 0.4f);
        Is(X > 10f && X < 17f, true, "over the pit");
        Go(0f, 3f);
        Is(player.falls, 1, "falling in is a fall");
        Is(X >= 7.9f && X < 9.3f, true, "back to where the player left the ground");
        Is((int)body.excludeLayers, 0, "solid after a fall");

        Pit("", 8f, 9f);
        Press();
        Press();
        Go(10f, 0.4f);
        Go(0f, 3f);
        Is(player.falls + " " + (X < 9.3f), "0 True", "a pit beyond its zone gives the player back too");

        Pit();
        Physics2D.walls.Add(new Wall { from = 17f, to = 24f });
        Press();
        Press();
        Press();
        PlayerInput.held = Wish.Button.Jump;
        Go(10f, 1f);
        PlayerInput.held = null;
        Go(0f, 3f);
        Is(X < 9.3f, true, "not left inside a rock");

        Pit("", 100f, 101f);
        Press();
        Press();
        Go(10f, 0.5f);
        Is(X < 9.3f, true, "cliffs elsewhere stay cliffs");

        Pit("[Flight]\nPass pit borders = false\n");
        Press();
        Press();
        Go(10f, 0.5f);
        Is(X < 9.3f, true, "turned off");

        Pit();
        Press();
        Press();
        Go(10f, 0.25f);
        Is((int)body.excludeLayers != 0, true, "through");
        Cutscene.Active = true;
        Call(player, "LateUpdate");
        Is((int)body.excludeLayers, 0, "a cutscene finds the player solid");

        Pit();
        player.gameObject.components.Remove(typeof(Collider2D));
        Press();
        Press();
        player.rigidbody.velocity = new Vector2(10f, 0f);
        Frames(0.1f);
        Call(plugin, "Update");
        Is(string.Join("|", NotificationStack.Instance.shown.ToArray()), "Dash Flight: dashing through pit borders is off, the game changed", "its failure is told");
        Press();
        Is(player.dashes, 2, "and the flight goes on");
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
        Crossing();
        return Done();
    }
}
