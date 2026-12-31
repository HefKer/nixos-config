using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace TrackAnything
{
    // One tracked thing: what it takes, by item id, and where to go with it.
    public class Entry
    {
        public string Id, Title, About, Finish, Scene;
        public float X, Y;
        // The world progress that says it is done, empty for a recipe.
        public string Progress = "";
        // The season it is there in, -1 for all year.
        public int Season = -1;
        // Its card is among the tracked quests, not only in the log.
        public bool Followed = true;
        // Whom to go to in place of a spot, and the one thing left to do that no item says. Both empty for most.
        public string Npc = "", Step = "";
        public Dictionary<int, int> Needs = new Dictionary<int, int>();

        public bool IsRepair { get { return Title.StartsWith("Repair: ", System.StringComparison.Ordinal); } }

        public string Write()
        {
            var needs = string.Join(",", Needs.Select(n => n.Key + ":" + n.Value).ToArray());
            return string.Join("\t", new[] { Id, Title, About, Finish, Scene, Text(X), Text(Y), Progress, Season.ToString(), Followed ? "1" : "0", needs, Npc, Step }.Select(Clean).ToArray());
        }

        // Null for a line that can't be read.
        public static Entry Read(string line)
        {
            var f = line.Split('\t');
            float x, y;
            int season;
            if (f.Length != 11 && f.Length != 13 || f[0] == "" || !Number(f[5], out x) || !Number(f[6], out y) || !int.TryParse(f[8], out season)) return null;
            var entry = new Entry { Id = f[0], Title = f[1], About = f[2], Finish = f[3], Scene = f[4], X = x, Y = y, Progress = f[7], Season = season, Followed = f[9] == "1" };
            if (f.Length == 13)
            {
                entry.Npc = f[11];
                entry.Step = f[12];
            }
            foreach (var need in f[10].Split(','))
            {
                var n = need.Split(':');
                int item, amount;
                if (n.Length == 2 && int.TryParse(n[0], out item) && int.TryParse(n[1], out amount)) entry.Needs[item] = amount;
            }
            return entry;
        }

        public static string Clean(string text) { return (text ?? "").Replace('\t', ' ').Replace("\r", "").Replace('\n', ' '); }
        static string Text(float n) { return n.ToString("0.#", CultureInfo.InvariantCulture); }
        static bool Number(string s, out float n) { return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out n); }
    }

    // What one character tracks, a line each.
    public class Entries
    {
        public readonly string File;
        readonly List<Entry> all = new List<Entry>();

        public Entries(string file)
        {
            File = file;
            if (System.IO.File.Exists(file)) all.AddRange(System.IO.File.ReadAllLines(file).Select(Entry.Read).Where(e => e != null));
        }

        public List<Entry> All { get { return new List<Entry>(all); } }
        public Entry Find(string id) { return all.Find(e => e.Id == id); }

        public void Keep(Entry entry)
        {
            var at = all.FindIndex(e => e.Id == entry.Id);
            if (at < 0) all.Add(entry);
            else all[at] = entry;
            Save();
        }

        public void Forget(string id)
        {
            if (all.RemoveAll(e => e.Id == id) > 0) Save();
        }

        // Written aside first, so a crash midway keeps the old list.
        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File));
            System.IO.File.WriteAllLines(File + ".new", all.Select(e => e.Write()).ToArray());
            System.IO.File.Delete(File);
            System.IO.File.Move(File + ".new", File);
        }
    }
}
