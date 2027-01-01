// Compiled into each mod: every recipe and what kind of thing it makes, by make-recipes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using Wish;

namespace Shared
{
    internal class Craft
    {
        internal string Name, Kind;
        internal int Output, Amount;
        // Game hours for one, without the player's skills.
        internal float Hours;
        // Items and money, not the mana or health some cost.
        internal List<KeyValuePair<int, int>> Needs;
        internal List<string> Tokens;
        internal List<int> Stations;
        internal int Type;
        internal bool IsFood;
        // Costs mana or health too.
        internal bool Drains { get { return Drain != null; } }
        internal Dictionary<string, int> Drain;

        // "30 mana", empty for none.
        internal string Cost { get { return Drain == null ? "" : string.Join(", ", Drain.Select(d => Takes(new KeyValuePair<int, int>(0, d.Value)) + " " + d.Key).ToArray()); } }

        static Recipe game;

        // How many of one of its needs the player's skills leave.
        internal int Takes(KeyValuePair<int, int> need)
        {
            if (!game) game = ScriptableObject.CreateInstance<Recipe>();
            game.recipeType = (RecipeType)Type;
            return game.ModifiedAmount(need.Value, need.Key, Output, IsFood);
        }

        // As the game's own window decides what to list.
        internal bool Unlocked
        {
            get
            {
                var save = SingletonBehaviour<GameSave>.Instance;
                foreach (var token in Tokens)
                {
                    var name = token.Substring(1);
                    if (!(token[0] == 'c' ? save.GetProgressBoolCharacter(name) : token[0] == 'w' ? save.GetProgressBoolWorld(name) : Player.Instance.QuestList.QuestComplete(name))) return false;
                }
                return true;
            }
        }
    }

    internal class ToolRank
    {
        internal string Class;
        internal float Power;
        internal int Breaking, Type;

        // By one of these. Types 1 and 2 are pickaxes with a use of their own.
        internal bool Beaten(IEnumerable<ToolRank> tools)
        {
            return Type != 1 && Type != 2 && tools.Any(t => t.Class == Class && t.Type != 1 && t.Type != 2 && t.Type >= Type && t.Power >= Power && t.Breaking >= Breaking);
        }
    }

    // Where it is worn, and how good it is against others there.
    internal struct Gear { internal string Slot; internal float Good; }

    internal struct Restores { internal int Health, Mana; }

    // What a seed grows into, how many a plant gives on average, and after how many days it gives again, 0 for once.
    internal class Seed
    {
        internal int Crop, Regrow;
        internal float Yield;
    }

    internal static class Recipes
    {
        internal static List<Craft> All = new List<Craft>();
        internal static Dictionary<int, string> Stations = new Dictionary<int, string>();
        // Whether a better tool than this one can be made just as well, from what the player has: no copper axe is worth enchanting next to an adamant one.
        internal static bool Outdone(int tool, System.Func<Craft, bool> can, System.Func<int, bool> has)
        {
            ToolRank rank;
            return Tools.TryGetValue(tool, out rank) && All.Any(c => c.Output != tool && Tools.ContainsKey(c.Output) && rank.Beaten(new[] { Tools[c.Output] }) && !Tools[c.Output].Beaten(new[] { rank })
                && c.Needs.Any(n => Tools.ContainsKey(n.Key)) && c.Needs.All(n => !Tools.ContainsKey(n.Key) || has(n.Key)) && can(c));
        }

        internal static Dictionary<int, ToolRank> Tools = new Dictionary<int, ToolRank>();
        internal static Dictionary<int, Gear> Gear = new Dictionary<int, Gear>();
        // Goods that may be sold without asking: stackable, worth something, and no tool, gear, seed, furniture or key.
        internal static HashSet<int> Loose = new HashSet<int>();

        // The words for a storage chest that fit an item.
        internal static Dictionary<int, List<string>> Kinds = new Dictionary<int, List<string>>();
        internal static Dictionary<int, Restores> Foods = new Dictionary<int, Restores>();
        // Bee boxes, nets and other furniture that waits to be emptied, stations aside.
        internal static HashSet<int> Machines = new HashSet<int>();
        internal static Dictionary<int, Seed> Seeds = new Dictionary<int, Seed>();
        // Fish that bite in one season only.
        internal static Dictionary<int, Season> Seasonal = new Dictionary<int, Season>();
        static HashSet<int> bonus = new HashSet<int>();

