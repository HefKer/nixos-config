using System;
using System.Collections;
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

namespace AutoEat
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.autoeat";
        public const string Name = "Auto-Eat";

        const string Eating = "eating by itself";
        // In seconds: between two bites, before the first one in a world, and until a bite's own animation is over.
        const float Pause = 2f, Settled = 5f, Chewed = 1f;
        // Sleep brings mana back, and from this hour on it is near.
        const int Evening = 22, Dawn = 6;
        // What an orb or a ticket counts for in gold when two foods are compared.
        const float Rare = 10f;

        static Parts parts;
        static ConfigEntry<int> health, mana;
        static MethodInfo eat;
        static FieldInfo picture;
        static Func<Dictionary<int, string>> quests;
        static Func<Dictionary<int, int>> museum;
        static bool looked;
        static float next;
        // While the game's own eating runs: what it takes at the end is whatever the player holds.
        static bool biting;
        // Told that there is nothing to eat, until it is no longer needed.
        static bool toldHealth, toldMana;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            looked = biting = toldHealth = toldMana = false;
            next = -1f;
            health = Config.Bind("Eat", "When health is below", 40, new ConfigDescription("In percent of your full health. 0 turns it off.", new AcceptableValueRange<int>(0, 90)));
            mana = Config.Bind("Eat", "When mana is below", 20, new ConfigDescription("In percent of your full mana, until 10 pm. 0 turns it off.", new AcceptableValueRange<int>(0, 90)));
            parts.Start(Eating, () =>
            {
                Recipes.Read("recipes.txt");
                eat = Parts.Need(AccessTools.DeclaredMethod(typeof(Food), "EatFoodRoutine"));
                picture = Parts.Need(AccessTools.DeclaredField(typeof(Food), "_itemSpriteRenderer"));
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Inventory), "RemoveItemAt", new[] { typeof(int), typeof(int) })), Parts.Patch(typeof(Plugin), "BeforeRemove"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Eating, health.Value > 0 || mana.Value > 0));
        }

        void Update()
        {
            parts.Tell();
            if (parts.Off(Eating)) return;
            try { Look(); }
            catch (Exception e) { parts.TurnOff(Eating, e); }
        }

        static bool BeforeRemove() { return !biting; }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Look()
        {
            var player = Player.Instance;
            if (!player || GameManager.SceneTransitioning)
            {
                next = -1f;
                return;
            }
            if (next < 0f) next = Time.unscaledTime + Settled;
            // The bar can't be changed while the player eats by hand.
            if (Time.unscaledTime < next || Cutscene.Active || player.pause || player.Dying || player.Sleeping || player.Teleporting || UIHandler.InventoryOpen || !PlayerInput.AllowChangeActionBarItem) return;
            var hour = SingletonBehaviour<DayCycle>.Instance.Time.Hour;
            if (!Need(player.Health, player.MaxHealth, health.Value, f => f.Health, "health", ref toldHealth) && hour < Evening && hour >= Dawn)
                Need(player.Mana, player.MaxMana, mana.Value, f => f.Mana, "mana", ref toldMana);
        }

        // True when it ate.
        static bool Need(float has, float full, int below, Func<Restores, int> gives, string what, ref bool told)
        {
            if (full <= 0f || has * 100f >= full * below)
            {
                told = false;
                return false;
            }
            next = Time.unscaledTime + Pause;
            var food = Pick(full - has, has * 200f < full * below, gives);
            if (food != 0) return Bite(food);
            if (!told) Say("Your " + what + " is low, and there is nothing in your bag to eat for it");
            told = true;
            return false;
        }

        // In danger what helps most. Else potions are saved, and what still makes the player stronger goes before what costs least for what it does.
        static int Pick(float lack, bool danger, Func<Restores, int> gives)
        {
            var foods = new HashSet<int>();
            foreach (var slot in Supply.Bag.Items.Take(Supply.BagEnd))
            {
                Restores food;
                if (slot.amount <= 0 || !Recipes.Foods.TryGetValue(slot.item.ID(), out food) || gives(food) <= 0 || food.Health < 0 || food.Mana < 0) continue;
                // The game refuses leftovers.
                var dish = slot.item as FoodItem;
                if ((dish == null || !dish.Leftovers) && !Wanted(slot.item.ID())) foods.Add(slot.item.ID());
            }
            if (foods.Count == 0) return 0;
            Func<int, float> helps = id => Math.Min(lack, gives(Recipes.Foods[id]));
            return (danger
                ? foods.OrderByDescending(helps).ThenByDescending(id => Recipes.Bites(id) > 0).ThenBy(Worth)
                : foods.OrderBy(Potion).ThenByDescending(id => Recipes.Bites(id) > 0).ThenBy(id => Worth(id) / helps(id))).ThenBy(id => id).First();
        }

        static bool Potion(int id)
        {
            ItemSellInfo info;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out info) && info.isPotion;
        }

        static float Worth(int id)
        {
            ItemSellInfo info;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out info) ? info.sellPrice + Rare * (info.orbSellPrice + info.ticketSellPrice) : float.MaxValue;
        }

        // By a quest or the museum, as Item Marks tells.
        static bool Wanted(int id)
        {
            if (!looked)
            {
                looked = true;
                quests = Others.Find<Func<Dictionary<int, string>>>("ItemMarks.Plugin", "QuestWants");
                museum = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "MuseumWants");
            }
            var asked = quests == null ? null : quests();
            var shown = museum == null ? null : museum();
            return asked != null && asked.ContainsKey(id) || shown != null && shown.ContainsKey(id);
        }

        static bool Bite(int id)
        {
            var ate = false;
            Database.GetData(id, (ItemData data) => ate = Bite(data));
            return ate;
        }

        // The game's own eating, all of it in one go, so skills, lasting bonuses and experience count as by hand.
        static bool Bite(ItemData data)
        {
            var own = data.useItem as Food;
            if (!own) return false;
            // Not where the held item is: the game takes what it finds there for the one in use.
            var food = UnityEngine.Object.Instantiate(own, Player.Instance.transform);
            try
            {
                food.SetPlayer(Player.Instance);
                food.SetItemData(data);
                ((SpriteRenderer)picture.GetValue(food)).enabled = false;
                biting = true;
                var steps = (IEnumerator)eat.Invoke(food, new object[] { true });
                while (steps.MoveNext()) { }
            }
            finally
            {
                biting = false;
                UnityEngine.Object.Destroy(food.gameObject, Chewed);
            }
            Slots.Take(Supply.Bag, data.id, 1, new List<ItemAmount>(), 0, Supply.BagEnd);
            SingletonBehaviour<NotificationStack>.Instance.SendNotification("Ate " + SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos[data.id].name, data.id, 1);
            return true;
        }

        static void Say(string text) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(text); }
    }
}
