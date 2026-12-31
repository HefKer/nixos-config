using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace DashFlight
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.dashflight";
        public const string Name = "Dash Flight";

        const string Flying = "flying after a dash";
        // Above the ground: where a flight settles, and the least it keeps so that the game doesn't call it a landing.
        const float Clearance = 0.8f, Least = 0.1f;
        // A second. Up is quicker, for stairs.
        const float Rise = 4f, Sink = 2f;

        static Parts parts;
        static ConfigEntry<bool> on;
        static ConfigEntry<float> speed, mana;
        static FieldInfo movement, depth, height, power;
        static readonly FloatRef faster = new FloatRef();
        static bool flying;
        // The game's depth: less is higher.
        static float at;
        static float nextMana;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            flying = false;
            on = Config.Bind("Flight", "Fly after a dash", true, "In the air with every dash used, jump once more to fly, and again to drop. Out of mana, you drop too.");
            speed = Config.Bind("Flight", "Speed", 1.5f, new ConfigDescription("How fast you fly, as a multiple of walking.", new AcceptableValueRange<float>(1f, 3f)));
            mana = Config.Bind("Flight", "Mana a second", 5f, new ConfigDescription("What flying costs. A dash costs 2 to 6.", new AcceptableValueRange<float>(0f, 20f)));
            parts.Start(Flying, () =>
            {
                movement = Parts.Need(AccessTools.DeclaredField(typeof(Player), "_movement"));
                depth = Parts.Need(AccessTools.DeclaredField(typeof(Player), "_currentDepth"));
                height = Parts.Need(AccessTools.DeclaredField(typeof(EntityMovement), "_currentHeight"));
                power = Parts.Need(AccessTools.DeclaredField(typeof(EntityMovement), "_currentJumpPower"));
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Player), "LateUpdate")), Parts.Patch(typeof(Plugin), "BeforeLateUpdate"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Flying, on.Value));
        }

        void Update() { parts.Tell(); }

        // The game works out here how high the player is, whether that is a landing, and whether a key press is a dash.
        static void BeforeLateUpdate(Player __instance)
        {
            if (parts.Off(Flying) || __instance != Player.Instance) return;
            try { Fly(__instance); }
            catch (Exception e)
            {
                parts.TurnOff(Flying, e);
                Drop(__instance);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Fly(Player player)
        {
            var can = on.Value && !player.Grounded && !player.pause && !player.Pathing && !player.Petting && !player.UniqueJump && !player.InMineCart && !Cutscene.Active && !GameManager.SceneTransitioning;
            var pressed = can && !UIHandler.InventoryOpen && PlayerInput.GetButtonDown(Wish.Button.Jump);
            if (!flying)
            {
                if (!pressed || player.AirSkipsUsed < player.MaxAirSkips + (GameSave.Exploration.GetNode("Exploration10a") ? 1 : 0) || player.Mana < mana.Value) return;
                flying = true;
                at = player.Graphics.position.z;
                nextMana = 0f;
                faster.value = speed.Value;
                player.moveSpeedMultipliers.Add(faster);
            }
            else if (!can || pressed)
            {
                Drop(player);
                return;
            }
            if (nextMana <= 0f)
            {
                if (player.Mana < mana.Value)
                {
                    Drop(player);
                    return;
                }
                player.UseMana(mana.Value);
                nextMana += 1f;
            }
            nextMana -= Time.deltaTime;

            float ground = SingletonBehaviour<GameManager>.Instance.Depth(player.transform.position), wanted = ground - Clearance;
            if (at > wanted) at = Mathf.Max(wanted, at - Rise * Time.deltaTime);
            // Over a pit it stays up, level with the other side.
            else if (!player.InJumpZone) at = Mathf.Min(wanted, at + Sink * Time.deltaTime);
            at = Mathf.Min(at, ground - Least);
            var moves = movement.GetValue(player);
            height.SetValue(moves, (float)depth.GetValue(player) - at);
            power.SetValue(moves, 0f);
        }

        // The game's own fall takes over.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Drop(Player player)
        {
            flying = false;
            player.moveSpeedMultipliers.Remove(faster);
        }
    }
}
