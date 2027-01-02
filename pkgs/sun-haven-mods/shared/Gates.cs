// Compiled into each mod: how many lasting keys are still of use, for the mine's gates, the world's locked chests and the mines of Nel'Vari.
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace Shared
{
    internal static class Gates
    {
        internal const int First = 1251, Last = 1256;
        const int Deepest = 4;
        // Adamant to sunite: each trip into the mines of Nel'Vari takes one. So many to have at hand.
        const int FirstTrip = 1253, LastTrip = 1255, Trips = 3;

        // By key from copper to sunite, the game's numbers of the chests it opens, each once. None takes a glorite key.
        static readonly int[][] chests = { new[] { 12 }, new[] { 6, 7, 9, 10, 11, 13, 37 }, new[] { 16, 18, 19, 20, 21, 22 }, new[] { 23, 29, 34, 36 }, new[] { 24, 28, 30, 35 } };

        // Chests still locked, wherever they stand.
        internal static int Locked(int key)
        {
            return key < First || key - First >= chests.Length ? 0 : chests[key - First].Count(c => !SingletonBehaviour<GameSave>.Instance.GetProgressBoolCharacter("RecurringChest" + c));
        }

        // How many of this key to have: what it still opens for good, and some for trips.
        internal static int Wanted(int key) { return Closed(key) + Locked(key) + (key >= FirstTrip && key <= LastTrip ? Trips : 0); }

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

        // What more of them are good for.
        internal static string Why(int key, int have)
        {
            int floors = Closed(key), locked = Locked(key);
            if (floors + locked == 0) return "For trips into the Nel'Vari mines, you have " + have;
            return "Opens " + (floors > 0 ? floors + " more mine floor" + (floors == 1 ? "" : "s") : "") + (floors > 0 && locked > 0 ? " and " : "") + (locked > 0 ? locked + " locked chest" + (locked == 1 ? "" : "s") : "") + ", you have " + have;
        }

        // Rusty keys last a day: only a gate opened with its own key is open for good.
        internal static int Closed(int key)
        {
            return Floors(key) == null ? 0 : Of(key).Count(g => !SingletonBehaviour<GameSave>.Instance.GetProgressBoolWorld("minesUnlock" + g));
        }
    }
}
