// Compiled into each mod: the chests the player can't stand at, read from and written to the save.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wish;
using ZeroFormatter;

namespace Shared
{
    // The chests of one farm as the save holds them. An area's chests exist only there while the player is elsewhere.
    internal class Farm
    {
        // Hiccups QOL Fixes ends a chest's name with this when "Use for crafting" is off.
        internal const string Excluded = "\u2063\u2063\u2063";

        internal static readonly Farm[] All = { new Farm("Sun Haven"), new Farm("Nel'Vari"), new Farm("Withergate"), new Farm("Great City") };
        static HashSet<int> chests = new HashSet<int>();

        internal readonly string Name;
        Farm(string name) { Name = name; }

        // Furniture ids of plain chests, by make-chests: other furniture saves something else in the same place.
        internal static void Read(string resource)
        {
            using (var ids = new StreamReader(typeof(Farm).Assembly.GetManifestResourceStream(resource)))
                chests = new HashSet<int>(ids.ReadToEnd().Split('\n').Select(l => l.Trim()).Where(l => l != "" && l[0] != '#').Select(int.Parse));
        }

        internal static Farm Of(string scene)
        {
            var name = (scene ?? "").Replace("'", "").ToLowerInvariant();
            if (name.Contains("nelvari")) return All[1];
            if (name.Contains("withergate")) return All[2];
            if (name.StartsWith("gcmaindistrictplayer")) return All[3];
            if (name.StartsWith("tier") || name == "2playerfarm" || name.StartsWith("greenhouse") || name.Contains("cellar")) return All[0];
            return null;
        }

        IEnumerable<DecorationPositionData> Chests()
        {
            // Between areas the game doesn't say which chests are live.
            if (ScenePortalManager.ActiveSceneIndex < 0) yield break;
            var scenes = SceneSettingsManager.Instance.sceneDictionary;
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                SceneSettings scene;
                // Around the player the chests are live, and the game's own "Use Nearby Chests" has them.
                if (area.Key == ScenePortalManager.ActiveSceneIndex || !scenes.TryGetValue(area.Key, out scene) || !scene || Of(scene.sceneName) != this) continue;
                foreach (var place in area.Value.Values)
                    if (chests.Contains(place.id)) yield return place;
            }
        }

        // `all` opens the ones kept out of crafting too.
        static ChestData Open(DecorationPositionData place, bool all)
        {
            ChestData data = null;
            if (!Decoration.DeserializeMeta(place.meta, ref data) || data.items == null) return null;
            return !all && data.name != null && data.name.EndsWith(Excluded, StringComparison.Ordinal) ? null : data;
        }

        internal bool HasChests { get { return Chests().Any(); } }

        // What its chests hold, null without any.
        internal Dictionary<int, int> Count(bool all = false)
        {
            Dictionary<int, int> held = null;
            foreach (var data in Chests().Select(p => Open(p, all)))
            {
                held = held ?? new Dictionary<int, int>();
                if (data == null) continue;
                foreach (var slot in data.items.Values.Where(Full))
                {
                    int already;
                    held.TryGetValue(slot.Item.ID(), out already);
                    held[slot.Item.ID()] = already + slot.Amount;
                }
            }
            return held;
        }

        static bool Full(InventoryItemData slot) { return slot != null && slot.Item != null && slot.Item.ID() != 0 && slot.Amount > 0; }

        // Each chest is read again, changed, and put back whole before the next.
        internal List<ItemAmount> Take(int id, int amount, bool all = false)
        {
            var taken = new List<ItemAmount>();
            foreach (var place in Chests().ToList())
            {
                if (amount <= 0) break;
                var data = Open(place, all);
                if (data == null || !data.items.Values.Any(s => Full(s) && s.Item.ID() == id)) continue;
                var here = new List<ItemAmount>();
                var items = new Dictionary<short, InventoryItemData>();
                foreach (var slot in data.items)
                {
                    var left = slot.Value == null ? 0 : slot.Value.Amount;
                    if (Full(slot.Value) && slot.Value.Item.ID() == id && amount > 0)
                    {
                        var part = Math.Min(left, amount);
                        here.Add(new ItemAmount { item = slot.Value.Item.DeepCloneItem(), amount = part });
                        left -= part;
                        amount -= part;
                    }
                    // An empty slot as the game writes it.
                    items[slot.Key] = left > 0 ? new InventoryItemData { Item = slot.Value.Item, Amount = left } : new InventoryItemData { Item = new NormalItem(0), Amount = 0 };
                }
                var written = ZeroFormatterSerializer.Serialize(new ChestData { x = data.x, y = data.y, items = items, inUse = data.inUse, color = data.color, name = data.name });
                Check(written, items);
                place.meta = written;
                taken.AddRange(here);
            }
            return taken;
        }

        // The chest is only replaced by what reads back the same.
        static void Check(byte[] written, Dictionary<short, InventoryItemData> items)
        {
            ChestData back = null;
            if (Decoration.DeserializeMeta(written, ref back) && back.items != null && back.items.Count == items.Count
                && items.All(s => back.items.ContainsKey(s.Key) && back.items[s.Key].Amount == s.Value.Amount && back.items[s.Key].Item.ID() == s.Value.Item.ID())) return;
            throw new InvalidDataException("a chest didn't read back as written");
        }
    }
}
