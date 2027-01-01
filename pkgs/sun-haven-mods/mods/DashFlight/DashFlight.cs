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

        const string Flying = "flying after a dash", Passing = "dashing through pit borders";
        // Above the ground: where a flight settles, and the least it keeps so that the game doesn't call it a landing.
        const float Clearance = 1f, Least = 0.1f;
        // A second. Up is quicker: a dash makes up for what was lost at once, and there are stairs.
        const float Rise = 12f, Sink = 2f;
        // Seconds from one dash to the next while the key is held, and how long one carries.
        const float Again = 0.35f, Carry = 0.75f;

        static Parts parts;
        static ConfigEntry<bool> on, through;
        static ConfigEntry<int> mana;
        static FieldInfo movement, depth, height, power;
        static bool flying;
        // The game's depth: less is higher. And the highest since the player left the ground.
        static float at, top;
        static float since;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            flying = false;
            top = float.MaxValue;
            on = Config.Bind("Flight", "Fly by dashing", true, "In the air with the game's own dashes used up, each jump is another full dash at the same height. Hold the key to keep dashing, let go to come down.");
            mana = Config.Bind("Flight", "Mana a dash", 3, new ConfigDescription("What each dash after the game's own costs.", new AcceptableValueRange<int>(0, 10)));
            through = Config.Bind("Flight", "Pass pit borders", true, "Dashing at a pit's edge goes over it anywhere, not only at the jump spots. Walls still stop you.");
            parts.Start(Flying, () =>
            {
                movement = Parts.Need(AccessTools.DeclaredField(typeof(Player), "_movement"));
                depth = Parts.Need(AccessTools.DeclaredField(typeof(Player), "_currentDepth"));
                height = Parts.Need(AccessTools.DeclaredField(typeof(EntityMovement), "_currentHeight"));
                power = Parts.Need(AccessTools.DeclaredField(typeof(EntityMovement), "_currentJumpPower"));
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Player), "LateUpdate")), Parts.Patch(typeof(Plugin), "BeforeLateUpdate"));
            });
            parts.Start(Passing, Borders.Start);
            Logger.LogInfo(Name + " loaded: " + parts.State(Flying, on.Value) + ", " + parts.State(Passing, through.Value && !parts.Off(Flying)));
        }

        void Update() { parts.Tell(); }

        // The game works out here how high the player is, whether that is a landing, and whether a key press is a dash.
        static void BeforeLateUpdate(Player __instance)
        {
            if (__instance != Player.Instance) return;
            if (!parts.Off(Passing))
                try { Borders.Look(__instance, through.Value && Free(__instance)); }
                catch (Exception e)
                {
                    parts.TurnOff(Passing, e);
                    Borders.Close();
                }
            if (parts.Off(Flying)) return;
            try { Fly(__instance); }
            catch (Exception e) { parts.TurnOff(Flying, e); }
        }

        static bool Free(Player player)
        {
            return !(player.pause || player.Pathing || player.Petting || player.UniqueJump || player.InMineCart || Cutscene.Active || GameManager.SceneTransitioning);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Fly(Player player)
        {
            var z = player.Graphics.position.z;
            top = player.Grounded ? z : Mathf.Min(top, z);
            if (!on.Value || player.Grounded || !Free(player))
            {
                flying = false;
                return;
            }
            since += Time.deltaTime;
            if (!UIHandler.InventoryOpen && player.Mana >= mana.Value && (PlayerInput.GetButtonDown(Wish.Button.Jump) || flying && since >= Again && PlayerInput.GetButton(Wish.Button.Jump))
                && player.AirSkipsUsed >= player.MaxAirSkips + (GameSave.Exploration.GetNode("Exploration10a") ? 1 : 0))
            {
                if (!flying) at = z;
                flying = true;
                since = 0f;
                // The game's own, with its look, sound and push.
                player.AirSkip(mana.Value);
            }
            // The game's own fall takes over.
            if (flying && since > Carry) flying = false;
            if (!flying) return;

            var ground = SingletonBehaviour<GameManager>.Instance.Depth(player.transform.position);
            // Over a pit it stays up, level with the other side.
            var wanted = player.InJumpZone || through.Value && !parts.Off(Passing) && Borders.Near(player) ? Mathf.Min(top, ground - Clearance) : ground - Clearance;
            at = at > wanted ? Mathf.Max(wanted, at - Rise * Time.deltaTime) : Mathf.Min(wanted, at + Sink * Time.deltaTime);
            at = Mathf.Min(at, ground - Least);
            var moves = movement.GetValue(player);
            height.SetValue(moves, (float)depth.GetValue(player) - at);
            power.SetValue(moves, 0f);
        }
    }
}
