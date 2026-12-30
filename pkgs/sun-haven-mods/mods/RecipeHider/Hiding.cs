using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Shared;
using Wish;

namespace RecipeHider
{
    // Which recipes stay out of the way: what the player hid, and what they have no use for a second one of.
    static class Hiding
    {
        // Track Anything's quests: a recipe's is named after it.
        const string Tracked = "TrackAnything recipe ";

        static Dictionary<string, Craft> crafts;
        static string file;
        // By recipe, true to hide and false to show whatever the rules say.
        static Dictionary<string, bool> byHand = new Dictionary<string, bool>();
        // Placed on any farm, by name for stations: an old and a new anvil make the same things.
        static HashSet<int> placed = new HashSet<int>();
        static HashSet<string> stations = new HashSet<string>();
        static HashSet<int> asked = new HashSet<int>();
        static List<ToolRank> tools = new List<ToolRank>();

        internal static void Start()
        {
            Recipes.Read("recipes.txt");
            Farm.Read("chests.txt");
            Stock.Forget();
            crafts = Recipes.All.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First());
            file = null;
        }

        // Counts anew what the player has. Call before asking about recipes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look()
        {
            Load();
            placed = new HashSet<int>();
            var scenes = SceneSettingsManager.Instance.sceneDictionary;
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                SceneSettings scene;
                // Towns and mines have furniture of their own.
                if (scenes.TryGetValue(area.Key, out scene) && scene && Farm.Of(scene.sceneName) != null) placed.UnionWith(area.Value.Values.Select(p => p.id));
            }
            stations = new HashSet<string>(Recipes.Stations.Where(s => Has(s.Key)).Select(s => s.Value));
            tools = Recipes.Tools.Where(t => Has(t.Key)).Select(t => t.Value).ToList();
            asked = new HashSet<int>(Player.Instance.QuestList.questLog.Values.Select(q => q.quest.questAsset).Where(q => q && q.itemRequirements != null)
                .SelectMany(q => q.itemRequirements).Where(r => r != null && r.items2 != null).SelectMany(r => r.items2).Select(i => i.id));
        }

        static bool Has(int id) { return placed.Contains(id) || Player.Instance.Inventory.GetAmount(id) > 0 || Stock.InChests(id).Count > 0; }

        internal static bool IsTracked(string recipe) { return Player.Instance.QuestList.questLog.ContainsKey(Tracked + recipe); }

        internal static bool Is(string recipe)
        {
            bool hand;
            if (IsTracked(recipe)) return false;
            return byHand.TryGetValue(recipe, out hand) ? hand : ByItself(recipe);
        }

        static bool ByItself(string recipe)
        {
            Craft craft;
            if (!crafts.TryGetValue(recipe, out craft) || asked.Contains(craft.Output)) return false;
            switch (craft.Kind)
            {
                case "station":
                    string name;
                    return Plugin.Stations.Value && (Recipes.Stations.TryGetValue(craft.Output, out name) ? stations.Contains(name) : Has(craft.Output));
                case "tool": return Plugin.Tools.Value && (Has(craft.Output) || Beaten(craft.Output) && !LeadsOn(craft.Output));
                case "furniture": return Plugin.Furniture.Value && Has(craft.Output);
                default: return false;
            }
        }

        static bool Beaten(int tool)
        {
            ToolRank rank;
            // Types 1 and 2 are pickaxes with a use of their own.
            return Recipes.Tools.TryGetValue(tool, out rank) && rank.Type != 1 && rank.Type != 2
                && tools.Any(t => t.Class == rank.Class && t.Type != 1 && t.Type != 2 && t.Type >= rank.Type && t.Power >= rank.Power && t.Breaking >= rank.Breaking);
        }

        // Something still worth making takes it, at a station the player has.
        static bool LeadsOn(int tool)
        {
            return Recipes.All.Any(c => c.Needs.Any(n => n.Key == tool) && !(c.Kind == "tool" && (Has(c.Output) || Beaten(c.Output))) && c.Stations.Any(s => stations.Contains(Recipes.Stations[s])) && c.Unlocked);
        }

        internal static void Set(string recipe, bool hide)
        {
            Load();
            // What the rules say anyway isn't written down, so it follows what the player has.
            if (ByItself(recipe) == hide) byHand.Remove(recipe);
            else byHand[recipe] = hide;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            // Whole and beside the old one first, so a crash leaves one of the two.
            File.WriteAllLines(file + ".new", byHand.OrderBy(h => h.Key, StringComparer.Ordinal).Select(h => h.Key + "\t" + (h.Value ? "hide" : "show")).ToArray());
            if (File.Exists(file)) File.Delete(file);
            File.Move(file + ".new", file);
        }

        static void Load()
        {
            var now = Parts.Beside("RecipeHider");
            if (now == file) return;
            byHand = new Dictionary<string, bool>();
            var from = File.Exists(now) ? now : now + ".new";
            foreach (var f in (File.Exists(from) ? File.ReadAllLines(from) : new string[0]).Select(l => l.Split('\t')))
                if (f.Length == 2 && (f[1] == "hide" || f[1] == "show")) byHand[f[0]] = f[1] == "hide";
            file = now;
        }
    }
}