        // Of one food: after the first bite's lasting bonus the second gives 70% of it, the next three 40% each, from the sixth on 15% and less.
        internal const int Worthwhile = 5;

        static int Eaten(int id)
        {
            int bites;
            return SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.FoodStats.TryGetValue(id, out bites) ? bites : 0;
        }

        // A food whose first bite still gives a lasting bonus.
        internal static bool Uneaten(int id) { return bonus.Contains(id) && Eaten(id) == 0; }

        // How many more of a food are worth eating for theirs.
        internal static int Bites(int id) { return bonus.Contains(id) ? Math.Max(0, Worthwhile - Eaten(id)) : 0; }

        internal static void Read(string resource)
        {
            Kinds = new Dictionary<int, List<string>>();
            All = new List<Craft>();
            Stations = new Dictionary<int, string>();
            Tools = new Dictionary<int, ToolRank>();
            Gear = new Dictionary<int, Gear>();
            Seeds = new Dictionary<int, Seed>();
            using (var file = new StreamReader(typeof(Recipes).Assembly.GetManifestResourceStream(resource)))
                for (var line = file.ReadLine(); line != null; line = file.ReadLine()) Read(line.Split('\t'));
        }

        static void Read(string[] f)
        {
            if (f[0] == "station") Stations[Number(f[1])] = f[2];
            else if (f[0] == "tool") Tools[Number(f[1])] = new ToolRank { Class = f[2], Power = float.Parse(f[3], CultureInfo.InvariantCulture), Breaking = Number(f[4]), Type = Number(f[5]) };
            else if (f[0] == "gear") foreach (var one in List(f[2]).Select(n => n.Split(':'))) Gear[Number(one[0])] = new Gear { Slot = f[1], Good = float.Parse(one[1], CultureInfo.InvariantCulture) };
            else if (f[0] == "loose") Loose = new HashSet<int>(List(f[1]).Select(Number));
            else if (f[0] == "machine") Machines = new HashSet<int>(List(f[1]).Select(Number));
            else if (f[0] == "seed") Seeds[Number(f[1])] = new Seed { Crop = Number(f[2]), Yield = float.Parse(f[3], CultureInfo.InvariantCulture), Regrow = Number(f[4]) };
            else if (f[0] == "fish") Seasonal = List(f[1]).Select(n => n.Split(':')).ToDictionary(n => Number(n[0]), n => (Season)Number(n[1]));
            else if (f[0] == "bonus") bonus = new HashSet<int>(List(f[1]).Select(Number));
            else if (f[0] == "food") Foods = List(f[1]).Select(n => n.Split(':')).ToDictionary(n => Number(n[0]), n => new Restores { Health = Number(n[1]), Mana = Number(n[2]) });
            else if (f[0] == "kind")
                foreach (var id in List(f[2]).Select(Number))
                {
                    List<string> kinds;
                    if (!Kinds.TryGetValue(id, out kinds)) Kinds[id] = kinds = new List<string>();
                    kinds.Add(f[1]);
                }
            else if (f[0] == "recipe")
                All.Add(new Craft
                {
                    Name = f[1], Output = Number(f[2]), Amount = Number(f[3]), Kind = f[4], Hours = float.Parse(f[9], CultureInfo.InvariantCulture),
                    Needs = List(f[5]).Select(n => n.Split(':')).Where(n => char.IsDigit(n[0][0])).Select(n => new KeyValuePair<int, int>(Number(n[0]), Number(n[1]))).ToList(),
                    Tokens = List(f[6]).ToList(), Stations = List(f[7]).Select(Number).ToList(), Type = f[8][0] - '0', IsFood = f[8].EndsWith("f"), Drain = List(f[5]).All(n => char.IsDigit(n[0])) ? null : List(f[5]).Where(n => !char.IsDigit(n[0])).Select(n => n.Split(':')).ToDictionary(n => n[0], n => Number(n[1])),
                });
        }

        static IEnumerable<string> List(string words) { return words.Split(',').Where(w => w != ""); }
        static int Number(string word) { return int.Parse(word, CultureInfo.InvariantCulture); }
    }
}
