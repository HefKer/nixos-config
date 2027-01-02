using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Shared;
using Wish;

namespace WhatToDo
{
    // What makes the farm bigger and better: the house, barns, animals, a mount, totems. The next step of each.
    static class Growth
    {
        const string Section = Tasks.Grow;
        const int Gold = 60000, Orbs = 60001, Tickets = 60002;
        // What places of their own take: a land whose building table stands is one the player has settled.
        const int ElvenTable = 10867, MonsterTable = 10866, StableKind = 10104, BoxMount = 283;
        const int MostBuildings = 4, FewBeds = 20, MostTotems = 2;

        // From the game's shop lists, as all below.
        class Seller { internal string Name, Scene; internal float X, Y; internal int Coin; }

        static readonly Seller Emmett = new Seller { Name = "Emmett", Scene = "townhall", X = 56.3f, Y = 50.4f, Coin = Gold };
        static readonly Seller Fonzo = new Seller { Name = "Fonzo", Scene = "nelvari6", X = 311f, Y = 173.5f, Coin = Orbs };
        static readonly Seller Ur = new Seller { Name = "Ur", Scene = "apartmentsewer", X = 179.3f, Y = 126.7f, Coin = Tickets };
        static readonly Seller Animals = new Seller { Name = "the animal shop", Scene = "kittyanimalfoodstoreinterior", X = 63f, Y = 72.9f, Coin = Gold };
        const string BlossomScene = "town10";
        const float BlossomX = 242.3f, BlossomY = 290.6f;
        const int BlossomMount = 800, BlossomTotem = 500;

        class Kind { internal int Id, Price, Size; internal string Progress = ""; }

        static readonly Kind[] town =
        {
            new Kind { Id = 13051, Price = 1200, Size = 1 }, new Kind { Id = 13050, Price = 2500, Size = 2 }, new Kind { Id = 13052, Price = 4000, Size = 2, Progress = "FarmAnimals1" },
            new Kind { Id = 13064, Price = 4000, Size = 2, Progress = "FarmAnimals2" }, new Kind { Id = 13065, Price = 10000, Size = 4, Progress = "SnaccoonMailC" },
        };
        static readonly Kind[] elven =
        {
            new Kind { Id = 13053, Price = 40, Size = 1 }, new Kind { Id = 13067, Price = 75, Size = 2 }, new Kind { Id = 13054, Price = 80, Size = 2 }, new Kind { Id = 13066, Price = 80, Size = 2 },
            new Kind { Id = 13069, Price = 80, Size = 1 }, new Kind { Id = 13070, Price = 80, Size = 1 }, new Kind { Id = 13055, Price = 100, Size = 2 }, new Kind { Id = 13068, Price = 100, Size = 1 },
        };
        static readonly Kind[] monster =
        {
            new Kind { Id = 13073, Price = 175, Size = 2 }, new Kind { Id = 13071, Price = 200, Size = 2 }, new Kind { Id = 13072, Price = 200, Size = 2 }, new Kind { Id = 13076, Price = 200, Size = 2 },
            new Kind { Id = 13063, Price = 250, Size = 2 }, new Kind { Id = 13074, Price = 300, Size = 1 }, new Kind { Id = 13075, Price = 400, Size = 2 }, new Kind { Id = 13077, Price = 400, Size = 2 },
        };

        static GameSave Save { get { return SingletonBehaviour<GameSave>.Instance; } }

        internal static void List(List<Task> all)
        {
            var placed = Shared.Farm.Placed();
            bool nelvari = placed.Contains(ElvenTable), withergate = placed.Contains(MonsterTable);
            var room = Room();
            if (!Save.GetProgressBoolWorld("Tier2House")) Build(all, 10101, "Make your house bigger", "The second of three sizes.", 11111, 10000, Emmett);
            else if (!Save.GetProgressBoolWorld("Tier3House")) Build(all, 10102, "Make your house bigger", "The last of three sizes.", 11112, 30000, Emmett);
            Barns(all, "Barn", "barn", new[] { 10103, 10061, 10062 }, new[] { 11113, 11114, 11115 }, new[] { 2000, 5000, 8000 }, Emmett);
            if (nelvari) Barns(all, "Nel'VariBarn", "elven barn", new[] { 10779, 10063, 10064 }, new[] { 11116, 11117, 11118 }, new[] { 100, 200, 400 }, Fonzo);
            if (withergate) Sewer(all);
            // The first of each, then more while animals have no room.
            More(all, 10849, "CoopsPlaced", "chicken coop", room);
            More(all, 10848, "SilosPlaced", "silo", room);
            if (nelvari) More(all, 10862, "GardensPlaced", "butterfly garden", room);
            Buy(all, "Buy farm animals", town, Animals, room);
            if (nelvari) Buy(all, "Buy animals from Nel'Vari", elven, Fonzo, room);
            if (withergate) Buy(all, "Buy animals from Withergate", monster, Ur, room);
            Mount(all, placed);
            Totem(all, placed);
        }

