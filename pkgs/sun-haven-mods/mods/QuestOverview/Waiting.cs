using System;
using System.Collections.Generic;
using System.Linq;
using Shared;
using UnityEngine;
using Wish;

namespace QuestOverview
{
    // Quests with nothing left to do but wait: all they still want is growing or being made.
    static class Waiting
    {
        const float LookEvery = 5f;

        static Func<Dictionary<int, int[]>> growing;
        static bool looked;
        static float nextLook;
        static HashSet<string> waiting;
        static readonly HashSet<string> hidden = new HashSet<string>();

        internal static void Start()
        {
            Recipes.Read("recipes.txt");
            Works.Start();
            looked = false;
            nextLook = 0f;
            waiting = new HashSet<string>();
            hidden.Clear();
        }

        // Off the side of the screen, and back as soon as there is something to do. The game's own tracking stays as it is.
        internal static void Hide(QuestList log, bool on)
        {
            if (on && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                waiting = Look(log.quests);
            }
            foreach (var bundle in log.quests.Where(b => b.questTrackingDescription))
            {
                var name = bundle.quest.name;
                var card = bundle.questTrackingDescription.gameObject;
                if (on && waiting.Contains(name))
                {
                    hidden.Add(name);
                    if (card.activeSelf) card.SetActive(false);
                }
                else if (hidden.Remove(name)) card.SetActive(bundle.quest.GetProgress("tracking") > 0f);
            }
        }

        static HashSet<string> Look(List<QuestBundle> quests)
        {
            if (!looked) growing = Others.Find<Func<Dictionary<int, int[]>>>("FarmRounds.Plugin", "Growing");
            looked = true;
            var planted = growing == null ? new Dictionary<int, int[]>() : growing();
            var coming = Works.Making().ToDictionary(m => m.Key, m => (float)m.Value);
            // What is ripe already waits for the player.
            foreach (var crop in planted.Where(p => p.Value[1] > 0))
            {
                float made;
                coming.TryGetValue(crop.Key, out made);
                coming[crop.Key] = made + crop.Value[0] * Recipes.Seeds.Values.Where(s => s.Crop == crop.Key).Select(s => s.Yield).DefaultIfEmpty(1f).First();
            }
            var found = new HashSet<string>();
            // Two quests can't wait for the same carrots.
            foreach (var quest in quests.Select(b => b.quest).Where(q => Waits(q, planted, coming))) found.Add(quest.name);
            return found;
        }

        static bool Waits(Quest quest, Dictionary<int, int[]> planted, Dictionary<int, float> coming)
        {
            var asset = quest.questAsset;
            var left = asset.daysToDo > 0 ? asset.daysToDo - (int)quest.GetProgress("Days") : int.MaxValue;
            if (left <= 0 || !asset.questProgressRequirements.All(r => r.CheckForCompletion(quest, null)) || !asset.killRequirements.All(r => r.CheckForCompletion(quest, null))) return false;
            var missing = asset.itemRequirements.SelectMany(r => r.items2).GroupBy(i => i.id).ToDictionary(g => g.Key, g => g.Sum(i => i.amount) - Player.Instance.Inventory.GetAmount(g.Key)).Where(m => m.Value > 0).ToList();
            foreach (var item in missing)
            {
                float comes;
                int[] crop;
                if (!coming.TryGetValue(item.Key, out comes) || comes < item.Value) return false;
                // Too late is nothing to wait for.
                if (planted.TryGetValue(item.Key, out crop) && crop[1] > left) return false;
            }
            foreach (var item in missing) coming[item.Key] -= item.Value;
            return missing.Count > 0;
        }
    }
}
