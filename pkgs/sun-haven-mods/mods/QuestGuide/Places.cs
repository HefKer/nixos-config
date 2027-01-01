using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace QuestGuide
{
    // Where something happens: with an NPC, at a spot in a scene, or somewhere in a scene.
    public class Spot
    {
        public string Npc, Scene, Hours, From;
        public float X, Y;
        public bool Exact;
        // An item that lies or hangs around there: which one is nearest shows only on the spot.
        public int Lies;
    }

    // places.txt, which make-places writes: the lines are "exit FROM TO X Y OUTX OUTY [LOCKS]", OUT being where one arrives, "- -" when the game doesn't say, "npc SCENE X Y NAME", "shop ITEM WHERE"
    // and "quest QUEST WHEN WHERE", WHERE being "npc NAME" or "at SCENE [X Y]".
    // The rest say where an item comes from: "shop ITEM@SEASON WHERE", "find|tree|break ITEM SCENE", "fish ITEM SCENE SEASONS",
    // "enemy ITEM SCENE NAME", "foe SCENE NAME" for the monsters quests want beaten, "beach ITEM", "mine ITEM FIRST LAST", "grow ITEM SEED DAYS SEASONS FARM", "craft ITEM IDxN,IDxN STATION",
    // "animal ITEM NAME", "hint ITEM TEXT" and "water SCENE X Y FISH,FISH FISH FISH FISH" with all that bites there by season, a season being 0 to 3 from spring.
    public class Places
    {
        static readonly List<Spot> nowhere = new List<Spot>();
        readonly Dictionary<string, List<Exit>> exits = new Dictionary<string, List<Exit>>();
        readonly Dictionary<string, List<Spot>> spots = new Dictionary<string, List<Spot>>();
        readonly Dictionary<string, List<string[]>> facts = new Dictionary<string, List<string[]>>();
        readonly Dictionary<string, List<string>> parts = new Dictionary<string, List<string>>();

        readonly List<string[]> waters = new List<string[]>();

        public List<string[]> Waters { get { return waters; } }

        public static Places Read(TextReader from)
        {
            var places = new Places();
            for (var line = from.ReadLine(); line != null; line = from.ReadLine())
                if (line != "" && line[0] != '#') places.Add(line.Split(' '));
            places.Pair();
            return places;
        }

        void Add(string[] f)
        {
            switch (f[0])
            {
                case "exit":
                    var lands = f[5] != "-";
                    To(exits, f[1]).Add(new Exit
                    {
                        To = f[2], X = Number(f[3]), Y = Number(f[4]), Lands = lands, OutX = lands ? Number(f[5]) : 0f, OutY = lands ? Number(f[6]) : 0f,
                        Locks = f.Length > 7 ? f[7].Split(',') : new string[0],
                    });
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
                    To(spots, f[0] + " " + f[1]).Add(new Spot { Scene = f[2], From = f.Length > 3 ? Rest(f, 3) : null, Lies = f[0] == "find" || f[0] == "tree" ? int.Parse(f[1]) : 0 });
                    break;
                case "foe":
                    To(spots, "foe " + Rest(f, 2)).Add(new Spot { Scene = f[1], From = Rest(f, 2) });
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
                case "water":
                    waters.Add(f);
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

        public List<Spot> Foe(string name) { return At("foe " + name); }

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

        // Every way on foot from a place, doors that `unlocked` refuses left out.
        public Trip Walk(string from, float x, float y, Func<string, bool> unlocked)
        {
            var trip = new Trip(from, x, y);
            var reached = new Dictionary<Exit, Arrival>();
            var todo = new List<Arrival> { trip.Start };
            while (todo.Count > 0)
            {
                var at = todo[0];
                foreach (var a in todo) if (a.Steps < at.Steps) at = a;
                todo.Remove(at);
                List<Exit> ways;
                if (!exits.TryGetValue(at.Scene, out ways)) continue;
                foreach (var way in ways)
                {
                    if (!Array.TrueForAll(way.Locks, l => unlocked(l))) continue;
                    var steps = at.Steps + at.To(way.X, way.Y) + Trip.Door;
                    Arrival known;
                    if (reached.TryGetValue(way, out known) && known.Steps <= steps) continue;
                    if (known != null) trip.Forget(known);
                    todo.Remove(known);
                    var next = new Arrival { Scene = way.To, X = way.OutX, Y = way.OutY, Exact = way.Lands, Steps = steps, First = at.First ?? way, Maps = at.Maps + 1 };
                    reached[way] = next;
                    trip.Add(next);
                    todo.Add(next);
                }
            }
            return trip;
        }

        // Where a door lets out is told by the one back, when the game doesn't say.
        void Pair()
        {
            foreach (var from in exits)
                foreach (var way in from.Value.Where(w => !w.Lands))
                {
                    var back = exits.ContainsKey(way.To) ? exits[way.To].Find(b => b.To == from.Key) : null;
                    if (back == null) continue;
                    way.OutX = back.X;
                    way.OutY = back.Y;
                    way.Lands = true;
                }
        }
    }

    public class Exit
    {
        public string To;
        public float X, Y, OutX, OutY;
        public string[] Locks;
        internal bool Lands;
    }

    // In a scene, after so many steps through so many maps. First is the door to take now, null where the player already is.
    public class Arrival
    {
        // The game's ground is tilted: a step north is this much longer than one east.
        internal const float Tilt = 1.4142135f;

        public string Scene;
        public float X, Y, Steps;
        public int Maps;
        public Exit First;
        internal bool Exact = true;

        internal float To(float x, float y)
        {
            if (!Exact) return Trip.Unknown;
            var up = (y - Y) / Tilt;
            return (float)Math.Sqrt((x - X) * (x - X) + up * up);
        }
    }

    public class Trip
    {
        // What a change of map is worth in steps, and a way across one when it isn't known.
        internal const float Door = 8f, Unknown = 30f;

        readonly Dictionary<string, List<Arrival>> scenes = new Dictionary<string, List<Arrival>>();
        internal readonly Arrival Start;

        internal Trip(string scene, float x, float y)
        {
            Start = new Arrival { Scene = scene, X = x, Y = y };
            Add(Start);
        }

        internal void Add(Arrival at)
        {
            List<Arrival> there;
            if (!scenes.TryGetValue(at.Scene, out there)) scenes[at.Scene] = there = new List<Arrival>();
            there.Add(at);
        }

        internal void Forget(Arrival at) { scenes[at.Scene].Remove(at); }

        public bool Reaches(string scene)
        {
            List<Arrival> there;
            return scenes.TryGetValue(scene, out there) && there.Count > 0;
        }

        public IEnumerable<string> Reached { get { return scenes.Where(s => s.Value.Count > 0).Select(s => s.Key); } }

        // The shortest way to it, null without one.
        public Arrival To(Spot spot, out float steps)
        {
            Arrival best = null;
            steps = float.MaxValue;
            if (!Reaches(spot.Scene)) return null;
            foreach (var at in scenes[spot.Scene])
            {
                var all = at.Steps + (spot.Exact ? at.To(spot.X, spot.Y) : Unknown);
                if (all >= steps) continue;
                best = at;
                steps = all;
            }
            return best;
        }
    }
}
