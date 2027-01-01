using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using PSS;
using Shared;
using UnityEngine;
using Wish;

namespace StraightToBag
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.straighttobag";
        public const string Name = "Straight To Bag";

        const string Filling = "drops going straight to the bag";
        // Some drops follow a moment after the rest, from the same spot.
        const float Later = 2f;

        static Parts parts;
        static ConfigEntry<bool> on;
        // How many of the game's own drop methods are running.
        static int dropping;
        // Where something broke just now, and until when more may come.
        static Dictionary<float, float> spots;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            dropping = 0;
            spots = new Dictionary<float, float>();
            on = Config.Bind("Drops", "Straight to the bag", true, "What rocks, trees and logs drop goes into your bag at once. What doesn't fit lies on the ground as before.");
            parts.Start(Filling, () =>
            {
                var harmony = new Harmony(Id);
                foreach (var type in new[] { typeof(Rock), typeof(QuestRock), typeof(ProgressRock) }) Watch(harmony, type, "HandleRockDrop");
                foreach (var type in new[] { typeof(Wood), typeof(QuestWood), typeof(ForageTree) }) Watch(harmony, type, "HandleWoodDrop");
                Watch(harmony, typeof(Wish.Tree), "Die");
                Watch(harmony, typeof(Wish.Tree), "SpawnDrops");
                Watch(harmony, typeof(ForageTree), "Shake");
                Watch(harmony, typeof(Forageable), "Break");
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Wish.Tree), "SpawnDrops"), Parts.Patch(typeof(Plugin), "BeforeTree"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Pickup), "Spawn", new[] { typeof(float), typeof(float), typeof(float), typeof(int), typeof(int), typeof(bool), typeof(float), typeof(Pickup.BounceAnimation), typeof(float), typeof(float), typeof(bool) })), Parts.Patch(typeof(Plugin), "BeforeSpawn"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Filling, on.Value));
        }

        void Update() { parts.Tell(); }

        static void Watch(Harmony harmony, Type type, string method)
        {
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(type, method)), Parts.Patch(typeof(Plugin), "BeforeDrops"), finalizer: Parts.Patch(typeof(Plugin), "AfterDrops"));
        }

        static void BeforeDrops() { dropping++; }

        static void AfterDrops() { dropping--; }

        static void BeforeTree(Vector3 fallPosition) { spots[fallPosition.x] = Time.time + Later; }

        static bool BeforeSpawn(float x, float y, float z, int id, int amount, bool homeIn, float homeInDelay, Pickup.BounceAnimation bounceAnimation, float pickupTime, float spawnForce, bool localOnly)
        {
            if (!on.Value || parts.Off(Filling) || !Ours(x)) return true;
            try
            {
                Database.GetData(id, (ItemData data) =>
                {
                    var item = data.GenerateItem();
                    if (!Keep(item, amount)) Pickup.Spawn(x, y, z, item, amount, homeIn, homeInDelay, bounceAnimation, pickupTime, spawnForce, localOnly);
                });
                return false;
            }
            catch (Exception e)
            {
                parts.TurnOff(Filling, e);
                return true;
            }
        }

        static bool Ours(float x)
        {
            if (dropping > 0)
            {
                if (spots.Count > 50) spots.Clear();
                spots[x] = Time.time + Later;
                return true;
            }
            float until;
            return spots.TryGetValue(x, out until) && Time.time <= until;
        }

        static bool Keep(Item item, int amount)
        {
            if (parts.Off(Filling)) return false;
            try { return Put(item, amount); }
            catch (Exception e)
            {
                parts.TurnOff(Filling, e);
                return false;
            }
        }

        // What the game does with a drop once it reaches the player.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Put(Item item, int amount)
        {
            var player = Player.Instance;
            if (!player || !player.Inventory.CanAcceptFullItemStack(item, amount)) return false;
            switch (item.ID())
            {
                case 60000: player.AddMoneyAndRegisterSource(amount, 60101, 1, MoneySource.Exploration, true, true); break;
                case 60001: player.AddOrbsAndRegisterSource(amount, 60001, 1, MoneySource.Exploration, true, true); break;
                case 60002: player.AddTicketsAndRegisterSource(amount, 60002, 1, MoneySource.Exploration, true, true); break;
                default: player.Inventory.AddItem(item, amount, 0, true, true, false); break;
            }
            return true;
        }
    }
}
