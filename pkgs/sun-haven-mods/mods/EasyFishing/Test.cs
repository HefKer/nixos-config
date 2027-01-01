using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;
using static Testing;

// Stands in for the other mod, found by name.
namespace FarmRounds
{
    public static class Plugin
    {
        public static HashSet<int> needed = new HashSet<int>();
        public static bool breaks;
        public static string FishNeed(int fish)
        {
            if (breaks) throw new InvalidOperationException("need");
            return needed.Contains(fish) ? "museum" : null;
        }
    }
}

static class Test
{
    const int Common = 1, Rare = 2, Other = 3;
    static EasyFishing.Plugin plugin;
    static FishingRod rod;
    static FishSpawner spot;

    static FishData Kind(int id) { return FishSpawnManager.Instance.known["Fish" + id]; }

    static void World(string settings = "")
    {
        plugin = Launch<EasyFishing.Plugin>(EasyFishing.Plugin.Id, settings);
        UnityEngine.Object.scene.Clear();
        NotificationStack.Instance = new NotificationStack();
        DialogueController.Instance = new DialogueController();
        DayCycle.Instance = new DayCycle();
        DayCycle.Instance.Time = new DateTime(1, 2, 1, 12, 0, 0);
        GameManager.Multiplayer = GameManager.SceneTransitioning = UIHandler.InventoryOpen = false;
        PlayerInput.east = PlayerInput.north = 0f;
        FishSpawnManager.Instance = new FishSpawnManager();
        FishSpawnManager.CanSpawnFish = true;
        foreach (var id in new[] { Common, Rare, Other }) FishSpawnManager.Instance.known["Fish" + id] = new FishData { id = id, name = "Fish" + id };
        FarmRounds.Plugin.needed.Clear();
        FarmRounds.Plugin.breaks = false;
        rod = new FishingRod();
        Player.Instance = new Player { UseItem = rod };
        Player.Instance.Inventory.SetSlots(Enumerable.Range(0, 3).Select(i => new SlotItemData(new NormalItem(0), 0, i, new Slot())).ToArray());
        UseItem.mouse = new Vector2(1f, 0f);
        spot = new FishSpawner { fish = new RandomFishArray { drops = new[] { new FishLoot { fish = Kind(Common), dropChance = 1f }, new FishLoot { fish = Kind(Rare), dropChance = 0.01f } } } };
        spot.transform.position = new Vector3(20f, 0f, 1f);
        UnityEngine.Object.scene.Add(spot);
    }

    static Fish Swims(int id, float x)
    {
        var fish = new Fish { fishData = Kind(id) };
        fish.transform.position = new Vector3(x, 0f, 1f);
        UnityEngine.Object.scene.Add(fish);
        return fish;
    }

    static void Pass(float seconds = 0f)
    {
        Time.unscaledTime += seconds;
        Call(plugin, "Update");
    }

    static void Cast(float power = 0.7f)
    {
        rod.Cast(power);
        Pass();
        rod.Lands(new Vector3(5f, 0f, 1f));
        Pass();
    }

    // From the bite to the bag.
    static void Comes()
    {
        Pass(1.1f);
        Pass(0.5f);
        Pass();
        rod.Pulled();
        Pass();
        rod.Arrives();
    }

    static string Said { get { return string.Join("|", NotificationStack.Instance.shown.ToArray()); } }
    static string Caught { get { return string.Join(" ", rod.caught.ToArray()); } }

    static void Catching()
    {
        World();
        Cast();
        Is(rod.TargetFish != null, true, "one comes where there was none");
        Near(rod.TargetFish.transform.position.x, 6.5f, "beside the bobber, on the water's side");
        Is(rod.Float.bites, 0, "not at once");
        Pass(1.1f);
        Is(rod.Float.bites, 1, "bites soon");
        rod.Float.MiniGameInProgress = true;
        Pass(0.5f);
        Is(rod.Reeling + " " + rod.Float.MiniGameInProgress, "True False", "pulled in, even if a click began the minigame");
        Pass();
        rod.Pulled();
        Is(Caught, "1!", "a perfect catch");
        Pass(1f);
        Is(rod.casts, 1, "waits until it is in the bag");
        rod.Arrives();
        Is(DialogueController.Instance.shown, null, "no message to click away");
        DialogueController.Instance.PushDialogue(new DialogueNode(), () => { });
        Is(DialogueController.Instance.shown != null, true, "other people still talk");
        Pass(1f);
        Is(rod.Starting, false, "and are listened to");
        DialogueController.Instance.shown = null;

        UseItem.mouse = new Vector2(-1f, 0f);
        Pass();
        Is(rod.Starting, true, "the rod goes up again");
        Pass(0.1f);
        Is(rod.casts, 1, "held for a moment");
        Pass(0.5f);
        Is(rod.casts, 2, "and out");
        rod.Lands(new Vector3(5f, 0f, 1f));
        Near(rod.Thrown.x, 1f, "where it went before, wherever the mouse is");
        Near(rod.Hard, 0.7f, "as far");
        Pass();
        Comes();
        Is(Caught, "1! 1!", "the next one");
        Is(Said, "", "nothing to say");
    }

