using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using PSS;
using Shared;
using UnityEngine;
using Wish;

namespace WalkByForaging
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.walkbyforaging";
        public const string Name = "Walk-By Foraging";

        const string Picking = "picking up as you pass";
        const float LookEvery = 1f, Reach = 1.5f;
        // The game's ground is tilted: a step north is this much longer than one east.
        const float Tilt = 1.4142135f;

        static Parts parts;
        static ConfigEntry<bool> on;
        static List<Forageable> near;
        static float nextLook;
        static int lookedIn;
        // While the game's own picking runs for something passed.
        static bool passing;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            near = new List<Forageable>();
            nextLook = 0f;
            passing = false;
            on = Config.Bind("Forage", "Pick up as you pass", true, "What lies on the ground to be picked goes into your bag as you walk by, without a key or a stop. Trees, chests and what has to be broken stay as they are.");
            parts.Start(Picking, () =>
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Player), "Pickup", new[] { typeof(int), typeof(int), typeof(bool) })), Parts.Patch(typeof(Plugin), "BeforePickup")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Picking, on.Value));
        }

        void Update()
        {
            parts.Tell();
            if (!on.Value || parts.Off(Picking)) return;
            try { Look(); }
            catch (Exception e) { parts.TurnOff(Picking, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            if (!Player.Instance || GameManager.SceneTransitioning || Cutscene.Active || Player.Instance.pause) return;
            if (Time.unscaledTime >= nextLook || lookedIn != ScenePortalManager.ActiveSceneIndex)
            {
                nextLook = Time.unscaledTime + LookEvery;
                lookedIn = ScenePortalManager.ActiveSceneIndex;
                near = UnityEngine.Object.FindObjectsOfType<Forageable>().Where(f => f.collectionType == ForageCollectType.Pickup).ToList();
            }
            var at = Player.Instance.transform.position;
            foreach (var plant in near)
            {
                if (!plant || !Within(at, plant.RealCenter) || !plant.InteractionPoint.canInteract) continue;
                passing = true;
                try { plant.Interact(0); }
                finally { passing = false; }
            }
        }

        static bool Within(Vector3 at, Vector3 plant)
        {
            float x = plant.x - at.x, y = (plant.y - at.y) / Tilt;
            return x * x + y * y <= Reach * Reach;
        }

        // The game's own slows the player down, and loses the first of two in a row.
        static bool BeforePickup(int item, int amount, bool rollForExtra)
        {
            if (!passing) return true;
            Take(item, amount, rollForExtra);
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Take(int item, int amount, bool rollForExtra)
        {
            if (rollForExtra)
            {
                // As the game rolls for it.
                var skill = GameSave.Exploration.GetNodeAmount("Exploration1c");
                if (GameSave.Exploration.GetNode("Exploration1c") && Utilities.Chance(skill * 0.1f + 0.1f)) amount++;
                if (Utilities.Chance(Player.Instance.GetStat(StatType.ExtraForageableChance))) amount++;
            }
            Database.GetData(item, (ItemData data) => Player.Instance.Inventory.AddItem(data.GenerateItem(), amount, 0, true));
        }
    }
}
