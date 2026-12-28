using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace QuestGuide
{
    // Where something happens: with an NPC, at a spot in a scene, or somewhere in a scene.
    public class Spot
    {
        public string Npc, Scene, Hours, From;
        public float X, Y;
        public bool Exact;
    }

    public class Hop
    {
        public int Count;
        public string First;
    }

    // places.txt, which make-places writes: the lines are "exit FROM TO [LOCKS]", "npc SCENE X Y NAME", "shop ITEM WHERE"
    // and "quest QUEST WHEN WHERE", WHERE being "npc NAME" or "at SCENE [X Y]".
    // The rest say where an item comes from: "shop ITEM@SEASON WHERE", "find|tree|break ITEM SCENE", "fish ITEM SCENE SEASONS",
    // "enemy ITEM SCENE NAME", "beach ITEM", "mine ITEM FIRST LAST", "grow ITEM SEED DAYS SEASONS FARM", "craft ITEM IDxN,IDxN STATION",
    // "animal ITEM NAME" and "hint ITEM TEXT", a season being 0 to 3 from spring.
    public class Places
    {
        class Exit { public string To; public string[] Locks; }

        static readonly List<Spot> nowhere = new List<Spot>();
        readonly Dictionary<string, List<Exit>> exits = new Dictionary<string, List<Exit>>();
        readonly Dictionary<string, List<Spot>> spots = new Dictionary<string, List<Spot>>();
        readonly Dictionary<string, List<string[]>> facts = new Dictionary<string, List<string[]>>();
        readonly Dictionary<string, List<string>> parts = new Dictionary<string, List<string>>();

        public static Places Read(TextReader from)
        {
            var places = new Places();
            for (var line = from.ReadLine(); line != null; line = from.ReadLine())
                if (line != "" && line[0] != '#') places.Add(line.Split(' '));
            return places;
        }

        void Add(string[] f)
        {
            switch (f[0])
            {
                case "exit":
                    To(exits, f[1]).Add(new Exit { To = f[2], Locks = f.Length > 3 ? f[3].Split(',') : new string[0] });
                    break;
                case "npc":
                    To(spots, "npc " + Rest(f, 4)).Add(new Spot { Scene = f[1], X = Number(f[2]), Y = Number(f[3]), Exact = true });
                    break;
                case "shop":
                    To(spots, "shop " + f[1]).Add(Where(f, 2));
                    break;
                case "find":
                case "tree":
                case "break":
                case "enemy":
                    To(spots, f[0] + " " + f[1]).Add(new Spot { Scene = f[2], From = f.Length > 3 ? Rest(f, 3) : null });
                    break;
                case "fish":
                case "beach":
                case "mine":
                case "grow":
                case "craft":
                case "animal":
                case "hint":
                    To(facts, f[0] + " " + f[1]).Add(f);
                    break;
                case "quest":
                    var spot = Where(f, 3);
                    var when = f[2];
                    if (when.StartsWith("meet:"))
                    {
                        spot.Hours = when.Substring(5);
                        when = "meet";
                    }
                    // "step:TOTAL!PART": one of several places that count towards a total, until its own part is done.
                    var cut = when.IndexOf('!');
                    if (cut > 0)
                    {
                        To(parts, f[1] + " " + when.Substring(0, cut)).Add(when.Substring(cut + 1));
                        when = "step:" + when.Substring(cut + 1);
                    }
                    To(spots, f[1] + " " + when).Add(spot);
                    break;
                default:
                    throw new InvalidDataException("places.txt: " + string.Join(" ", f));
            }
        }

        static Spot Where(string[] f, int i)
        {
            if (f[i] == "npc") return new Spot { Npc = Rest(f, i + 1) };
            var exact = f.Length > i + 2;
            return new Spot { Scene = f[i + 1], Exact = exact, X = exact ? Number(f[i + 2]) : 0f, Y = exact ? Number(f[i + 3]) : 0f };
        }

        static string Rest(string[] f, int from) { return string.Join(" ", f, from, f.Length - from); }
        static float Number(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        static List<T> To<T>(Dictionary<string, List<T>> all, string key)
        {
            List<T> list;
            if (!all.TryGetValue(key, out list)) all[key] = list = new List<T>();
            return list;
        }

        List<Spot> At(string key)
        {
            List<Spot> list;
            return spots.TryGetValue(key, out list) ? list : nowhere;
        }

        // Only for NPCs that stay in one scene: the game places the others.
        public List<Spot> Npc(string name) { return At("npc " + name); }
        public List<Spot> End(string quest) { return At(quest + " end"); }
        public List<Spot> Meet(string quest) { return At(quest + " meet"); }

        public List<Spot> Item(string quest, int item) { return At(quest + " item:" + item); }
        // Kind is a line's first word.
        public List<Spot> Source(string kind, int item) { return At(kind + " " + item); }

        public List<Spot> Shop(int item, int season)
        {
            var all = new List<Spot>(At("shop " + item));
            all.AddRange(At("shop " + item + "@" + season));
            return all;
        }

        // The line's words, kind and item included.
        public List<string[]> Facts(string kind, int item)
        {
            List<string[]> list;
            return facts.TryGetValue(kind + " " + item, out list) ? list : new List<string[]>();
        }

        public List<Spot> Step(string quest, string step, Func<string, bool> done)
        {
            var list = new List<Spot>(At(quest + " step:" + step));
            List<string> several;
            if (parts.TryGetValue(quest + " step:" + step, out several))
                foreach (var part in several)
                    if (!done(part)) list.AddRange(At(quest + " step:" + part));
            return list;
        }

        // Every scene that can be walked to, with how many exits away it is and the first scene on the way.
        public Dictionary<string, Hop> Walk(string from, Func<string, bool> unlocked)
        {
            var reached = new Dictionary<string, Hop> { { from, new Hop() } };
            var todo = new Queue<string>();
            todo.Enqueue(from);
            while (todo.Count > 0)
            {
                var scene = todo.Dequeue();
                List<Exit> ways;
                if (!exits.TryGetValue(scene, out ways)) continue;
                foreach (var way in ways)
                {
                    if (reached.ContainsKey(way.To) || !Array.TrueForAll(way.Locks, l => unlocked(l))) continue;
                    reached[way.To] = new Hop { Count = reached[scene].Count + 1, First = reached[scene].First ?? way.To };
                    todo.Enqueue(way.To);
                }
            }
            return reached;
        }
    }
}
