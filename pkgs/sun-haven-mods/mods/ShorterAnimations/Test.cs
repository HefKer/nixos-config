using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    static ShorterAnimations.Plugin Launch(string settings)
    {
        return Launch<ShorterAnimations.Plugin>(ShorterAnimations.Plugin.Id, settings);
    }

    static T Held<T>(Player by, HitType hit = HitType.Normal) where T : Weapon, new()
    {
        var w = new T();
        w.SetPlayer(by);
        w.Hits(hit);
        return w;
    }

    static Cart NewCart(out ScenePortalSpot next, out ScenePortalSpot prev)
    {
        GameManager.SceneTransitioning = false;
        var player = new Player();
        player.components[typeof(Collider2D)] = new Collider2D();
        Player.Instance = player;
        next = new ScenePortalSpot();
        prev = new ScenePortalSpot();
        var cart = new Cart();
        cart.SetPortals(next, prev);
        cart.transform.position = new Vector3(10f, 5f, 3f);
        return cart;
    }

    static readonly Vector2 here = new Vector2(10.25f, 5f), north = new Vector2(10.25f, 25f), south = new Vector2(10.25f, -15f);

    static void ToolSpeeds()
    {
        Launch("");
        var me = Player.Instance = new Player();
        Near(Held<Pickaxe>(me).AttackSpeed(), 2.4f, "pickaxe doubles, on top of the player's own bonuses");
        Near(Held<Sword>(me, HitType.Scythe).AttackSpeed(), 2.4f, "scythe doubles");
        Near(Held<Sword>(me).AttackSpeed(), 1.2f, "sword keeps its speed");
        Near(Held<FishingRod>(me).AttackSpeed(), 1.2f, "rod keeps its speed");
        Near(Held<Pickaxe>(new Player()).AttackSpeed(), 1.2f, "another player's pickaxe keeps its speed");
        Near(Held<Pickaxe>(null).AttackSpeed(), 1.2f, "a tool nobody holds keeps its speed");
        var can = Held<WateringCan>(me);
        Near(can.AttackSpeed(), 2.4f, "watering doubles once");
        can.Fill(true);
        Near(can.AttackSpeed(), 0.75f, "filling the can doubles");

        var plugin = Launch("[Tools]\nTool speed = 1.5\n");
        Near(Held<Pickaxe>(me).AttackSpeed(), 1.8f, "the setting is read");
        plugin.Config[new BepInEx.Configuration.ConfigDefinition("Tools", "Tool speed")].BoxedValue = 1f;
        Near(Held<Pickaxe>(me).AttackSpeed(), 1.2f, "a change applies at once, 1 is the game's speed");
        Launch("[Tools]\nTool speed = 50\n");
        Near(Held<Pickaxe>(me).AttackSpeed(), 4.8f, "too high a speed is held at 4");
        Launch("[Tools]\nTool speed = fast\n");
        Near(Held<Pickaxe>(me).AttackSpeed(), 2.4f, "a broken setting is the default");
    }

    static void CartRides()
    {
        ScenePortalSpot next, prev;
        Launch("");
        var cart = NewCart(out next, out prev);
        cart.Ride(here, north, MinecartRide.Start);
        Is(cart.rides.Count, 0, "no ride out");
        Is(next.used + "/" + prev.used, "1/0", "going down a floor opens the north portal once");
        Is(cart.GoingNorth, true, "arrival side north");
        Is(Player.Instance.InMineCart, true, "the floor change finds the player in the cart");
        Is(cart.Rolling, true, "the cart can't be used while the floor changes");
        cart.Ride(here, north, MinecartRide.Start);
        Is(next.used, 1, "a second pick does nothing");

        cart = NewCart(out next, out prev);
        cart.Ride(here, south, MinecartRide.Start);
        Is(next.used + "/" + prev.used, "0/1", "going back opens the south portal");
        Is(cart.GoingNorth, false, "arrival side south");

        cart = NewCart(out next, out prev);
        GameManager.SceneTransitioning = true;
        cart.Ride(here, north, MinecartRide.Finish);
        Is(cart.rides.Count, 0, "no ride in");
        Is(cart.exits, 1, "the player gets out");
        Near(cart.transform.position.x, 10f, "cart parked on its track");
        Near(cart.transform.position.y, 25f, "cart parked at the ride's end");
        Near(cart.transform.position.z, 3f, "cart keeps its depth");
        Near(Player.Instance.transform.position.y, 25f, "player beside it");
        Is(Player.Instance.cameraResets, 1, "camera follows");
        Is(Player.Instance.InMineCart || Player.Instance.pauses.Count > 0, false, "player free to move");

        cart = NewCart(out next, out prev);
        cart.Ride(here, north, MinecartRide.Constant);
        Is(cart.rides.Count, 1, "the intro's ride plays");

        cart = NewCart(out next, out prev);
        next.blocked = true;
        cart.Ride(here, north, MinecartRide.Start);
        Is(cart.rides.Count, 1, "a portal that doesn't open leaves the game's ride");
        Is(Player.Instance.pauses.Count, 1, "with the player paused once");

        cart = NewCart(out next, out prev);
        cart.SetPortals(null, prev);
        cart.Ride(here, north, MinecartRide.Start);
        Is(cart.rides.Count, 1, "a cart without that portal rides");

        Launch("[Mine cart]\nSkip the ride = false\n");
        cart = NewCart(out next, out prev);
        cart.Ride(here, north, MinecartRide.Start);
        Is(cart.rides.Count, 1, "switched off, it rides");
    }

    static void Pickups()
    {
        var plugin = Launch("");
        var me = Player.Instance = new Player();
        me.Pickup(5);
        Near(me.waits[0], 0.13f / 3f, "bending down");
        Near(me.waits[1], 0.4f / 3f, "and holding it up, three times as fast");
        Is(me.Inventory.held[5], 1, "still picked up");
        var drop = new Pickup();
        drop.GoToPlayer(0.4f);
        Near(drop.waited, 0.4f / 3f, "a drop starts sooner");
        me.transform.position = new Vector3(5f, 0f, 0f);
        var flight = drop.Fly(me);
        flight.MoveNext();
        Near(drop.Body.velocity.x, 9f, "and flies faster");
        drop.transform.position = new Vector3(4.9f, 0f, 0f);
        flight.MoveNext();
        Near(drop.Body.velocity.x, 5f, "not past the player");
        Is(flight.MoveNext() && !flight.MoveNext(), true, "to the end");
        plugin.Config[new BepInEx.Configuration.ConfigDefinition("Picking up", "Pickup speed")].BoxedValue = 1f;
        me.waits.Clear();
        me.Pickup(5);
        Near(me.waits[1], 0.4f, "1 is the game's speed");
    }

    static void Breaking()
    {
        ScenePortalSpot next, prev;
        var plugin = Launch("");
        var cart = NewCart(out next, out prev);
        var stack = new NotificationStack();
        next.throws = true;
        cart.Ride(here, north, MinecartRide.Start);
        Is(cart.rides.Count, 1, "a failure leaves the game's ride");
        Is(Player.Instance.pauses.Count, 1, "with the player paused once");
        Call(plugin, "Update");
        NotificationStack.Instance = stack;
        Call(plugin, "Update");
        Call(plugin, "Update");
        Is(string.Join("|", stack.shown.ToArray()), "Shorter Animations: skipping the cart ride is off, the game changed", "told once, when it can be shown");
        cart = NewCart(out next, out prev);
        cart.Ride(here, north, MinecartRide.Start);
        Is(next.used + "/" + cart.rides.Count, "0/1", "the part stays off");
        Near(Held<Pickaxe>(Player.Instance).AttackSpeed(), 2.4f, "the other part stays on");
    }

    static int Main()
    {
        ToolSpeeds();
        CartRides();
        Pickups();
        Breaking();
        return Done();
    }
}
