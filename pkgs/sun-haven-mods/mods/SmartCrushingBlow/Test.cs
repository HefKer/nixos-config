using System.Linq;
using UnityEngine;
using Wish;
using static Testing;
using Object = UnityEngine.Object;

static class Test
{
    const int Stone = 2001, Ore = 1100;
    static SmartCrushingBlow.Plugin plugin;

    static void Mine(string settings = "", int rank = 18)
    {
        plugin = Launch<SmartCrushingBlow.Plugin>(SmartCrushingBlow.Plugin.Id, settings);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        Tooltip.Instance = new Tooltip();
        GameSave.Mining = new Profession();
        // Ranks past the game's three make the chance a certainty.
        GameSave.Mining.nodes["Mining8a"] = rank;
        PSS.Database.items.Clear();
        Object.scene.Clear();
        Skills.skillPointsUsed[ProfessionType.Mining] = 0;
    }

    static T Put<T>(float x, int holds = Stone) where T : Rock, new()
    {
        var rock = new T { center = new Vector3(x, 0f, 0f) };
        rock.Holds(new ItemData { id = holds });
        Object.scene.Add(rock);
        return rock;
    }
    static Rock Put(float x, int holds = Stone) { return Put<Rock>(x, holds); }

    static Forageable Pot(float x, ForageCollectType type, bool there = true)
    {
        var pot = new Forageable { center = new Vector3(x, 0f, 0f), collectionType = type }.Of(Ore, there);
        Object.scene.Add(pot);
        return pot;
    }

    static string Damaged(params Rock[] rocks) { return string.Join("", rocks.Select(r => r.Health < 4f ? "x" : "-").ToArray()); }

    static void Aiming()
    {
        Mine("[Crushing Blow]\nRocks = 3\n");
        var hit = Put(1f);
        hit.Has(99f);
        Rock near = Put(2f), mid = Put(8f), far = Put(20f), ore = Put(3f, Ore);
        new Pickaxe().Swing(hit);
        Is(Damaged(near, mid, far, ore), "-xxx", "ores first, then the farthest");
        Near(hit.Health, 89f, "the one hit takes the blow alone");
        Near(far.Health, 3f, "the game's own damage");

        Mine("[Crushing Blow]\nRocks = 1\n");
        hit = Put(1f);
        hit.Has(99f);
        near = Put(2f);
        near.Has(3.5f);
        far = Put(20f);
        new Pickaxe().Swing(hit);
        Is(near.Health + " " + far.Health, "2.5 4", "a cracked one is finished first");

        Mine("[Crushing Blow]\nRocks = 2\n");
        hit = Put(1f);
        hit.Has(99f);
        far = Put(20f);
        ore = Put(3f, Ore);
        var pot = Pot(4f, ForageCollectType.Breakable);
        var berry = Pot(5f, ForageCollectType.Pickup);
        var gone = Pot(6f, ForageCollectType.Breakable, false);
        new Pickaxe().Swing(hit);
        Is(Damaged(far, ore) + pot.broken + berry.broken + gone.broken, "-x100", "pots after ores, before stones; not what is picked, nor what is gone");
        new Pickaxe().Swing(hit);
        Is(Damaged(far) + pot.broken, "x1", "and only once");

        Mine();
        hit = Put(1f);
        hit.Has(99f);
        var hard = Put(2f, Ore);
        hard.Needs(3f);
        var quest = Put<QuestRock>(3f);
        new Pickaxe().Swing(hit);
        Is(Damaged(hard, quest), "--", "not what the pickaxe can't break, nor a quest's");
        Mine("", 1);
        hit = Put(1f);
        far = Put(20f);
        new Pickaxe().Swing(hit);
        Is(Damaged(far), "-", "by the game's own chance");
    }

    static void Falling()
    {
        Mine("[Crushing Blow]\nChoose the rocks = false\n");
        Rock hit = Put(1f), near = Put(2f), far = Put(20f);
        new Pickaxe().Swing(hit);
        Is(Damaged(near, far), "x-", "turned off");
        Mine();
        Player.Instance = null;
        hit = Put(1f);
        near = Put(2f);
        new Pickaxe().Swing(hit);
        Is(Damaged(near), "x", "the game's own when it breaks");
        Player.Instance = new Player();
        Call(plugin, "Update");
        Is(NotificationStack.Instance.shown[0], "Smart Crushing Blow: choosing the rocks is off, the game changed", "told");
    }

    static void Saying()
    {
        Mine();
        new SkillNode("Mining8a", "Crushing Blow", ProfessionType.Mining, 1, 3, "35% splash damage to nearby nodes").OnPointerDown(null);
        Is(Tooltip.Instance.description, "35% splash damage to 6 others: ores first, then pots and crates, then the farthest stones", "the skill says so");
        new SkillNode("Mining1a", "Other", ProfessionType.Mining, 1, 3, "nearby nodes").OnPointerDown(null);
        Is(Tooltip.Instance.description, "nearby nodes", "only that one");
    }

    static int Main()
    {
        Aiming();
        Falling();
        Saying();
        return Done();
    }
}
