using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Food = 13201, Tag = 13202, Egg = 5;
    static AnimalCare.Plugin plugin;
    static List<Animal> barn;

    static void Start(string settings = "", int held = 0)
    {
        plugin = Launch<AnimalCare.Plugin>(AnimalCare.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        Prefabs.Instance = new Prefabs();
        GameManager.Multiplayer = false;
        GameSave.Instance = new GameSave { CurrentWorld = new WorldData(), CurrentSave = new GameSaveData() };
        SceneSettingsManager.Instance = new SceneSettingsManager();
        ScenePortalManager.ActiveSceneName = "Tier1Barn0";
        ScenePortalManager.ActiveSceneIndex = 3;
        NPCManager.Instance = new NPCManager();
        ChestManager.associatedChests.Clear();
        Object.scene.Clear();
        Pickup.ground.Clear();
        ItemInfoDatabase.Instance = new ItemInfoDatabase();
        ItemInfoDatabase.Instance.allItemSellInfos[Food] = new ItemSellInfo { name = "Animal Food", stackSize = 100 };
        ItemInfoDatabase.Instance.allItemSellInfos[Tag] = new ItemSellInfo { name = "Name Tag", stackSize = 100 };
        Player.Instance.Inventory.SetSlots(Slot(held, held == 0 ? 0 : 5), Slot(0, 0));
        barn = new List<Animal>();
    }

    static SlotItemData Slot(int id, int amount) { return new SlotItemData { item = new NormalItem(id), id = id, amount = amount, slot = new Slot() }; }

    static Animal Hen(byte hunger, float x = 2f, bool petted = false)
    {
        var hen = new Animal { product = Egg, Scene = "Tier1Barn0" };
        hen.transform.position = new Vector3(x, 1f, 0f);
        hen.animalItem.animalData.hunger = hunger;
        hen.animalItem.animalData.hasPetted = hen.animalItem.animalData.droppedItem = petted;
        NPCManager.Instance.animals[hen.animalItem.animalData] = hen;
        barn.Add(hen);
        return hen;
    }

    static Chest Trough(int amount)
    {
        var chest = new Chest { sellingInventory = new Inventory() };
        chest.sellingInventory.SetSlots(Slot(Food, amount));
        ChestManager.associatedChests[chest.sellingInventory] = chest;
        Object.scene.Add(chest);
        return chest;
    }

    static string Did() { return string.Join(" ", barn.Select(a => a.fed + "/" + a.petted).ToArray()); }
    static int Left(Inventory slots) { return slots.Items.Where(s => s.id == Food).Sum(s => s.amount); }
    static string Told()
    {
        Call(plugin, "Update");
        return string.Join("|", NotificationStack.Instance.shown.ToArray());
    }

    static void Everyone()
    {
        Start();
        var trough = Trough(10);
        Hen(1);
        Hen(1, 9f);
        Hen(2, 5f);
        Hen(1, 5f, true);
        Hen(1, 40f);
        Hen(1).Scene = "2PlayerFarm";
        Hen(1).animalItem.animalData.temporary = true;
        barn[0].Interact(0);
        Is(Did(), "1/1 1/1 0/1 1/0 0/0 0/0 0/0", "all around are fed and petted once, not the ones far off or elsewhere");
        Is(Left(trough.sellingInventory), 7, "one food each, from the chest");
        Is(trough.saves > 0, true, "which is saved");
        Is(Told(), "Fed 3, petted 2", "told");
        Is(Pickup.ground.Count, 3, "each gives once");
        Is(Pickup.ground.Skip(1).All(g => g == "5x1@0,0"), true, "at the player's feet");
        barn[0].Interact(0);
        Is(Did(), "1/2 1/1 0/1 1/0 0/0 0/0 0/0", "a second press is the game's own");
        Is(Told(), "Fed 3, petted 2", "without a word");
    }

    static void InHand()
    {
        Start("", Food);
        Hen(1);
        Hen(1);
        barn[0].Interact(0);
        Is(Did() + " " + Left(Player.Instance.Inventory), "1/1 1/1 3", "food in hand: the game takes one, the bag gives the rest");

        Start("", Tag);
        Hen(1);
        barn[0].Interact(0);
        Is(Did(), "0/0", "a name tag only renames");
        Start();
        Hen(1);
        barn[0].Interact(1);
        Is(Did(), "0/0", "picking up is only that");
    }

    static void NoFood()
    {
        Start();
        Trough(1);
        Hen(1);
        Hen(0);
        Hen(1);
        barn[0].Interact(0);
        Is(barn.Sum(a => a.fed), 1, "as far as the food goes");
        Is(Told(), "Fed 1, petted 2. 2 still hungry: no Animal Food left", "and how many go without");
    }

    static void Off()
    {
        Start("[Animals]\nCare for all nearby = false\n");
        Trough(5);
        Hen(1);
        Hen(1);
        barn[0].Interact(0);
        Is(Did(), "0/1 0/0", "switched off");
        Start("[Animals]\nFeed from chests = false\n");
        var trough = Trough(5);
        Hen(1);
        Hen(1);
        barn[0].Interact(0);
        Is(Did() + Left(trough.sellingInventory), "0/1 0/15", "only petting");
    }

    static void Breaking()
    {
        Start();
        var trough = Trough(5);
        Hen(1, 2f, true);
        Hen(1, 2f, true).breaks = true;
        barn[0].Interact(0);
        Is(Left(trough.sellingInventory) + Left(Player.Instance.Inventory), 4, "the food it didn't eat is back");
        Told();
        Is(Told().Contains("Animal Care: feeding from chests is off, the game changed"), true, "told");
        Player.Instance.Inventory.RemoveItemAt(0, 1);
        Is(Left(Player.Instance.Inventory), 0, "the game removes items again");
    }

    static int Main()
    {
        Everyone();
        InHand();
        NoFood();
        Off();
        Breaking();
        return Done();
    }
}
