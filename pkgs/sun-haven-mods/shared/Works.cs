// Compiled into each mod: what the player's stations are making.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Wish;

namespace Shared
{
    internal static class Works
    {
        static FieldInfo crafting;

        internal static void Start() { crafting = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingData")); }

        // Being made, or done and waiting, at a station around the player or on a farm.
        internal static HashSet<int> Items()
        {
            var works = new HashSet<int>();
            foreach (var data in All())
            {
                if (data.items != null) works.UnionWith(data.items.Where(i => i.item != null).Select(i => i.item.ID()));
                if (data.completeItems != null) works.UnionWith(data.completeItems.Where(i => i.item != null).Select(i => i.item.ID()));
            }
            return works;
        }

        // How many of each are under way, without what is done.
        internal static Dictionary<int, int> Making()
        {
            return All().Where(d => d.items != null).SelectMany(d => d.items).Where(i => i.item != null).GroupBy(i => i.item.ID()).ToDictionary(g => g.Key, g => g.Sum(i => i.amount));
        }

        static List<CraftingTableData> All()
        {
            var far = GameManager.Multiplayer ? new List<CraftingTableData>() : Farm.Far(Recipes.Stations.ContainsKey).Select(p =>
            {
                CraftingTableData data = null;
                return Decoration.DeserializeMeta(p.Value.meta, ref data) ? data : null;
            }).ToList();
            return UnityEngine.Object.FindObjectsOfType<CraftingTable>().Select(t => (CraftingTableData)crafting.GetValue(t)).Concat(far).Where(d => d != null).ToList();
        }
    }
}
