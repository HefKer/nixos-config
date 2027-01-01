using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Wish;
using static Testing;

static class Test
{
    static SkillPlan.Plugin plugin;
    static Skills skills;
    static SkillNode first, second, high, fish;

    static void World(bool keep = false, int level = 0)
    {
        var data = Path.Combine(Directory.GetCurrentDirectory(), "data");
        if (!keep && Directory.Exists(data)) Directory.Delete(data, true);
        Application.persistentDataPath = data;
        plugin = Launch<SkillPlan.Plugin>(SkillPlan.Plugin.Id);
        NotificationStack.Instance = new NotificationStack();
        Player.Instance = new Player();
        Tooltip.Instance = new Tooltip();
        GameSave.Instance = new GameSave { CurrentSave = new GameSaveData { fileName = "Fire Boah.save" }, CurrentWorld = new WorldData() };
        Skills.skillPointsUsed.Clear();
        Skills.levels.Clear();
        Skills.levels[ProfessionType.Mining] = level;
        Skills.levels[ProfessionType.Fishing] = 0;
        skills = new Skills { open = true };
        first = new SkillNode("Mining1a", "First", ProfessionType.Mining, 1, 3, "Text");
        second = new SkillNode("Mining1b", "Second", ProfessionType.Mining, 1, 1);
        high = new SkillNode("Mining2a", "High", ProfessionType.Mining, 2, 3);
        fish = new SkillNode("Fishing1a", "Fish", ProfessionType.Fishing, 1, 3);
        // The game leaves gaps in its trees.
        skills._professionNodeDictionary[ProfessionType.Mining] = new[] { first, second, null, high };
        skills._professionNodeDictionary[ProfessionType.Fishing] = new[] { fish };
        Frame();
    }

    static void Frame(int times = 1) { for (var i = 0; i < times; i++) Call(skills, "LateUpdate"); }
    static void Click(SkillNode node, PointerEventData.InputButton with = PointerEventData.InputButton.Left)
    {
        node.OnPointerDown(new PointerEventData { button = with });
        Frame();
    }
    static string Badge(SkillNode node)
    {
        var badge = node.transform.Find(SkillPlan.Plugin.BadgeName);
        return badge && badge.gameObject.activeSelf ? badge.GetComponent<TextMeshProUGUI>().text : "";
    }
    static string Badges { get { return string.Join("|", new[] { first, second, high, fish }.Select(Badge).ToArray()); } }
    static string Ranks { get { return string.Join("", new[] { first, second, high, fish }.Select(n => n.NodeAmount.ToString()).ToArray()); } }
    static string Said { get { return string.Join("|", NotificationStack.Instance.shown.ToArray()); } }
    static void LevelUp(ProfessionType what = ProfessionType.Mining)
    {
        skills.LevelUp(what);
        Frame(4);
    }

    static void Reserving()
    {
        World();
        Click(second);
        Click(first);
        Click(first);
        Click(fish);
        Is(Badges, "2,3|1||1", "in line, each tree its own");
        Is(Ranks, "0000", "nothing spent yet");
        Is(Tooltip.Instance.description.EndsWith("Reserved, in line: 1. Right click takes one back.</color>"), true, "and the tooltip says so");
        skills.open = false;
        var tooltips = second.tooltips;
        LevelUp();
        Is(Ranks + " " + Badges, "0100 1,2|||1", "a level up spends the first at once, with the window closed");
        Is(Said + " " + (second.tooltips - tooltips), "Skill point spent: Second 0", "told, with no tooltip in the way");
        LevelUp();
        LevelUp();
        LevelUp();
        Is(Ranks + " " + Said, "2100 Skill point spent: Second|Skill point spent: First 1/3|Skill point spent: First 2/3", "then the rest, and no more than reserved");
    }

    static void Changing()
    {
        World();
        for (var i = 0; i < 3; i++) Click(first);
        Is(Badges, "1,2,3|||", "every rank");
        Click(first, PointerEventData.InputButton.Right);
        Is(Badges, "1,2|||", "one back");
        Click(first);
        Click(first);
        Is(Badges, "|||", "past the last, none");
        World(false, 1);
        Click(first);
        Is(Ranks + Badges, "1000|||", "a point to spend is spent as ever");
        Click(first);
        Is(Badges, "1|||", "then reserved");
        Click(second, PointerEventData.InputButton.Right);
        Is(Badges, "1|2||", "a right click reserves too where none is");
    }

    static void Tiers()
    {
        World();
        Click(high);
        Click(first);
        LevelUp();
        Is(Ranks + " " + Badges, "1000 ||1|", "one whose tier is closed waits");
        for (var i = 0; i < 2; i++) { LevelUp(); Click(first); }
        LevelUp();
        Click(second);
        Is(Ranks, "3100", "others spent by hand");
        Skills.skillPointsUsed[ProfessionType.Mining] = 5;
        skills.open = false;
        Skills.levels[ProfessionType.Mining] = 6;
        Frame();
        Is(high.NodeAmount, 1, "until it opens");
    }

    static void Keeping()
    {
        World();
        Click(first);
        Click(first);
        LevelUp();
        Is(Ranks, "1000", "one of two spent");
        World(true);
        Is(Badges, "1,2|||", "a day given up has both back");
        World(true, 1);
        Frame(2);
        World(true);
        Is(first.NodeAmount + " " + Badges, "0 1,2|||", "until the save holds it");
        World(true, 2);
        Frame(4);
        Is(Ranks + Said, "2000Skill point spent: First 1/3|Skill point spent: First 2/3", "points from before are spent when the world loads");
        plugin = Launch<SkillPlan.Plugin>(SkillPlan.Plugin.Id);
        Frame();
        World(true);
        Is(Badges, "|||", "then it is forgotten");
    }

    static void Breaking()
    {
        World();
        Click(first);
        Tooltip.Instance = new Tooltip();
        GameSave.Instance.CurrentSave.fileName = null;
        GameSave.Instance.CurrentSave.characterData = null;
        Frame();
        Call(plugin, "Update");
        Is(Said, "Skill Plan: reserving skill points is off, the game changed", "told");
        Skills.levels[ProfessionType.Mining] = 1;
        first.OnPointerDown(new PointerEventData());
        Is(first.NodeAmount, 1, "the game's own click still works");
    }

    static int Main()
    {
        Reserving();
        Changing();
        Tiers();
        Keeping();
        Breaking();
        return Done();
    }
}
