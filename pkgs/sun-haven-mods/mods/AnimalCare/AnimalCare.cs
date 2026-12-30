using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace AnimalCare
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.animalcare";
        public const string Name = "Animal Care";

        const string Caring = "caring for every animal nearby", Feeding = "feeding from chests";
        const int Food = 13201, NameTag = 13202;
        // About a screen around the player; a barn is smaller.
        const float Reach = 15f;
        // The bag without the clothes.
        const int BagEnd = 50;

        static Parts parts;
        static ConfigEntry<bool> all, feeds;
        static MethodInfo feed, pet;
        // While the game's own feeding and petting runs for the others: its food is already taken, and what they give lands at the player's feet.
        static bool caring;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            caring = false;
            all = Config.Bind("Animals", "Care for all nearby", true,
                "Petting or feeding one animal does the same for every other one around you. Off: one at a time, as in the game.");
            feeds = Config.Bind("Animals", "Feed from chests", true,
                "Hungry ones are fed too, with Animal Food from your chests on any farm, then from your bag. Off: only with food in hand, as in the game.");
            var harmony = new Harmony(Id);
            parts.Start(Caring, () =>
            {
                pet = Parts.Need(AccessTools.DeclaredMethod(typeof(Animal), "PetAnimal"));
                var drop = Parts.Need(AccessTools.DeclaredMethod(typeof(Pickup), "Spawn", new[]
                {
                    typeof(float), typeof(float), typeof(float), typeof(int), typeof(int), typeof(bool), typeof(float),
                    typeof(Pickup.BounceAnimation), typeof(float), typeof(float), typeof(bool)
                }));
                harmony.Patch(drop, Parts.Patch(typeof(Plugin), "BeforeDrop"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Animal), "Interact")), postfix: Parts.Patch(typeof(Plugin), "AfterInteract"));
            });
            parts.Start(Feeding, () =>
            {
                Farm.Read("chests.txt");
                Stock.Forget();
                feed = Parts.Need(AccessTools.DeclaredMethod(typeof(Animal), "FeedAnimal"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Inventory), "RemoveItemAt", new[] { typeof(int), typeof(int) })), Parts.Patch(typeof(Plugin), "BeforeRemove"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Caring, all.Value) + ", " + parts.State(Feeding, feeds.Value));
        }

        void Update() { parts.Tell(); }

        static bool BeforeRemove() { return !caring; }

        static void BeforeDrop(ref float x, ref float y, ref float z)
        {
            if (!caring) return;
            var feet = Player.Instance.GraphicsPosition;
            x = feet.x;
            y = feet.y;
            z = Player.Instance.Graphics.position.z;
        }

        static void AfterInteract(int interactType)
        {
            if (interactType != 0 || caring || !all.Value || parts.Off(Caring)) return;
            try { Care(); }
            catch (Exception e) { parts.TurnOff(Caring, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Care()
        {
            // With a name tag in hand the press renames.
            if (!Player.Instance || Player.Instance.CurrentItem.ID() == NameTag) return;
            Vector2 at = Player.Instance.transform.position;
            // A temporary one isn't the player's: it leaves once collected.
            var near = SingletonBehaviour<NPCManager>.Instance.animals.Values.Where(a => a && a.Active && a.Scene == ScenePortalManager.ActiveSceneName
                && a.animalItem != null && a.animalItem.animalData != null && !a.animalItem.animalData.temporary && Vector2.Distance(at, a.transform.position) <= Reach).ToList();
            int fed = 0, petted = 0;
            if (feeds.Value && !parts.Off(Feeding))
            {
                try { fed = Feed(near.Where(a => a.animalItem.animalData.Hungry).ToList()); }
                catch (Exception e) { parts.TurnOff(Feeding, e); }
            }
            foreach (var animal in near.Where(a => !a.animalItem.animalData.hasPetted))
            {
                Run(pet, animal);
                petted++;
            }
            var hungry = near.Count(a => a.animalItem.animalData.Hungry);
            var did = new List<string>();
            if (fed > 0) did.Add("fed " + fed);
            if (petted > 0) did.Add("petted " + petted);
            if (did.Count == 0) return;
            var text = string.Join(", ", did.ToArray());
            SingletonBehaviour<NotificationStack>.Instance.SendNotification(char.ToUpperInvariant(text[0]) + text.Substring(1) + (hungry > 0 ? ". " + hungry + " still hungry: no Animal Food left" : ""));
        }

        static void Run(MethodInfo what, Animal animal)
        {
            caring = true;
            try { what.Invoke(animal, null); }
            finally
            {
                caring = false;
                animal.SetupAnimalCanvas();
            }
        }

        // Returns how many ate. Food nobody ate goes back into the bag, after a failure too.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Feed(List<Animal> hungry)
        {
            if (hungry.Count == 0) return 0;
            var food = new List<ItemAmount>();
            var fed = 0;
            try
            {
                Take(hungry.Count, food);
                foreach (var animal in hungry.Take(food.Sum(f => f.amount)).ToList())
                {
                    try { Run(feed, animal); }
                    finally { if (!animal.animalItem.animalData.Hungry) fed++; }
                }
            }
            finally
            {
                var left = food.Sum(f => f.amount) - fed;
                if (left > 0)
                {
                    var back = left;
                    Slots.Add(Player.Instance.Inventory, food[0].item, ref back, 0, BagEnd);
                    var at = Player.Instance.transform.position;
                    if (back > 0) Pickup.Spawn(at.x, at.y, at.z, food[0].item, back);
                }
                Stock.Forget();
            }
            return fed;
        }

        static void Take(int amount, List<ItemAmount> food)
        {
            Func<int> missing = () => amount - food.Sum(f => f.amount);
            // Online, another player may have a chest open: then it isn't in the game's list.
            foreach (var chest in Stock.Live.Where(c => ChestManager.associatedChests.ContainsKey(c.sellingInventory)).ToList())
            {
                var before = food.Count;
                Slots.Take(chest.sellingInventory, Food, missing(), food);
                if (food.Count > before) chest.UpdateChestForMultiplayer();
            }
            foreach (var farm in GameManager.Multiplayer ? new Farm[0] : Farm.All)
                if (missing() > 0) farm.Take(Food, missing(), food, true);
            if (missing() > 0) Slots.Take(Player.Instance.Inventory, Food, missing(), food, 0, BagEnd);
        }
    }
}
