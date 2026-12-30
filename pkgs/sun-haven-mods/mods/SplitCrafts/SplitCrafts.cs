using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace SplitCrafts
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.splitcrafts";
        public const string Name = "Split Crafts";

        const string Splitting = "splitting crafts";

        class Queue { internal CraftingTable Table; internal float Ready; internal int Crafts; }

        static Parts parts;
        static ConfigEntry<bool> on;
        static FieldInfo tableUi, tableData;
        static MethodInfo speed;
        // While the shares go to their stations.
        static bool sharing;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            sharing = false;
            on = Config.Bind("Crafts", "Split over stations", true,
                "Crafting several at once shares them between all stations of that kind around you, so they are done sooner. Off: the station you use makes them all.");
            parts.Start(Splitting, () =>
            {
                tableUi = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingUI"));
                tableData = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingData"));
                speed = Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(CraftingTable), "CraftSpeedMultiplier"));
                var craft = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "Craft"));
                new Harmony(Id).Patch(craft, Parts.Patch(typeof(Plugin), "BeforeCraft"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Splitting, on.Value));
        }

        void Update() { parts.Tell(); }

        static bool BeforeCraft(CraftingTable __instance, Recipe recipe, int amount)
        {
            // Online, another player may be using the others.
            if (sharing || amount < 2 || !on.Value || parts.Off(Splitting) || GameManager.Multiplayer || recipe is SkillTomeRecipe) return true;
            var started = false;
            sharing = true;
            try
            {
                if (!__instance.CanCraft(recipe, amount)) return true;
                var queues = Share(__instance, recipe, amount);
                if (queues.Count(q => q.Crafts > 0) < 2) return true;
                var used = 0;
                // The one in use last: it makes what another turns out unable to.
                foreach (var queue in queues.Skip(1).Where(q => q.Crafts > 0))
                {
                    if (!queue.Table.CanCraft(recipe, queue.Crafts))
                    {
                        queues[0].Crafts += queue.Crafts;
                        continue;
                    }
                    started = true;
                    queue.Table.Craft(recipe, queue.Crafts);
                    used++;
                }
                if (queues[0].Crafts > 0)
                {
                    started = true;
                    __instance.Craft(recipe, queues[0].Crafts);
                    used++;
                }
                __instance.NeedsRefresh();
                if (used > 1) SingletonBehaviour<NotificationStack>.Instance.SendNotification("Split over " + used + " stations");
                return false;
            }
            catch (Exception e)
            {
                parts.TurnOff(Splitting, e);
                // Once a share is on its way, the whole amount again would be too much.
                return !started;
            }
            finally { sharing = false; }
        }

        // Each craft goes where it is done first, the station in use when equal.
        static List<Queue> Share(CraftingTable from, Recipe recipe, int amount)
        {
            var others = UnityEngine.Object.FindObjectsOfType<CraftingTable>().Where(t => t != from && t.id == from.id && t.GetType() == from.GetType());
            var queues = new[] { from }.Concat(others).Select(t => new Queue { Table = t, Ready = Left(t) }).ToList();
            var each = Math.Max(0.01f, recipe.GetHoursToCraft((float)speed.Invoke(from, null)) * Settings.DaySpeedMultiplier);
            for (; amount > 0; amount--)
            {
                var first = queues[0];
                foreach (var queue in queues)
                    if (queue.Ready < first.Ready - 0.001f) first = queue;
                first.Ready += each;
                first.Crafts++;
            }
            return queues;
        }

        // Game minutes until it has made what it was already asked to.
        static float Left(CraftingTable table)
        {
            var data = (CraftingTableData)tableData.GetValue(table);
            if (data == null || data.items == null || data.items.Count == 0) return 0f;
            var done = Math.Min(1f, Math.Max(0f, ((CraftingUI)tableUi.GetValue(table)).value));
            return data.items.Sum(i => i.craftTime) - data.items[0].craftTime * done;
        }
    }
}
