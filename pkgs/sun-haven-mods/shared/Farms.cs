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

        internal static bool IsChest(int id) { return chests.Contains(id); }

        internal static Farm Of(string scene)
        {
            var name = (scene ?? "").Replace("'", "").ToLowerInvariant();
            if (name.Contains("nelvari")) return All[1];
            if (name.Contains("withergate")) return All[2];
            if (name.StartsWith("gcmaindistrictplayer")) return All[3];
            if (name.StartsWith("tier") || name == "2playerfarm" || name.StartsWith("greenhouse") || name.Contains("cellar")) return All[0];
            return null;
        }

        // Furniture of a kind on a farm, in the areas that exist only in the save.
        internal static IEnumerable<KeyValuePair<Farm, DecorationPositionData>> Far(Func<int, bool> kind)
        {
            // Between areas the game doesn't say which chests are live.
            if (ScenePortalManager.ActiveSceneIndex < 0) yield break;
            var scenes = SceneSettingsManager.Instance.sceneDictionary;
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                SceneSettings scene;
                // Around the player the chests are live, and the game's own "Use Nearby Chests" has them.
                if (area.Key == ScenePortalManager.ActiveSceneIndex || !scenes.TryGetValue(area.Key, out scene) || !scene) continue;
                var farm = Of(scene.sceneName);
                if (farm == null) continue;
                foreach (var place in area.Value.Values)
                    if (kind(place.id)) yield return new KeyValuePair<Farm, DecorationPositionData>(farm, place);
            }
        }

        // Every kind of furniture on the player's own farms, the one around them too.
        internal static HashSet<int> Placed()
        {
            var placed = new HashSet<int>();
            var scenes = SceneSettingsManager.Instance.sceneDictionary;
            foreach (var area in SingletonBehaviour<GameSave>.Instance.CurrentWorld.Decorations)
            {
                SceneSettings scene;
                // Towns and mines have furniture of their own.
                if (scenes.TryGetValue(area.Key, out scene) && scene && Of(scene.sceneName) != null) placed.UnionWith(area.Value.Values.Select(p => p.id));
            }
            return placed;
        }

        IEnumerable<DecorationPositionData> Chests() { return Far(chests.Contains).Where(p => p.Key == this).Select(p => p.Value); }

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

        internal static bool Full(InventoryItemData slot) { return slot != null && slot.Item != null && slot.Item.ID() != 0 && slot.Amount > 0; }

        // Each chest is read again, changed, and put back whole before the next. `taken` holds what is out, even if this throws.
        internal void Take(int id, int amount, List<ItemAmount> taken, bool all = false)
        {
            foreach (var place in Chests().ToList())
            {
                if (amount <= 0) break;
                var data = Open(place, all);
                if (data == null || !Holds(data, id)) continue;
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
                Write(place, data, items);
                taken.AddRange(here);
            }
        }

        static bool Holds(ChestData data, int id) { return data.items.Values.Any(s => Full(s) && s.Item.ID() == id); }

        // What its chests are called.
        internal IEnumerable<string> Names() { return Chests().Select(p => Open(p, true)).Where(d => d != null).Select(d => d.name); }

        // Into the chests that hold it already, or those of a name that `takes` picks. `amount` becomes what is still without a place, right even if this throws.
        internal void Add(Item item, ref int amount, Func<string, bool> takes = null)
        {
            foreach (var place in Chests().ToList())
            {
                if (amount <= 0) break;
                var data = Open(place, true);
                if (data == null || !(takes == null ? Holds(data, item.ID()) && !Storage.Refuses(data.name, item.ID()) : takes(data.name))) continue;
                var items = new Dictionary<short, InventoryItemData>(data.items);
                var left = Fill(items, item, amount);
                if (left == amount) continue;
                Write(place, data, items);
                amount = left;
            }
        }

        // Started stacks first, then empty slots. Returns how many didn't fit.
        internal static int Fill(Dictionary<short, InventoryItemData> items, Item item, int amount)
        {
            var stack = Slots.Stack(item.ID());
            foreach (var slot in items.Where(s => Full(s.Value) && s.Value.Item.ID() == item.ID()).Concat(items.Where(s => !Full(s.Value))).OrderBy(s => Full(s.Value) ? 0 : 1).ThenBy(s => s.Key).ToList())
            {
                var held = Full(slot.Value) ? slot.Value.Amount : 0;
                var add = Math.Min(amount, stack - held);
                if (add <= 0) continue;
                items[slot.Key] = new InventoryItemData { Item = held > 0 ? slot.Value.Item : item.DeepCloneItem(), Amount = held + add };
                amount -= add;
            }
            return amount;
        }

        internal static void Write(DecorationPositionData place, ChestData data, Dictionary<short, InventoryItemData> items)
        {
            var written = ZeroFormatterSerializer.Serialize(new ChestData { x = data.x, y = data.y, items = items, inUse = data.inUse, color = data.color, name = data.name });
            // The chest is only replaced by what reads back the same.
            ChestData back = null;
            if (!Decoration.DeserializeMeta(written, ref back) || !Same(back.items, items)) throw new InvalidDataException("a chest didn't read back as written");
            place.meta = written;
        }

        internal static bool Same(Dictionary<short, InventoryItemData> back, Dictionary<short, InventoryItemData> items)
        {
            return back != null && back.Count == items.Count && items.All(s =>
            {
                InventoryItemData slot;
                if (!back.TryGetValue(s.Key, out slot)) return false;
                if (!Full(s.Value)) return !Full(slot);
                return Full(slot) && slot.Amount == s.Value.Amount && slot.Item.ID() == s.Value.Item.ID();
            });
        }
    }
}
