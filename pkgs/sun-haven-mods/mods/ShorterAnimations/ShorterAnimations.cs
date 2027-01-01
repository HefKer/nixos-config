using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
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
        const string Pickups = "faster pickups";

        static Parts parts;
        static ConfigEntry<float> toolSpeed, pickupSpeed;
        static ConfigEntry<bool> skipCart;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            toolSpeed = Config.Bind("Tools", "Swing speed", 2.5f, new ConfigDescription(
                "How many times faster you swing the pickaxe, axe, hoe, watering can and scythe. 1 is the game's own speed. Weapons and the fishing rod keep theirs.",
                new AcceptableValueRange<float>(1f, 4f)));
            pickupSpeed = Config.Bind("Picking up", "Pickup speed", 3f, new ConfigDescription(
                "How many times faster you hold up what you pick, standing still, and what lies around flies to you. 1 is the game's own speed.",
                new AcceptableValueRange<float>(1f, 5f)));
            skipCart = Config.Bind("Mine cart", "Skip the ride", true,
                "Picking a floor takes you straight there, without the cart ride out and in.");

            var harmony = new Harmony(Id);
            parts.Start(Tools, () =>
            {
                Field.Start();
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Weapon), "AttackSpeed")), postfix: Parts.Patch(typeof(Plugin), "AfterWeaponSpeed"));
                // Filling the can answers a fixed speed without asking Weapon.
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(WateringCan), "AttackSpeed")), postfix: Parts.Patch(typeof(Plugin), "AfterCanSpeed"));
            });
            parts.Start(Carts, () =>
            {
                CartSkip.Find();
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Cart), "Ride")), prefix: Parts.Patch(typeof(Plugin), "BeforeRide"));
            });
            parts.Start(Pickups, () =>
            {
                PickupSpeed.Find();
                foreach (var step in PickupSpeed.Steps()) harmony.Patch(step, transpiler: Parts.Patch(typeof(PickupSpeed), "Shorten"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Pickup), "GoToPlayer")), prefix: Parts.Patch(typeof(Plugin), "BeforeFlight"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Pickup), "goToPlayer")), postfix: Parts.Patch(typeof(Plugin), "AfterFlight"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Tools, toolSpeed.Value > 1f) + ", " + parts.State(Carts, skipCart.Value) + ", " + parts.State(Pickups, pickupSpeed.Value > 1f));
        }

        void Update() { parts.Tell(); }

        internal static float Hurry { get { return parts.Off(Pickups) ? 1f : pickupSpeed.Value; } }

        static void BeforeFlight(ref float delay) { delay /= Hurry; }

        static void AfterFlight(Pickup __instance, ref IEnumerator __result) { __result = Fly(__instance, __result); }

        // The game sets the speed anew before every step.
        static IEnumerator Fly(Pickup drop, IEnumerator game)
        {
            while (game.MoveNext())
            {
                if (!parts.Off(Pickups))
                    try { PickupSpeed.Push(drop, Hurry); }
                    catch (Exception e) { parts.TurnOff(Pickups, e); }
                yield return game.Current;
            }
        }

        static void AfterWeaponSpeed(Weapon __instance, ref float __result)
        {
            if (parts.Off(Tools) || __instance is WateringCan || __instance is FishingRod) return;
            if (__instance is Tool || Field.IsScythe(__instance)) Speed(__instance, ref __result);
        }

        static void AfterCanSpeed(WateringCan __instance, ref float __result)
        {
            if (!parts.Off(Tools)) Speed(__instance, ref __result);
        }

        static void Speed(Weapon tool, ref float speed)
        {
            // Other players' tools keep the pace their own game plays them at.
            if (tool.Player && ReferenceEquals(tool.Player, Player.Instance)) speed *= toolSpeed.Value;
        }

        // False replaces the game's ride.
        static bool BeforeRide(Cart __instance, Vector2 from, Vector2 to, MinecartRide start)
        {
            if (parts.Off(Carts) || !skipCart.Value) return true;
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
                parts.TurnOff(Carts, e);
                return true;
            }
        }
    }

    static class PickupSpeed
    {
        // Seconds the game shows bending down, then holding it up, each in a callback of Player.Pickup.
        static readonly float[] waits = { 0.13f, 0.4f };
        static FieldInfo body, player;
        static MethodInfo pace;

        internal static void Find()
        {
            body = Parts.Need(AccessTools.DeclaredField(typeof(Pickup), "rb"));
            player = Parts.Need(AccessTools.DeclaredField(typeof(Pickup), "player"));
            pace = Parts.Need(AccessTools.DeclaredMethod(typeof(PickupSpeed), "Pace"));
        }

        // The callbacks have no names of their own: found by what they wait.
        internal static List<MethodBase> Steps()
        {
            var own = Inside(typeof(Player)).SelectMany(t => t.GetMethods(AccessTools.allDeclared)).Where(m => (m.DeclaringType.FullName + m.Name).Contains("<Pickup>") && m.GetMethodBody() != null).ToList();
            return waits.Select(w =>
            {
                var step = own.Where(m => PatchProcessor.GetOriginalInstructions(m).Any(i => Is(i, w))).ToList();
                if (step.Count != 1) throw new MissingMethodException("picking up no longer waits " + w + " seconds");
                return (MethodBase)step[0];
            }).Distinct().ToList();
        }

        static IEnumerable<Type> Inside(Type type) { return type.GetNestedTypes(AccessTools.all).SelectMany(t => new[] { t }.Concat(Inside(t))); }

        static bool Is(CodeInstruction code, float wait) { return code.opcode == OpCodes.Ldc_R4 && (float)code.operand == wait; }

        static IEnumerable<CodeInstruction> Shorten(IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                yield return code;
                if (waits.Any(w => Is(code, w))) yield return new CodeInstruction(OpCodes.Call, pace);
            }
        }

        static float Pace(float wait) { return wait / Plugin.Hurry; }

        // A fish on the line has no body: it jumps by itself.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Push(Pickup drop, float times)
        {
            var rb = (Rigidbody2D)body.GetValue(drop);
            var to = (Player)player.GetValue(drop);
            if (!rb || !to) return;
            var v = rb.velocity;
            var speed = Vector2.Distance(v, new Vector2(0f, 0f));
            if (speed <= 0f) return;
            // Not past the player in one step.
            var most = Vector2.Distance(drop.transform.position, to.GraphicsPosition) / Time.fixedDeltaTime;
            var by = Math.Max(1f, Math.Min(times, most / speed));
            rb.velocity = new Vector2(v.x * by, v.y * by);
        }
    }

    static class CartSkip
    {
        static FieldInfo next, prev, rolling, up;
        static MethodInfo sit, enter;

        internal static void Find()
        {
            next = Parts.Need(AccessTools.DeclaredField(typeof(Cart), "nextScenePortal"));
            prev = Parts.Need(AccessTools.DeclaredField(typeof(Cart), "prevScenePortal"));
            rolling = Parts.Need(AccessTools.DeclaredField(typeof(Cart), "_rolling"));
            up = Parts.Need(AccessTools.DeclaredField(typeof(Cart), "_up"));
            sit = Parts.Need(AccessTools.DeclaredMethod(typeof(Cart), "PutPlayerInMinecart"));
            enter = Parts.Need(AccessTools.DeclaredMethod(typeof(ScenePortalSpot), "OnTriggerEnter2D"));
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
