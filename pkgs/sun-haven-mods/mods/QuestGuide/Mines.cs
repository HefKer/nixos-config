using System;
using System.Collections.Generic;
using System.Linq;
using Wish;

namespace QuestGuide
{
    // Which floor of the mines holds most of an ore, as the game scatters its rocks, among those the mine cart goes to.
    static class Mines
    {
        const int Lowest = 50;

        // The last floor of each band of floors that are alike.
        static readonly int[] bands = { 5, 8, 13, 18, 23, 28, 33, 38, 43, 50 };

        // The share of rocks that are this one, by band.
        static readonly Dictionary<int, float[]> shares = new Dictionary<int, float[]>
        {
            { 1100, new[] { .24f, .255f, .205f, .19f, .175f, .10f, .07f, .065f, 0f, 0f } },
            { 1101, new[] { 0f, 0f, .23f, .24f, .185f, .195f, .135f, .13f, .07f, 0f } },
            { 1102, new[] { 0f, 0f, 0f, 0f, .21f, .235f, .175f, .15f, .135f, .07f } },
            { 1103, new[] { 0f, 0f, 0f, 0f, 0f, 0f, .195f, .22f, .215f, .17f } },
            { 1104, new[] { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, .155f, .21f } },
            { 1000, new[] { .00125f, .00175f, .00125f, .00075f, 0f, 0f, 0f, 0f, 0f, 0f } },
            { 1001, new[] { 0f, 0f, .00075f, .00125f, .00125f, .00075f, 0f, 0f, 0f, 0f } },
            { 1002, new[] { 0f, 0f, 0f, 0f, .00075f, .00125f, .0015f, .00075f, 0f, 0f } },
            { 1003, new[] { 0f, 0f, 0f, 0f, 0f, 0f, .00075f, .0015f, .0015f, .0008f } },
            { 1004, new[] { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, .0008f, .00175f } },
            { 1105, new[] { 0f, 0f, 0f, .0008f, .001f, .0012f, .0013f, .0014f, .0015f, .0016f } },
        };

        internal static IEnumerable<int> Known { get { return shares.Keys; } }

        // 0 when no open floor has any, or it isn't from the mines.
        internal static int Richest(int item)
        {
            float[] share;
            if (!shares.TryGetValue(item, out share)) return 0;
            var best = 0;
            for (var floor = 1; floor <= Lowest; floor++)
                if (Open(floor) && In(share, floor) > (best == 0 ? 0f : In(share, best))) best = floor;
            return best;
        }

        static float In(float[] share, int floor) { return share[Array.FindIndex(bands, last => floor <= last)]; }

        // As the cart lights its buttons.
        static bool Open(int floor)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            var gate = "minesUnlock" + (floor - 1);
            if (floor == 1) return true;
            return (save.GetProgressBoolWorld(gate) || save.GetProgressBoolWorld("minesUnlockTemp" + (floor - 1))) && ((floor - 1) % 10 != 0 || save.GetProgressBoolWorld(gate + "A"));
        }

        // "Floor 8: 12 Copper Ore, 1 Ruby", the floor with the most kinds first.
        internal static List<string> Plan(Dictionary<int, int> missing, Func<int, string> name)
        {
            return missing.Where(m => m.Value > 0).Select(m => new { Item = m.Key, Amount = m.Value, Floor = Richest(m.Key) }).Where(m => m.Floor > 0)
                .GroupBy(m => m.Floor).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Select(g => "Floor " + g.Key + ": " + string.Join(", ", g.OrderByDescending(m => m.Amount).Select(m => m.Amount + " " + name(m.Item)).ToArray())).ToList();
        }
    }
}
