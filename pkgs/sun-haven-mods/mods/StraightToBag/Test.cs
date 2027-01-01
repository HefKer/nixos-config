using UnityEngine;
using Wish;
using static Testing;

static class Test
{
    const int Ore = 1100, Log = 2002, Apple = 3100, Orb = 60001;
    static StraightToBag.Plugin plugin;

    static void World(string settings = "")
    {
        plugin = Launch<StraightToBag.Plugin>(StraightToBag.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        GameSave.Orbs = 0;
        PSS.Database.items.Clear();
        foreach (var id in new[] { Ore, Log, Apple, Orb }) PSS.Database.items[id] = new ItemData { id = id };
        PSS.Database.silent.Clear();
        Pickup.ground.Clear();
        Time.time += 100f;
    }

    static int Has(int id) { return Player.Instance.Inventory.GetAmount(id); }
    static string Ground { get { return string.Join("|", Pickup.ground.ToArray()); } }
    static T At<T>(T what, float x) where T : Decoration
    {
        what.center = new Vector3(x, 2f, 0f);
        return what;
    }

    static T Rocky<T>(float x) where T : Rock, new()
    {
        var rock = At(new T(), x);
        rock.Holds(new ItemData { id = Ore });
        return rock;
    }

    static T Woody<T>(float x) where T : Wood, new()
    {
        var wood = At(new T(), x);
        wood.Holds(new ItemData { id = Log });
        return wood;
    }

    static void Breaking()
    {
        World();
        Rocky<Rock>(1f).Die();
        Is(Has(Ore) + Ground, "1", "a rock");
        Rocky<QuestRock>(2f).Die();
        Rocky<ProgressRock>(3f).Die();
        Is(Has(Ore) + Ground, "3", "a quest's too");
        Woody<Wood>(4f).Die();
        Woody<QuestWood>(5f).Die();
        Is(Has(Log) + Ground, "2", "logs");
        At(new Forageable().Of(Ore, true), 6f).Break();
        Is(Has(Ore) + Ground, "5", "what is broken to gather it");
        At(new ForageTree { fruitItem = new ItemData { id = Apple } }, 7f).Shake(true);
        Is(Has(Apple) + Ground, "1", "fruit");
        var rich = Rocky<Rock>(8f);
        rich.bonus = Orb;
        rich.Die();
        Time.time += 0.4f;
        rich.late();
        Is(GameSave.Orbs + Ground, "1", "what follows a moment later, and orbs as orbs");
    }

    static void Felling()
    {
        World();
        var tree = At(new Wish.Tree { silk = Apple, bonus = Orb }, 10f);
        tree.Die(1f, default(Vector3));
        Is(Has(Apple) + Ground, "1", "what hangs on it");
        Time.time += 5f;
        tree.falling();
        Is(Has(Log) + Ground, "1", "a tree, once it has fallen");
        tree.late();
        Is(GameSave.Orbs + Ground, "1", "and what follows");
    }

    static void Else()
    {
        World();
        Pickup.Spawn(1f, 2f, 0f, Ore);
        Is(Has(Ore) + Ground, "01100x1@1,2", "anything else drops as ever");
        World();
        Player.Instance.Inventory.full = true;
        var rock = Rocky<Rock>(1f);
        rock.bonus = Orb;
        rock.Die();
        Is(Has(Ore) + Ground, "01100x1", "no space");
        rock.late();
        Is(GameSave.Orbs, 1, "orbs need none");
        Player.Instance.Inventory.full = false;
        Time.time += 3f;
        Pickup.ground.Clear();
        Pickup.Spawn(1f, 2f, 0f, Ore);
        Is(Ground, "1100x1@1,2", "long after, the spot is like any other");
        World("[Drops]\nStraight to the bag = false\n");
        Rocky<Rock>(1f).Die();
        Is(Has(Ore) + Ground, "01100x1@1,2", "turned off");
        World();
        Player.Instance.Inventory = null;
        Rocky<Rock>(1f).Die();
        Is(Ground, "1100x1", "nothing is lost when it breaks");
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown[0], "Straight To Bag: drops going straight to the bag is off, the game changed", "told");
    }

    static int Main()
    {
        Breaking();
        Felling();
        Else();
        return Done();
    }
}