        // Made from a permit someone sells and from materials, then put down.
        static void Build(List<Task> all, int output, string title, string why, int permit = 0, int price = 0, Seller from = null)
        {
            if (Tasks.Owned(output) > 0)
            {
                all.Add(Tasks.Mine("put down " + output, Section, title, "You have the " + Tasks.ItemName(output) + ", use it on your farm. " + why, output));
                return;
            }
            var craft = Recipes.All.Find(c => c.Output == output && !c.Drains);
            if (craft == null || !craft.Unlocked) return;
            var lacks = permit != 0 && Tasks.Owned(permit) == 0;
            var task = Tasks.Crafting(Section, craft, 1, why).Value;
            task.Title = title;
            var rest = craft.Needs.Where(n => n.Key != permit).GroupBy(n => n.Key).ToDictionary(g => g.Key, g => g.Sum(craft.Takes));
            task.Detail = why + (lacks ? " The permit is " + Money(price, from.Coin) + " from " + from.Name + "." : "") + " " + Tasks.State(Tasks.Lacking(rest));
            if (lacks) Tasks.At(task, from.Scene, from.X, from.Y);
            all.Add(task);
        }

        static void Barns(List<Task> all, string progress, string name, int[] outputs, int[] permits, int[] prices, Seller from)
        {
            var sizes = Enumerable.Range(0, MostBuildings).Select(i => Save.GetProgressIntWorld(progress + i)).ToList();
            var built = sizes.Where(s => s > 0).ToList();
            var next = built.Count == 0 ? 0 : built.Min();
            if (next > 2)
            {
                if (built.Count >= MostBuildings) return;
                next = 0;
            }
            Build(all, outputs[next], next == 0 ? built.Count == 0 ? "Build " + (name[0] == 'e' ? "an " : "a ") + name : "Build another " + name : "Make your " + name + " bigger", "Room for 8 more animals.", permits[next], prices[next], from);
        }

        // Withergate's is there already, and opens with what Ur sells.
        static void Sewer(List<Task> all)
        {
            int[] items = { 18030, 18031, 18032 }, prices = { 400, 600, 1000 }, rooms = { 6, 8, 10 };
            var next = Enumerable.Range(0, 3).Where(i => !Save.GetProgressBoolWorld("WithergateBarnTier" + (i + 1))).Select(i => i + 1).FirstOrDefault() - 1;
            if (next < 0) return;
            var name = Tasks.ItemName(items[next]);
            all.Add(Tasks.Owned(items[next]) > 0
                ? Tasks.Mine("sewer " + next, Section, next == 0 ? "Open the Withergate barn" : "Make your Withergate barn bigger", "You have the " + name + ", use it there. Room for " + rooms[next] + " more animals.", items[next])
                : Tasks.At(Tasks.Mine("sewer " + next, Section, next == 0 ? "Open the Withergate barn" : "Make your Withergate barn bigger", "Room for " + rooms[next] + " more animals. " + name + ": " + Money(prices[next], Ur.Coin) + " from Ur.", items[next]), Ur.Scene, Ur.X, Ur.Y));
        }

        static void More(List<Task> all, int output, string progress, string name, int room)
        {
            const int little = 2;
            var there = Save.GetProgressIntWorld(progress);
            if (there >= MostBuildings || there > 0 && room >= little) return;
            Build(all, output, (there == 0 ? "Build a " : "Build another ") + name, "Room for 4 more animals.");
        }

        // As the game counts it on the farm.
        static int Room()
        {
            int[] barn = { 0, 8, 16, 24 };
            var room = 6 + GameSave.Farming.GetNodeAmount("Farming8d") * 4;
            foreach (var name in new[] { "Barn", "Nel'VariBarn" })
                for (var i = 0; i < MostBuildings; i++) room += barn[Math.Max(0, Math.Min(3, Save.GetProgressIntWorld(name + i)))];
            foreach (var name in new[] { "SilosPlaced", "CoopsPlaced", "GardensPlaced" }) room += 4 * Save.GetProgressIntWorld(name);
            for (var i = 1; i <= 3; i++) room += Save.GetProgressBoolWorld("WithergateBarnTier" + i) ? 4 + 2 * i : 0;
            return room - SingletonBehaviour<NPCManager>.Instance.animals.Where(a => !a.Key.temporary && a.Value).Sum(a => a.Value.animalCapacity);
        }

