using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using Wish;

namespace ChestTerminal
{
    // Into the museum's displays from afar. The last slot of each stays for the player, who gets the reward by filling it there.
    static class Museum
    {
        class Gap
        {
            internal DecorationPositionData Place;
            internal string Progress;
            internal int Slot, Item, Count, Held;
        }

        // By display: its id, a slot, the item it takes and how many, from Item Marks.
        static Func<List<KeyValuePair<string, int[]>>> slots;
        static bool lookedForOthers;

        internal static void Start()
        {
            slots = null;
            lookedForOthers = false;
        }

        static ChestData Open(DecorationPositionData place)
        {
            ChestData data = null;
            return Decoration.DeserializeMeta(place.meta, ref data) && data.items != null ? data : null;
        }

        static int Held(ChestData data, int[] slot)
        {
            InventoryItemData held;
            return data.items.TryGetValue((short)slot[1], out held) && Farm.Full(held) && held.Item.ID() == slot[2] ? held.Amount : 0;
        }

        // Null while the displays are unknown: not counted yet, or a museum never entered.
        static List<List<Gap>> Displays()
        {
            if (!lookedForOthers) slots = Others.Find<Func<List<KeyValuePair<string, int[]>>>>("ItemMarks.Plugin", "MuseumSlots");
            lookedForOthers = true;
            var all = slots == null ? null : slots();
            if (all == null) return null;
            var displays = all.GroupBy(s => s.Value[0]).ToDictionary(g => g.Key, g => g.ToList());
            var gaps = new List<List<Gap>>();
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                // Around the player they are live.
                if (area.Key == ScenePortalManager.ActiveSceneIndex) continue;
                foreach (var place in area.Value.Values)
                {
                    List<KeyValuePair<string, int[]>> takes;
                    if (!displays.TryGetValue(place.id, out takes)) continue;
                    var data = Open(place);
                    if (data == null || SingletonBehaviour<GameSave>.Instance.GetProgressBoolWorld(takes[0].Key)) continue;
                    gaps.Add(takes.Select(t => new Gap { Place = place, Progress = t.Key, Slot = t.Value[1], Item = t.Value[2], Count = t.Value[3], Held = Held(data, t.Value) }).ToList());
                }
            }
            return gaps.Count == 0 ? null : gaps;
        }

        // What can be given now, a slot only when it can be filled whole. `last` are the open slots of the displays then left with one.
        static List<Gap> Fits(List<List<Gap>> displays, ICollection<int> skip, out List<Gap> last)
        {
            var have = new Dictionary<int, int>();
            var fits = new List<Gap>();
            last = new List<Gap>();
            foreach (var display in displays)
            {
                var open = display.Where(g => g.Held < g.Count).ToList();
                foreach (var gap in open.ToList())
                {
                    if (open.Count < 2) break;
                    int left;
                    if (!have.TryGetValue(gap.Item, out left)) left = Moves.ToGive(gap.Item);
                    if (!skip.Contains(gap.Item) && left >= gap.Count - gap.Held)
                    {
                        left -= gap.Count - gap.Held;
                        fits.Add(gap);
                        open.Remove(gap);
                    }
                    have[gap.Item] = left;
                }
                if (open.Count == 1) last.Add(open[0]);
            }
            return fits;
        }

        // By item, null while the museum is unknown.
        internal static Dictionary<int, int> Offer(out int last)
        {
            Moves.Forget();
            last = 0;
            var displays = Displays();
            if (displays == null) return null;
            List<Gap> lasts;
            var fits = Fits(displays, new int[0], out lasts).GroupBy(g => g.Item).ToDictionary(g => g.Key, g => g.Sum(i => i.Count - i.Held));
            last = lasts.Count;
            return fits;
        }

        // The last items of displays into the bag, as far as there are enough. False while the museum is unknown.
        internal static bool Fetch(Chest terminal, Moved moved)
        {
            Moves.Forget();
            var displays = Displays();
            if (displays == null) return false;
            List<Gap> last;
            // What Donate would give is not for these.
            var given = Fits(displays, new int[0], out last).GroupBy(g => g.Item).ToDictionary(g => g.Key, g => g.Sum(i => i.Count - i.Held));
            foreach (var item in last.GroupBy(g => g.Item).ToList())
            {
                int spent;
                given.TryGetValue(item.Key, out spent);
                int left = Moves.ToGive(item.Key) - spent, bring = 0;
                foreach (var needs in item.Select(g => g.Count - g.Held).OrderBy(n => n).TakeWhile(n => bring + n <= left).ToList()) bring += needs;
                Moves.Pack(terminal, item.Key, bring, moved);
            }
            Moves.Forget();
            return true;
        }

        internal static void Donate(Chest terminal, ICollection<int> skip, Moved moved)
        {
            Moves.Forget();
            var displays = Displays();
            if (displays == null) return;
            List<Gap> last;
            foreach (var gap in Fits(displays, skip, out last))
            {
                var needs = gap.Count - gap.Held;
                if (Moves.Give(terminal, gap.Item, needs, item => Fill(gap, item))) Moved.Count(moved.Donated, gap.Item, needs);
            }
            moved.Last = last.Count;
            foreach (var display in displays) Count(display);
            Moves.Forget();
        }

        static void Fill(Gap gap, Item item)
        {
            var data = Open(gap.Place);
            if (data == null) throw new InvalidOperationException("a museum display can't be read");
            var items = new Dictionary<short, InventoryItemData>(data.items);
            items[(short)gap.Slot] = new InventoryItemData { Item = item.DeepCloneItem(), Amount = gap.Count };
            Farm.Write(gap.Place, data, items);
            gap.Held = gap.Count;
        }

        // The curator's rewards go by this number, which the game counts only at the display.
        static void Count(List<Gap> display)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            var key = display[0].Progress + "complete";
            var full = display.Count(g => g.Held >= g.Count);
            if (full > save.GetProgressIntWorld(key)) save.SetProgressIntWorld(key, full);
        }
    }
}