    static void Needed()
    {
        World();
        FarmRounds.Plugin.needed.Add(Rare);
        FarmRounds.Plugin.needed.Add(Other);
        var near = Swims(Common, 5f);
        rod.Cast(0.7f);
        rod.Lands(new Vector3(5f, 0f, 1f));
        near.Nears(rod.Float);
        Pass();
        Is(rod.TargetFish.fishData.id + " " + near.fled, "2 1", "a needed one before the one already there");
        Comes();
        Is(Caught, "2!", "however rare, and only what lives in this water");
        FarmRounds.Plugin.needed.Remove(Rare);
        Pass();
        Pass(0.5f);
        rod.Lands(new Vector3(5f, 0f, 1f));
        Pass();
        Is(ReferenceEquals(rod.TargetFish, near), true, "then what swims there");
        Is(Said, "Nothing you still need bites here now", "said once");

        World();
        FarmRounds.Plugin.needed.Add(Rare);
        var far = Swims(Rare, 15f);
        Cast();
        Is(ReferenceEquals(rod.TargetFish, far), true, "one from afar");
        Near(far.transform.position.x, 6.5f, "comes over");
        World();
        FarmRounds.Plugin.needed.Add(Rare);
        far = Swims(Rare, 6f);
        far.Scene = "Elsewhere";
        Cast();
        Is(rod.TargetFish != null && !ReferenceEquals(rod.TargetFish, far), true, "not one of another area");
        World("[Fish]\nNeeded ones first = false\n");
        FarmRounds.Plugin.needed.Add(Rare);
        Cast();
        Is(rod.TargetFish.fishData.id, Common, "switched off");
        World();
        FarmRounds.Plugin.breaks = true;
        Cast();
        Comes();
        Is(Caught, "1!", "fishes on without knowing what is needed");
        Pass();
        Is(Said, "Easy Fishing: needed fish first is off, the game changed", "told");
    }

    static void Stopping()
    {
        World();
        Cast();
        rod.CancelLine();
        Pass();
        Pass(2f);
        Is(rod.casts + " " + rod.Starting, "1 False", "a click takes the line in for good");
        Cast();
        Comes();
        PlayerInput.north = 1f;
        Pass(1f);
        PlayerInput.north = 0f;
        Pass(1f);
        Is(rod.casts + " " + rod.Starting, "2 False", "walking off after a catch");
        Cast();
        PlayerInput.east = 1f;
        Pass();
        Is(rod.cancels, 2, "or with the line out");
        PlayerInput.east = 0f;
        Pass(2f);
        Is(rod.casts, 3, "stays in");
        Cast();
        Comes();
        foreach (var slot in Player.Instance.Inventory.Items) { slot.item = new NormalItem(9); slot.amount = 1; }
        Pass();
        Pass(1f);
        Is(rod.casts + Said, "4No more fishing: your bag is full", "a full bag");

        World();
        Cast();
        Comes();
        DayCycle.Instance.Time = new DateTime(1, 2, 1, 23, 5, 0);
        Pass();
        Pass(1f);
        Is(rod.casts + Said, "1No more fishing: it is late", "the end of the day");
        World();
        Cast();
        Comes();
        Player.Instance.UseItem = new Pickaxe();
        Pass();
        Player.Instance.UseItem = rod;
        Pass(1f);
        Is(rod.casts + " " + rod.Starting, "1 False", "another tool");
        Player.Instance = null;
        Pass();
    }

    static void Switches()
    {
        World("[Fish]\nCome to the bobber = false\n[Line]\nCast again = false\n");
        Cast();
        Is(rod.TargetFish, null, "only what swims by");
        Swims(Common, 5f).Nears(rod.Float);
        Pass();
        Comes();
        Pass(2f);
        Is(Caught + rod.casts + rod.Starting, "1!1False", "caught, and no more");
        World("[Line]\nCatch by itself = false\n");
        Cast();
        Pass(9f);
        Is(rod.Float.bites + " " + rod.Reeling, "0 False", "the game's own bite and minigame");
        rod.TargetFish = null;
        Pass(4f);
        Is(rod.TargetFish != null, true, "one that got away comes back");
        World();
        GameManager.Multiplayer = true;
        Cast();
        Is(rod.TargetFish, null, "not online");
        World();
        FishSpawnManager.CanSpawnFish = false;
        Cast();
        Is(rod.TargetFish, null, "nor in a story");
        World();
        spot.transform.position = new Vector3(90f, 0f, 0f);
        Cast();
        Is(rod.TargetFish, null, "nor in water without any");
    }

    static void Breaking()
    {
        World();
        var fish = Swims(Common, 90f);
        FishSpawnManager.Instance = null;
        Cast();
        Pass();
        Is(Said, "Easy Fishing: fish coming to the bobber is off, the game changed", "told once");
        fish.Nears(rod.Float);
        Pass();
        Comes();
        Is(Caught, "1!", "the rest goes on");
    }

    static int Main()
    {
        Catching();
        Needed();
        Stopping();
        Switches();
        Breaking();
        return Done();
    }
}