        static void Buy(List<Task> all, string title, Kind[] kinds, Seller from, int room)
        {
            var fits = kinds.Where(k => k.Size <= room && (k.Progress == "" || Save.GetProgressBoolCharacter(k.Progress))).ToList();
            if (fits.Count == 0) return;
            var has = new HashSet<int>(SingletonBehaviour<NPCManager>.Instance.animals.Keys.Select(a => (int)a.id));
            var fresh = fits.Where(k => !has.Contains(k.Id)).ToList();
            // Of other lands only what is new.
            if (fresh.Count == 0 && kinds != town) return;
            var names = string.Join(", ", (fresh.Count > 0 ? fresh : fits).Take(3).Select(k => Tasks.ItemName(k.Id) + " " + Money(k.Price, from.Coin)).ToArray());
            all.Add(Tasks.At(Tasks.Mine("animals " + from.Scene, Section, title, "Room for " + room + ", big ones take two. " + (fresh.Count > 0 ? "New: " : "") + names + ".", (fresh.Count > 0 ? fresh : fits)[0].Id), from.Scene, from.X, from.Y));
        }

        const int FirstWhistle = 221, LastWhistle = 399;
        static bool IsWhistle(int id) { return id >= FirstWhistle && id <= 231 || id >= 245 && id <= 300 || id >= 375 && id <= LastWhistle; }

        static void Mount(List<Task> all, HashSet<int> placed)
        {
            // One may stand in the stable.
            if (placed.Contains(StableKind) || Stock.All().Keys.Any(IsWhistle) || Enumerable.Range(FirstWhistle, LastWhistle - FirstWhistle + 1).Any(i => IsWhistle(i) && Supply.Bag.GetAmount(i) > 0)) return;
            var token = Token;
            var tokens = Tasks.Owned(token);
            var mount = new[] { 279, 281, 280, 282 }[(int)SingletonBehaviour<DayCycle>.Instance.Season];
            if (tokens >= BlossomMount)
            {
                all.Add(Tasks.At(Tasks.Mine("mount", Section, "Get a mount", "You have none yet. " + Tasks.ItemName(mount) + ": " + BlossomMount + " of your " + tokens + " " + Tasks.ItemName(token) + "s, from Blossom.", mount), BlossomScene, BlossomX, BlossomY));
                return;
            }
            Build(all, BoxMount, "Get a mount", "You have none yet. Or " + BlossomMount + " " + Tasks.ItemName(token) + "s from Blossom, you have " + tokens + ".");
        }

        // What Blossom takes this season.
        static int Token { get { return new[] { 18020, 18021, 18023, 18022 }[(int)SingletonBehaviour<DayCycle>.Instance.Season]; } }

        // The first of each kind, once there are crops for it to stand among.
        static void Totem(List<Task> all, HashSet<int> placed)
        {
            if (Beds() < FewBeds) return;
            var few = all.Count + MostTotems;
            foreach (var id in Totems.All.Where(t => !placed.Contains(t)))
            {
                if (all.Count >= few) return;
                var does = Totems.Does(id);
                if (does == null) continue;
                var title = "Put up a " + Tasks.ItemName(id);
                var why = char.ToUpperInvariant(does[0]) + does.Substring(1) + ".";
                // These two only Blossom has, each in its season.
                var season = SingletonBehaviour<DayCycle>.Instance.Season;
                if (Tasks.Owned(id) == 0 && (id == 10694 && season == Season.Summer || id == 10695 && season == Season.Fall))
                    all.Add(Tasks.At(Tasks.Mine("totem " + id, Section, title, why + " " + BlossomTotem + " " + Tasks.ItemName(Token) + "s from Blossom, you have " + Tasks.Owned(Token) + ".", id), BlossomScene, BlossomX, BlossomY));
                else Build(all, id, title, why);
            }
        }

        static int Beds()
        {
            var scenes = SceneSettingsManager.Instance.sceneDictionary;
            return Save.CurrentWorld.Decorations.Where(a => scenes.ContainsKey(a.Key) && scenes[a.Key] && Shared.Farm.Of(scenes[a.Key].sceneName) != null).Sum(a => a.Value.Values.Count(p => Recipes.Seeds.ContainsKey(p.id)));
        }

        static string Money(int amount, int coin) { return amount.ToString("N0", CultureInfo.InvariantCulture) + (coin == Gold ? " gold" : coin == Orbs ? " orbs" : " tickets"); }
    }
}
