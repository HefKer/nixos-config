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
        // One being made counts as had.
        static HashSet<int> works = new HashSet<int>();
        static HashSet<string> stations = new HashSet<string>();
        static HashSet<int> asked = new HashSet<int>();
        static List<ToolRank> tools = new List<ToolRank>();
        // The best the player has for each place it is worn.
        static Dictionary<string, float> worn = new Dictionary<string, float>();

        internal static void Start()
        {
            Recipes.Read("recipes.txt");
            Farm.Read("chests.txt");
            Works.Start();
            Stock.Forget();
            crafts = Recipes.All.GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First());
            file = null;
        }

        // Counts anew what the player has. Call before asking about recipes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look()
        {
            Load();
            placed = Farm.Placed();
            works = Works.Items();
            stations = new HashSet<string>(Recipes.Stations.Where(s => Here(s.Key)).Select(s => s.Value));
            tools = Recipes.Tools.Where(t => Has(t.Key)).Select(t => t.Value).ToList();
            worn = Recipes.Gear.Where(g => Has(g.Key)).GroupBy(g => g.Value.Slot).ToDictionary(g => g.Key, g => g.Max(i => i.Value.Good));
            asked = new HashSet<int>(Player.Instance.QuestList.questLog.Values.Select(q => q.quest.questAsset).Where(q => q && q.itemRequirements != null)
                .SelectMany(q => q.itemRequirements).Where(r => r != null && r.items2 != null).SelectMany(r => r.items2).Select(i => i.id));
        }

        static bool Has(int id) { return works.Contains(id) || Here(id); }

        static bool Here(int id) { return placed.Contains(id) || Player.Instance.Inventory.GetAmount(id) > 0 || Stock.InChests(id).Count > 0; }

        internal static bool IsTracked(string recipe) { return Player.Instance.QuestList.questLog.ContainsKey(Tracked + recipe); }

        internal static bool Is(string recipe)
        {
            bool hand;
            if (IsTracked(recipe)) return false;
            return byHand.TryGetValue(recipe, out hand) ? hand : ByItself(recipe);
        }

        // Whether having one can hide it, or others.
        internal static bool HasRule(string recipe)
        {
            Craft craft;
            return crafts.TryGetValue(recipe, out craft) && (craft.Kind == "station" || craft.Kind == "tool" || craft.Kind == "gear" || craft.Kind == "furniture");
        }

        static bool ByItself(string recipe)
        {
            Craft craft;
            if (!crafts.TryGetValue(recipe, out craft) || asked.Contains(craft.Output)) return false;
            switch (craft.Kind)
            {
                case "station":
                    string name, making;
                    return Plugin.Stations.Value && (Recipes.Stations.TryGetValue(craft.Output, out name) ? stations.Contains(name) || works.Any(w => Recipes.Stations.TryGetValue(w, out making) && making == name) : Has(craft.Output));
                case "tool": return Plugin.Tools.Value && (Has(craft.Output) || Beaten(craft.Output) && !LeadsOn(craft.Output));
                case "gear": return Plugin.Gear.Value && (Has(craft.Output) || Beaten(craft.Output) && !LeadsOn(craft.Output));
                case "furniture": return Plugin.Furniture.Value && Has(craft.Output);
                default: return false;
            }
        }

        static bool Beaten(int tool)
        {
            Gear gear;
            float best;
            if (Recipes.Gear.TryGetValue(tool, out gear)) return worn.TryGetValue(gear.Slot, out best) && best > gear.Good;
            ToolRank rank;
            return Recipes.Tools.TryGetValue(tool, out rank) && rank.Beaten(tools);
        }

        // Something still worth making takes it, at a station the player has. A decoration only counts once the player is after it: a weapons rack takes a copper axe.
        static bool LeadsOn(int tool)
        {
            return Recipes.All.Any(c => c.Needs.Any(n => n.Key == tool) && (c.Kind != "furniture" || IsTracked(c.Name)) && !((c.Kind == "tool" || c.Kind == "gear") && (Has(c.Output) || Beaten(c.Output) || Recipes.Outdone(c.Output, Makeable, Has))) && Makeable(c));
        }

        static bool Makeable(Craft craft) { return craft.Stations.Any(s => stations.Contains(Recipes.Stations[s])) && craft.Unlocked; }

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
