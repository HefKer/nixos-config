using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Wish;

namespace ShorterAnimations
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        // Names the settings file.
        public const string Id = "hefker.sunhaven.shorteranimations";
        public const string Name = "Shorter Animations";

        const string Tools = "faster tools";
        const string Carts = "skipping the cart ride";

        static ManualLogSource log;
        static ConfigEntry<float> toolSpeed;
        static ConfigEntry<bool> skipCart;
        static readonly HashSet<string> off = new HashSet<string>();
        static readonly Queue<string> untold = new Queue<string>();

        void Awake()
        {
            log = Logger;
            toolSpeed = Config.Bind("Tools", "Tool speed", 2f, new ConfigDescription(
                "How many times faster you swing the pickaxe, axe, hoe, watering can and scythe. 1 is the game's own speed. Weapons and the fishing rod keep theirs.",
                new AcceptableValueRange<float>(1f, 4f)));
            skipCart = Config.Bind("Mine cart", "Skip the ride", true,
                "Picking a floor takes you straight there, without the cart ride out and in.");

            var harmony = new Harmony(Id);
            Part(Tools, () =>
            {
                harmony.Patch(Need(AccessTools.DeclaredMethod(typeof(Weapon), "AttackSpeed")), postfix: Patch("AfterWeaponSpeed"));
                // Filling the can answers a fixed speed without asking Weapon.
                harmony.Patch(Need(AccessTools.DeclaredMethod(typeof(WateringCan), "AttackSpeed")), postfix: Patch("AfterCanSpeed"));
            });
            Part(Carts, () =>
            {
                CartSkip.Find();
                harmony.Patch(Need(AccessTools.DeclaredMethod(typeof(Cart), "Ride")), prefix: Patch("BeforeRide"));
            });
            log.LogInfo(Name + " loaded: " + State(Tools, toolSpeed.Value > 1f) + ", " + State(Carts, skipCart.Value));
        }

        void Update()
        {
            if (untold.Count == 0) return;
            try { Tell(); }
            catch (Exception e)
            {
                untold.Clear();
                log.LogWarning(Name + ": no on-screen message, " + e.Message);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Tell()
        {
            if (!Player.Instance || !SingletonBehaviour<NotificationStack>.Instance) return;
            SingletonBehaviour<NotificationStack>.Instance.SendNotification(untold.Dequeue());
        }

        static void AfterWeaponSpeed(Weapon __instance, WeaponType ____weaponType, ref float __result)
        {
            if (off.Contains(Tools) || __instance is WateringCan || __instance is FishingRod) return;
            if (__instance is Tool || ____weaponType == WeaponType.Scythe) Speed(__instance, ref __result);
        }

        static void AfterCanSpeed(WateringCan __instance, ref float __result)
        {
            if (!off.Contains(Tools)) Speed(__instance, ref __result);
        }

        static void Speed(Weapon tool, ref float speed)
        {
            // Other players' tools keep the pace their own game plays them at.
            if (tool.Player && ReferenceEquals(tool.Player, Player.Instance)) speed *= toolSpeed.Value;
        }

        // False replaces the game's ride.
        static bool BeforeRide(Cart __instance, Vector2 from, Vector2 to, MinecartRide start)
        {
            if (off.Contains(Carts) || !skipCart.Value) return true;
            try
            {
                switch (start)
                {
                    case MinecartRide.Start: return !CartSkip.Leave(__instance, to.y > from.y);
                    case MinecartRide.Finish: return !CartSkip.Arrive(__instance, to);
                    // The intro's endless ride.
                    default: return true;
                }
            }
            catch (Exception e)
            {
                TurnOff(Carts, e);
                return true;
            }
        }

        static void Part(string part, Action start)
        {
            try { start(); }
            catch (Exception e) { TurnOff(part, e); }
        }

        static void TurnOff(string part, Exception why)
        {
            if (!off.Add(part)) return;
            log.LogError(Name + ": " + part + " is off: " + why);
            untold.Enqueue(Name + ": " + part + " is off, the game changed");
        }

        static string State(string part, bool on)
        {
            return part + (on && !off.Contains(part) ? " on" : " off");
        }

        static HarmonyMethod Patch(string method)
        {
            return new HarmonyMethod(AccessTools.DeclaredMethod(typeof(Plugin), method));
        }

        internal static T Need<T>(T member, [CallerLineNumber] int line = 0) where T : MemberInfo
        {
            if (member == null) throw new MissingMemberException("the game no longer has what line " + line + " looks up");
            return member;
        }
    }

    static class CartSkip
    {
        static FieldInfo next, prev, rolling, up;
        static MethodInfo sit, enter;

        internal static void Find()
        {
            next = Plugin.Need(AccessTools.DeclaredField(typeof(Cart), "nextScenePortal"));
            prev = Plugin.Need(AccessTools.DeclaredField(typeof(Cart), "prevScenePortal"));
            rolling = Plugin.Need(AccessTools.DeclaredField(typeof(Cart), "_rolling"));
            up = Plugin.Need(AccessTools.DeclaredField(typeof(Cart), "_up"));
            sit = Plugin.Need(AccessTools.DeclaredMethod(typeof(Cart), "PutPlayerInMinecart"));
            enter = Plugin.Need(AccessTools.DeclaredMethod(typeof(ScenePortalSpot), "OnTriggerEnter2D"));
        }

        // Enters the portal the cart would have rolled into, so the game's own checks and floor change run. False when it didn't open.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Leave(Cart cart, bool north)
        {
            var portal = (ScenePortalSpot)(north ? next : prev).GetValue(cart);
            if (!portal || (bool)rolling.GetValue(cart) || GameManager.SceneTransitioning) return false;
            var player = Player.Instance;
            try
            {
                sit.Invoke(cart, null);
                player.facingDirection = north ? Direction.North : Direction.South;
                // The floor change reads it to pick the arrival side.
                up.SetValue(cart, north);
                enter.Invoke(portal, new object[] { player.GetComponent<Collider2D>() });
            }
            finally
            {
                // Pauses are counted: the game's ride seats the player again.
                if (GameManager.SceneTransitioning) rolling.SetValue(cart, true);
                else cart.UnParentCart();
            }
            return GameManager.SceneTransitioning;
        }

        // Runs behind the black screen.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Arrive(Cart cart, Vector2 to)
        {
            // Ride parks the cart this far left of its path.
            cart.transform.position = new Vector3(to.x - 0.25f, to.y, cart.transform.position.z);
            cart.ExitCart();
            var player = Player.Instance;
            var at = player.transform.position;
            player.SetPosition(new Vector3(at.x, at.y, 0f));
            return true;
        }
    }
}
