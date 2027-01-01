using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

// Stands in for the other mod, found by name.
namespace ItemMarks
{
    static class Plugin
    {
        internal static Dictionary<int, string> quests = new Dictionary<int, string>();
        internal static Dictionary<int, int> museum;
        public static Dictionary<int, string> QuestWants() { return quests; }
        public static Dictionary<int, int> MuseumWants() { return museum; }
    }
}

static class Test
{
    // By the game's own numbers: food of 25 and 60 health and of 25 mana, a dish of 35 with a lasting bonus, and a potion of 30 with one.
    const int Small = 3699, Big = 3081, Blue = 3748, Dish = 3018, Potion = 2900;
    static AutoEat.Plugin plugin;

    static void World(string settings = "")
    {
        plugin = Launch<AutoEat.Plugin>(AutoEat.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData() };
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        Prefabs.Instance = new Prefabs();
        DayCycle.Instance = new DayCycle { Time = new System.DateTime(1, 2, 1, 12, 0, 0) };
        Player.Instance = new Player { Mana = 100f, MaxHealth = 160f, Health = 160f };
        ItemIcon.PrimaryInventory = null;
        GameManager.SceneTransitioning = Cutscene.Active = UIHandler.InventoryOpen = Food.breaks = false;
        PlayerInput.AllowChangeActionBarItem = true;
        ItemMarks.Plugin.quests.Clear();
        ItemMarks.Plugin.museum = null;
        Object.scene.Clear();
        foreach (var food in new Dictionary<int, int> { { Small, 30 }, { Big, 200 }, { Blue, 50 }, { Dish, 500 }, { Potion, 10 } })
        {
            PSS.Database.items[food.Key] = new FoodData { id = food.Key, health = food.Key == Small ? 25 : food.Key == Big ? 60 : food.Key == Dish ? 35 : food.Key == Potion ? 30 : 0, mana = food.Key == Blue ? 25 : 0, useItem = new Food() };
            ItemInfoDatabase.Instance.allItemSellInfos[food.Key] = new ItemSellInfo { name = "Food" + food.Key, sellPrice = food.Value, stackSize = 999, isPotion = food.Key == Potion };
        }
        ItemInfoDatabase.Instance.allItemSellInfos[7] = new ItemSellInfo { name = "Sword", stackSize = 1 };
        Later();
        Later();
    }

    static void Carry(params int[] ids) { Player.Instance.Inventory.SetSlots(new[] { 7 }.Concat(ids).Select((id, n) => new SlotItemData(id == 7 ? (Item)new NormalItem(id) : new FoodItem(id), id == 7 ? 1 : 2, n, new Slot())).ToArray()); }

    static string Later()
    {
        NotificationStack.Instance.shown.Clear();
        Time.unscaledTime += 10f;
        Call(plugin, "Update");
        return string.Join("|", NotificationStack.Instance.shown.ToArray());
    }

    static int Count(int id) { return Player.Instance.Inventory.Items.Where(i => i.item.ID() == id).Sum(i => i.amount); }

    static int Main()
    {
        World();
        Carry(Small, Big);
        Is(Later(), "", "nothing while well");
        Player.Instance.Health = 60f;
        Is(Later(), "Ate Food3699", "the cheapest for what it does");
        Is(Player.Instance.Health + " " + Count(Small) + " " + Count(7), "85 1 1", "one of it, and never what is held");
        Is(PlayerInput.AllowChangeActionBarItem, true, "and the bar is free again");
        Is(Later(), "", "enough");
        Player.Instance.Health = 28f;
        Is(Later(), "Ate Food3081", "what helps most in danger");
        Player.Instance.Health = 28f;
        Time.unscaledTime += 1f;
        Call(plugin, "Update");
        Is(Count(Big), 1, "not two at once");

        World();
        Carry(Small, Dish);
        Player.Instance.Health = 60f;
        Is(Later(), "Ate Food" + Dish, "what makes one stronger first");
        GameSave.Instance.CurrentSave.characterData.FoodStats[Dish] = 5;
        Player.Instance.Health = 60f;
        Is(Later(), "Ate Food3699", "until five of it are eaten");

        World();
        Carry(Potion, Small);
        Player.Instance.Health = 60f;
        Is(Later(), "Ate Food3699", "potions are saved");
        Player.Instance.Health = 20f;
        Is(Later(), "Ate Food2900", "for danger");

        World();
        Carry(Small, Blue);
        Player.Instance.Mana = 10f;
        Is(Later(), "Ate Food3748", "mana too");
        Player.Instance.Mana = 10f;
        DayCycle.Instance.Time = new System.DateTime(1, 2, 1, 22, 30, 0);
        Is(Later(), "", "not before bed");

        World();
        Carry(Small, Big);
        ItemMarks.Plugin.quests[Small] = "Quest";
        ItemMarks.Plugin.museum = new Dictionary<int, int> { { Big, 1 } };
        Player.Instance.Health = 60f;
        Is(Later(), "Your health is low, and there is nothing in your bag to eat for it", "not what a quest or the museum wants");
        Is(Later(), "", "told once");
        ((FoodItem)Player.Instance.Inventory.Items[1].item).Leftovers = true;
        ItemMarks.Plugin.quests.Clear();
        Is(Later(), "", "no leftovers");

        World();
        Carry(Small);
        Player.Instance.Health = 60f;
        Cutscene.Active = true;
        Is(Later(), "", "not in a cutscene");
        Cutscene.Active = false;
        Player.Instance.pause = true;
        Is(Later(), "", "nor in a menu");
        Player.Instance.pause = false;
        PlayerInput.AllowChangeActionBarItem = false;
        Is(Later(), "", "nor while eating by hand");

        World("[Eat]\nWhen health is below = 0\nWhen mana is below = 0\n");
        Carry(Small, Blue);
        Player.Instance.Health = 5f;
        Player.Instance.Mana = 5f;
        Is(Later(), "", "off");

        World();
        Carry(Small);
        Player.Instance.Health = 60f;
        Food.breaks = true;
        Later();
        Is(Later(), "Auto-Eat: eating by itself is off, the game changed", "a failure is told");
        Is(Count(Small), 2, "nothing is lost");
        Player.Instance.Inventory.RemoveItemAt(1, 1);
        Is(Count(Small), 1, "and eating by hand still takes one");
        return Done();
    }
}
