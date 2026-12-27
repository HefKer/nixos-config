using System;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Wish;

static class Test
{
    static int failed;

    static void Is(object got, object want, string what)
    {
        if (Equals(got, want)) return;
        failed++;
        Console.WriteLine("FAIL " + what + ": got " + got + ", want " + want);
    }

    static void Near(float got, float want, string what)
    {
        Is(Math.Abs(got - want) < 0.001f, true, what + " (" + got + ", want " + want + ")");
    }

    static ShorterAnimations.Plugin Launch(string settings)
    {
        Harmony.UnpatchID(ShorterAnimations.Plugin.Id);
        foreach (var name in new[] { "off", "untold" })
        {
            var set = AccessTools.Field(typeof(ShorterAnimations.Plugin), name).GetValue(null);
            AccessTools.Method(set.GetType(), "Clear").Invoke(set, null);
        }
        var file = Path.Combine(Paths.ConfigPath, ShorterAnimations.Plugin.Id + ".cfg");
        File.WriteAllText(file, settings);
        var plugin = new ShorterAnimations.Plugin();
        AccessTools.Method(typeof(ShorterAnimations.Plugin), "Awake").Invoke(plugin, null);
        return plugin;
    }

    static void Update(ShorterAnimations.Plugin plugin)
    {
        AccessTools.Method(typeof(ShorterAnimations.Plugin), "Update").Invoke(plugin, null);
    }

    static T Held<T>(Player by, WeaponType type = WeaponType.None) where T : Weapon, new()
    {
        var w = new T();
        w.SetPlayer(by);
        w.SetType(type);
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
        Near(Held<Sword>(me, WeaponType.Scythe).AttackSpeed(), 2.4f, "scythe doubles");
        Near(Held<Sword>(me, WeaponType.Sword).AttackSpeed(), 1.2f, "sword keeps its speed");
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
        Update(plugin);
        NotificationStack.Instance = stack;
        Update(plugin);
        Update(plugin);
        Is(string.Join("|", stack.shown.ToArray()), "Shorter Animations: skipping the cart ride is off, the game changed", "told once, when it can be shown");
        cart = NewCart(out next, out prev);
        cart.Ride(here, north, MinecartRide.Start);
        Is(next.used + "/" + cart.rides.Count, "0/1", "the part stays off");
        Near(Held<Pickaxe>(Player.Instance).AttackSpeed(), 2.4f, "the other part stays on");
    }

    static int Main()
    {
        var dir = Path.Combine(Directory.GetCurrentDirectory(), "config");
        Directory.CreateDirectory(dir);
        foreach (var path in new[] { "ConfigPath", "BepInExConfigPath" })
            AccessTools.Property(typeof(Paths), path).GetSetMethod(true).Invoke(null, new object[] { path == "ConfigPath" ? dir : Path.Combine(dir, "BepInEx.cfg") });
        ToolSpeeds();
        CartRides();
        Breaking();
        Console.WriteLine(failed == 0 ? "all passed" : failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
