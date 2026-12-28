using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GiftNotes
{
    // What one character found out: a line per gift, "gift Lynn 3010 4", and per hint read, "read Lynn.Examinable03".
    public class Notes
    {
        public const int Loves = 4, Likes = 3, Fine = 1, Dislikes = -1;

        readonly string file;
        readonly Dictionary<string, Dictionary<int, int>> gifts = new Dictionary<string, Dictionary<int, int>>();
        readonly List<string> read = new List<string>();

        public Notes(string file)
        {
            this.file = file;
            if (!File.Exists(file)) return;
            foreach (var line in File.ReadAllLines(file))
            {
                var f = line.Split(' ');
                int item, taste;
                if (f.Length == 4 && f[0] == "gift" && int.TryParse(f[2], out item) && int.TryParse(f[3], out taste)) Of(f[1])[item] = taste;
                else if (f.Length == 2 && f[0] == "read" && !read.Contains(f[1])) read.Add(f[1]);
            }
        }

        Dictionary<int, int> Of(string npc)
        {
            Dictionary<int, int> known;
            return gifts.TryGetValue(npc, out known) ? known : gifts[npc] = new Dictionary<int, int>();
        }

        public void Gave(string npc, int item, int taste)
        {
            if (taste != Loves && taste != Likes && taste != Dislikes) taste = Fine;
            int known;
            if (Of(npc).TryGetValue(item, out known) && known == taste) return;
            Of(npc)[item] = taste;
            Write("gift " + npc + " " + item + " " + taste);
        }

        public void Read(string hint)
        {
            if (hint.Contains(" ") || read.Contains(hint)) return;
            read.Add(hint);
            Write("read " + hint);
        }

        void Write(string line)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.AppendAllText(file, line + "\n");
        }

        public IEnumerable<int> Given(string npc, int taste) { return Of(npc).Where(g => g.Value == taste).Select(g => g.Key); }
        public IEnumerable<string> Hints(string npc) { return read.Where(r => r.StartsWith(npc + ".")); }
    }
}
