// Compiled into each mod: how many of the mine's gates each lasting key still has to open.
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace Shared
{
    internal static class Gates
    {
        const int First = 1251, Last = 1256, Deepest = 4;

        static IEnumerable<string> Of(int key)
        {
            var from = (key - First) * 10 + 1;
            // The last floor of each mine has no way on.
            var count = key == Last ? Deepest : 10;
            var gates = Enumerable.Range(from, count).Select(f => f.ToString());
            // Every tenth floor leads into a treasure room with a gate of its own, but for the deepest.
            return key < Last - 1 ? gates.Concat(new[] { from + 9 + "A" }) : gates;
        }

        // "floors 41 to 50", null for what is no such key.
        internal static string Floors(int key)
        {
            if (key < First || key > Last) return null;
            return key == Last ? "Withergate floors 1 to " + Deepest : "floors " + ((key - First) * 10 + 1) + " to " + (key - First + 1) * 10;
        }

        // Rusty keys last a day: only a gate opened with its own key is open for good.
        internal static int Closed(int key)
        {
            return Floors(key) == null ? 0 : Of(key).Count(g => !SingletonBehaviour<GameSave>.Instance.GetProgressBoolWorld("minesUnlock" + g));
        }
    }
}
