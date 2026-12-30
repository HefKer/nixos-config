using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Furnace = 10690, Ore = 1100, Bar = 1200;
    static SplitCrafts.Plugin plugin;
    static CraftingTable[] tables;
    static Recipe recipe;

    static void World(int furnaces, int ore, string settings = "")
    {
        plugin = Launch<SplitCrafts.Plugin>(SplitCrafts.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        GameManager.Multiplayer = false;
        Settings.DaySpeedMultiplier = 2f;
        ChestManager.inventories.Clear();
        Player.Instance = new Player();
        Player.Instance.Inventory.held[Ore] = ore;
        Object.scene.Clear();
        tables = Enumerable.Range(0, furnaces).Select(i => new CraftingTable { id = Furnace }).ToArray();
        foreach (var table in tables) Object.scene.Add(table);
        recipe = new Recipe { output2 = new SerializedItemDataNamedAmount { id = Bar, amount = 1, name = "Copper Bar" } };
        recipe.input2.Add(new SerializedItemDataNamedAmount { id = Ore, amount = 3, name = "" });
    }

    static string Queues { get { return string.Join(",", tables.Select(t => t.Data.items.Count.ToString()).ToArray()); } }
    static int Left { get { return Player.Instance.Inventory.held[Ore]; } }
    static string Told { get { return string.Join("|", NotificationStack.Instance.shown.ToArray()); } }

    static void Sharing()
    {
        World(4, 100);
        Object.scene.Add(new CraftingTable { id = 10684 });
        tables[0].Craft(recipe, 20);
        Is(Queues, "5,5,5,5", "even");
        Is(Left, 40, "for the same price");
        Is(Told, "Split over 4 stations", "told");
        Is(tables[0].refreshes, 1, "the open window catches up");

        World(3, 100);
        tables[1].Craft(recipe, 1);
        Is(Queues, "0,1,0", "one alone is made where it was asked for");
        tables[1].Craft(recipe, 5);
        Is(Queues, "2,2,2", "a busy one gets less");
        tables[0].Craft(recipe, 2);
        Is(Queues, "3,3,2", "the one in use first");

        World(2, 100);
        tables[1].Craft(recipe, 1);
        tables[1].Ui.value = 0.9f;
        tables[0].Craft(recipe, 3);
        Is(Queues, "2,2", "one nearly done is nearly free");

        World(4, 5);
        tables[0].Craft(recipe, 2);
        Is(Queues + " " + Left, "0,0,0,0 5", "not enough for all, as in the game");
        World(1, 100);
        tables[0].Craft(recipe, 5);
        Is(Queues + Told, "5", "alone");
    }

    static void Limits()
    {
        World(3, 0);
        var chest = new Inventory();
        chest.held[Ore] = 60;
        ChestManager.inventories.Add(chest);
        tables[1].Nearby(false);
        tables[0].Craft(recipe, 20);
        Is(tables.Sum(t => t.Data.items.Count) + " " + tables[1].Data.items.Count, "20 0", "one that may not use chests leaves its share");
        World(3, 100);
        GameManager.Multiplayer = true;
        tables[0].Craft(recipe, 6);
        Is(Queues, "6,0,0", "off online");
        GameManager.Multiplayer = false;
        World(3, 100, "[Crafts]\nSplit over stations = false\n");
        tables[0].Craft(recipe, 6);
        Is(Queues, "6,0,0", "turned off");
        World(3, 100);
        tables[1].Data.items = null;
        tables[0].Craft(new SkillTomeRecipe { input2 = recipe.input2, output2 = recipe.output2 }, 2);
        Is(tables[0].Data.items.Count, 2, "a skill book's recipe is left alone");
    }

    static void Breaking()
    {
        World(3, 100);
        tables[1].breaksCrafting = true;
        tables[0].Craft(recipe, 6);
        Is(Queues + " " + Left, "0,0,0 100", "never the whole again once a share was sent");
        Call(plugin, "Update");
        Is(Told, "Split Crafts: splitting crafts is off, the game changed", "told");
        tables[0].Craft(recipe, 6);
        Is(Queues, "6,0,0", "then as in the game");
        World(2, 100);
        recipe.hoursToCraft = 0f;
        tables[0].Craft(recipe, 4);
        Is(Queues, "2,2", "one that takes no time");
    }

    static int Main()
    {
        Sharing();
        Limits();
        Breaking();
        return Done();
    }
}
