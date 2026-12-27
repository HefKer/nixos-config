using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace QuestGuide
{
    // Where something happens: with an NPC, at a spot in a scene, or somewhere in a scene.
    public class Spot
    {
        public string Npc, Scene, Hours;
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
    public class Places
    {
        class Exit { public string To; public string[] Locks; }

        static readonly List<Spot> nowhere = new List<Spot>();
        readonly Dictionary<string, List<Exit>> exits = new Dictionary<string, List<Exit>>();
        readonly Dictionary<string, List<Spot>> spots = new Dictionary<string, List<Spot>>();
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

        public List<Spot> Item(string quest, int item)
        {
            var own = At(quest + " item:" + item);
            return own.Count > 0 ? own : At("shop " + item);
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
