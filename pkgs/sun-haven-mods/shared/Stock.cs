// Compiled into each mod: how many of an item the chests hold, and where.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Wish;

namespace Shared
{
    internal static class Stock
    {
        const float LookEvery = 5f;

        static List<Chest> live = new List<Chest>();
        static List<KeyValuePair<string, Dictionary<int, int>>> far = new List<KeyValuePair<string, Dictionary<int, int>>>();
        static float nextLook;

        internal static void Forget() { nextLook = 0f; }

        // The chests around the player, an open one too, without hoppers and other kin.
        internal static IEnumerable<Chest> Live
        {
            get
            {
                Look();
                // One just placed or loaded has no slots yet.
                return live.Where(c => c && c.sellingInventory && c.sellingInventory.Items != null);
            }
        }

        // By farm, the one around the player first.
        internal static List<KeyValuePair<string, int>> InChests(int id)
        {
            var here = Farm.Of(ScenePortalManager.ActiveSceneName);
            var held = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(here == null ? "here" : here.Name, Live.Sum(c => c.sellingInventory.GetAmount(id))) };
            foreach (var farm in far)
            {
                int amount;
                if (!farm.Value.TryGetValue(id, out amount)) continue;
                // A farm has several areas, and the player stands in one.
                if (farm.Key == held[0].Key) held[0] = new KeyValuePair<string, int>(farm.Key, held[0].Value + amount);
                else held.Add(new KeyValuePair<string, int>(farm.Key, amount));
            }
            return held.Where(h => h.Value > 0).ToList();
        }

        // Everything in chests, by item.
        internal static Dictionary<int, int> All()
        {
            var all = new Dictionary<int, int>();
            var here = Live.Where(c => c.sellingInventory.Items != null).SelectMany(c => c.sellingInventory.Items).Where(s => s.id > 0 && s.amount > 0).Select(s => new KeyValuePair<int, int>(s.id, s.amount));
            foreach (var item in here.Concat(far.SelectMany(f => f.Value)))
            {
                int already;
                all.TryGetValue(item.Key, out already);
                all[item.Key] = already + item.Value;
            }
            return all;
        }

        static void Look()
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            live = Object.FindObjectsOfType<Chest>().Where(c => c.GetType() == typeof(Chest)).ToList();
            far.Clear();
            // Online, others may be at those chests.
            if (GameManager.Multiplayer) return;
            foreach (var farm in Farm.All)
            {
                var held = farm.Count(true);
                if (held != null) far.Add(new KeyValuePair<string, Dictionary<int, int>>(farm.Name, held));
            }
        }
    }
}
