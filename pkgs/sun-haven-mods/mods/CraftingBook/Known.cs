using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Shared;
using UnityEngine;
using Wish;

namespace CraftingBook
{
    // Where the player can make something, best first.
    enum Reach { Here, Placed, Held, Seen, Unmade }

    class Station
    {
        internal string Name;
        internal Reach Reach;
        internal CraftingTable Table;
        internal Farm Farm;
        internal string Scene;
        internal float X, Y;
    }

    // What the player can know about: unlocked recipes of stations they have, have used, or could make. The rest would be a spoiler.
    static class Known
    {
        // An old and a new anvil are one station here.
        static Dictionary<string, Station> stations = new Dictionary<string, Station>();
        static HashSet<int> seen = new HashSet<int>();
        static Dictionary<int, int> held = new Dictionary<int, int>();
        static string file;
        static CraftingTable like;
        static Action recount;

        internal static List<Craft> Crafts = new List<Craft>();

        internal static void Start()
        {
            Recipes.Read("recipes.txt");
            Farm.Read("chests.txt");
            Stock.Forget();
            stations = new Dictionary<string, Station>();
            Crafts = new List<Craft>();
            file = null;
            like = null;
            recount = null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look()
        {
            Load();
            Stock.Forget();
            if (recount != null) recount();
            held = like ? Reached(like) : Stock.All();
            Benches.Look();
            stations = new Dictionary<string, Station>();
            var player = Player.Instance.transform.position;
            foreach (var table in UnityEngine.Object.FindObjectsOfType<CraftingTable>().Where(t => Recipes.Stations.ContainsKey(t.id)).OrderBy(t => Vector2.Distance(t.transform.position, player)))
                Add(table.id, new Station { Reach = Reach.Here, Table = table });
            var scenes = SceneSettingsManager.Instance.sceneDictionary;
            var here = Farm.Of(ScenePortalManager.ActiveSceneName);
            var placed = new List<KeyValuePair<int, Station>>();
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                SceneSettings scene;
                // Around the player they are live, and listed above.
                if (area.Key == ScenePortalManager.ActiveSceneIndex || !scenes.TryGetValue(area.Key, out scene) || !scene) continue;
                var farm = Farm.Of(scene.sceneName);
                if (farm == null) continue;
                foreach (var place in area.Value.Values.Where(p => Recipes.Stations.ContainsKey(p.id)))
                    // The ground is a grid of sixths, tilted away from the camera.
                    placed.Add(new KeyValuePair<int, Station>(place.id, new Station { Reach = Reach.Placed, Farm = farm, Scene = scene.sceneName, X = place.x / 6f, Y = place.y / 6f * 1.4142135f }));
            }
            foreach (var one in placed.OrderBy(p => p.Value.Farm == here ? 0 : 1)) Add(one.Key, one.Value);
            foreach (var id in Recipes.Stations.Keys.Where(i => Have(i) > 0)) Add(id, new Station { Reach = Reach.Held });
            foreach (var id in seen) Add(id, new Station { Reach = Reach.Seen });
            Crafts = new List<Craft>();
            var left = Recipes.All.Where(c => c.Unlocked).ToList();
            // A station that can be made opens its own recipes, and so on.
            for (;;)
            {
                var more = left.Where(c => At(c) != null).ToList();
                if (more.Count == 0) break;
                Crafts.AddRange(more);
                left = left.Except(more).ToList();
                foreach (var craft in more.Where(c => c.Kind == "station")) Add(craft.Output, new Station { Reach = Reach.Unmade });
            }
        }

        // What a station could take: the chests around the player, and with Craft From Any Farm those of the farms switched on.
        static Dictionary<int, int> Reached(CraftingTable table)
        {
            var bag = Player.Instance.Inventory;
            return table.allInventories.Where(i => i && !ReferenceEquals(i, bag) && i.Items != null).SelectMany(i => i.Items.Take(i.maxSlots)).Where(s => s.id > 0 && s.amount > 0)
                .GroupBy(s => s.id).ToDictionary(g => g.Key, g => g.Sum(s => s.amount));
        }

        // Any table, to ask which chests count.
        internal static void Ask(CraftingTable table)
        {
            like = table;
            recount = Others.Find<Action>("CraftFromAnyFarm.Plugin", "Refresh");
        }

        static void Add(int id, Station station)
        {
            string name;
            if (!Recipes.Stations.TryGetValue(id, out name) || stations.ContainsKey(name)) return;
            station.Name = name;
            stations[name] = station;
        }

        // The best station for it, null when none is known.
        internal static Station At(Craft craft)
        {
            Station best = null;
            foreach (var id in craft.Stations)
            {
                Station one;
                if (stations.TryGetValue(Recipes.Stations[id], out one) && (best == null || one.Reach < best.Reach)) best = one;
            }
            return best;
        }

        internal static int Have(int id)
        {
            if (id == 60000) return GameSave.Coins;
            if (id == 60001) return GameSave.Orbs;
            if (id == 60002) return GameSave.Tickets;
            int inChests;
            held.TryGetValue(id, out inChests);
            return Player.Instance.Inventory.GetAmount(id) + inChests;
        }

        internal static int Lacks(Craft craft) { return craft.Needs.Count(n => Have(n.Key) < craft.Takes(n)); }

        // One that stands in a town is known from the first time it was opened.
        internal static void Opened(int id)
        {
            Load();
            if (!Recipes.Stations.ContainsKey(id) || !seen.Add(id)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            // Whole and beside the old one first, so a crash leaves one of the two.
            File.WriteAllLines(file + ".new", seen.OrderBy(i => i).Select(i => i.ToString()).ToArray());
            if (File.Exists(file)) File.Delete(file);
            File.Move(file + ".new", file);
        }

        static void Load()
        {
            var now = Parts.Beside("CraftingBook");
            if (now == file) return;
            var from = File.Exists(now) ? now : now + ".new";
            seen = new HashSet<int>();
            int id;
            foreach (var line in File.Exists(from) ? File.ReadAllLines(from) : new string[0])
                if (int.TryParse(line, out id)) seen.Add(id);
            file = now;
        }

        internal static string Name(int id)
        {
            ItemSellInfo item;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item) ? LocalizeText.TranslateText(item.keyName, item.name) : "";
        }
    }
}
