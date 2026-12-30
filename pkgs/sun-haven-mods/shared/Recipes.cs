// Compiled into each mod: every recipe and what kind of thing it makes, by make-recipes.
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
        // Items and money, not the mana or health some cost.
        internal List<KeyValuePair<int, int>> Needs;
        internal List<string> Tokens;
        internal List<int> Stations;
        internal int Type;
        internal bool IsFood;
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
    }

    internal static class Recipes
    {
        internal static List<Craft> All = new List<Craft>();
        internal static Dictionary<int, string> Stations = new Dictionary<int, string>();
        internal static Dictionary<int, ToolRank> Tools = new Dictionary<int, ToolRank>();
        // Goods that may be sold without asking: stackable, worth something, and no tool, gear, seed, furniture or key.
        internal static HashSet<int> Loose = new HashSet<int>();

        internal static void Read(string resource)
        {
            All = new List<Craft>();
            Stations = new Dictionary<int, string>();
            Tools = new Dictionary<int, ToolRank>();
            using (var file = new StreamReader(typeof(Recipes).Assembly.GetManifestResourceStream(resource)))
                for (var line = file.ReadLine(); line != null; line = file.ReadLine()) Read(line.Split('\t'));
        }

        static void Read(string[] f)
        {
            if (f[0] == "station") Stations[Number(f[1])] = f[2];
            else if (f[0] == "tool") Tools[Number(f[1])] = new ToolRank { Class = f[2], Power = float.Parse(f[3], CultureInfo.InvariantCulture), Breaking = Number(f[4]), Type = Number(f[5]) };
            else if (f[0] == "loose") Loose = new HashSet<int>(List(f[1]).Select(Number));
            else if (f[0] == "recipe")
                All.Add(new Craft
                {
                    Name = f[1], Output = Number(f[2]), Amount = Number(f[3]), Kind = f[4],
                    Needs = List(f[5]).Select(n => n.Split(':')).Where(n => char.IsDigit(n[0][0])).Select(n => new KeyValuePair<int, int>(Number(n[0]), Number(n[1]))).ToList(),
                    Tokens = List(f[6]).ToList(), Stations = List(f[7]).Select(Number).ToList(), Type = f[8][0] - '0', IsFood = f[8].EndsWith("f"),
                });
        }

        static IEnumerable<string> List(string words) { return words.Split(',').Where(w => w != ""); }
        static int Number(string word) { return int.Parse(word, CultureInfo.InvariantCulture); }
    }
}
