using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace TrackAnything
{
    // The tracked things as quests in the game's log. They never enter the save: it wouldn't load with a quest the game doesn't know.
    static class InLog
    {
        const string Mark = "TrackAnything ";
        static readonly Dictionary<string, QuestAsset> assets = new Dictionary<string, QuestAsset>();
        static FieldInfo known;
        static Entries entries;
        // Craft From Any Farm's count of what a repair can use, null without it.
        static MethodInfo reach;
        static bool looked;

        internal static void Start(Harmony harmony)
        {
            entries = null;
            assets.Clear();
            reach = null;
            looked = false;
            known = Parts.Need(AccessTools.DeclaredField(typeof(QuestManager), "questDictionary"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Quest), "SetProgress")), Parts.Patch(typeof(InLog), "BeforeProgress"));
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "AbandonQuest")), Parts.Patch(typeof(InLog), "BeforeAbandon"));
        }

        static bool Ours(string quest) { return quest != null && quest.StartsWith(Mark, StringComparison.Ordinal); }

        // The game writes a quest's progress into the save.
        static bool BeforeProgress(Quest __instance, string progressCheck, float value)
        {
            if (!Ours(__instance.name)) return true;
            __instance.progress[progressCheck] = BitConverter.GetBytes(value);
            var entry = entries == null || progressCheck != "tracking" ? null : entries.Find(__instance.name.Substring(Mark.Length));
            if (entry == null) return false;
            entry.Followed = value > 0f;
            Plugin.Try(Plugin.Tracking, entries.Save);
            return false;
        }

        static bool BeforeAbandon(string quest)
        {
            if (!Ours(quest)) return true;
            Plugin.Try(Plugin.Tracking, () => Forget(quest.Substring(Mark.Length)));
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Entries Known()
        {
            var file = Parts.Beside("TrackAnything");
            if (entries == null || entries.File != file) entries = new Entries(file);
            return entries;
        }

        internal static bool Has(string id) { return Known().Find(id) != null; }

        internal static void Toggle(Entry entry)
        {
            if (Has(entry.Id))
            {
                Forget(entry.Id);
                return;
            }
            Known().Keep(entry);
            Refresh();
            SingletonBehaviour<NotificationStack>.Instance.SendNotification("Added to your quests: " + entry.Title);
        }

        // What a tracked thing takes changed.
        internal static void Update(Entry entry)
        {
            var old = Known().Find(entry.Id);
            if (old == null) return;
            entry.Followed = old.Followed;
            if (entry.Write() == old.Write()) return;
            Known().Keep(entry);
            Refresh();
        }

        internal static List<Entry> All { get { return Known().All; } }

        internal static Entry Of(string quest) { return Ours(quest) ? Known().Find(quest.Substring(Mark.Length)) : null; }

        internal static void Forget(string id)
        {
            Known().Forget(id);
            Refresh();
        }

        static void Refresh() { Sync(Player.Instance.QuestList); }

        static bool Ready(QuestList log)
        {
            var save = SingletonBehaviour<GameSave>.Instance;
            return log && Player.Instance && Player.Instance.QuestList == log && save && save.CurrentSave != null && save.CurrentSave.characterData != null && save.CurrentWorld != null
                && SingletonBehaviour<QuestManager>.Instance && SingletonBehaviour<NPCManager>.Instance && SingletonBehaviour<ItemInfoDatabase>.Instance;
        }

        // The log shows what is tracked, not yet done, and there this season.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Sync(QuestList log)
        {
            if (!Ready(log)) return;
            var save = SingletonBehaviour<GameSave>.Instance;
            foreach (var entry in Known().All.Where(e => e.Progress != "" && save.GetProgressBoolWorld(e.Progress))) Known().Forget(entry.Id);
            var wanted = Known().All.Where(e => InSeason(e) && !Plugin.IsQuest(e.Progress, log)).ToList();
            foreach (var quest in log.questLog.Keys.Where(Ours).Where(q => wanted.TrueForAll(e => Mark + e.Id != q)).ToList()) Drop(log, quest);
            foreach (var entry in wanted) Fill(entry);
            var quests = (Dictionary<string, QuestAsset>)known.GetValue(SingletonBehaviour<QuestManager>.Instance);
            foreach (var asset in assets) quests[asset.Key] = asset.Value;
            foreach (var entry in wanted.Where(e => !log.HasQuest(Mark + e.Id))) Add(log, entry, save.CurrentSave.characterData);
        }

        static bool InSeason(Entry entry)
        {
            return entry.Season < 0 || SingletonBehaviour<DayCycle>.Instance && (int)SingletonBehaviour<DayCycle>.Instance.Season == entry.Season;
        }

        static void Add(QuestList log, Entry entry, CharacterData save)
        {
            var progress = new Dictionary<string, byte[]> { { "tracking", BitConverter.GetBytes(entry.Followed ? 1f : 0f) } };
            // As if from a save: a new quest writes to the save at once.
            try { log.StartQuest(assets[Mark + entry.Id], progress, true); }
            finally { save.QuestData.Remove(Mark + entry.Id); }
        }

        static void Fill(Entry entry)
        {
            QuestAsset asset;
            if (!assets.TryGetValue(Mark + entry.Id, out asset) || !asset)
            {
                asset = ScriptableObject.CreateInstance<QuestAsset>();
                asset.name = Mark + entry.Id;
                // Unity drops what no scene uses.
                asset.hideFlags = HideFlags.HideAndDontSave;
                asset.questType = QuestType.SunHavenNorml;
                asset.npcToTurnInTo = "";
                asset.killRequirements = new List<QuestKillRequirement>();
                assets[asset.name] = asset;
            }
            asset.questName = entry.Title;
            asset.questDescription = entry.About;
            // Where Quest Guide leads.
            asset.turnInMap = entry.Scene;
            asset.turnInLocation = new Vector2(entry.X, entry.Y);
            // Never ticked: whoever put it there takes it off once it is done.
            asset.questProgressRequirements = new List<QuestProgressRequirement>();
            if (entry.Step != "") asset.questProgressRequirements.Add(new QuestProgressRequirement { progressName = entry.Step, keyProgressName = "", questProgress = new List<QuestProgress> { new QuestProgress { progress = "todo", amount = 1f } } });
            // The game's log breaks on an item it doesn't know.
            var items = SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos;
            var needs = entry.Needs.Where(n => items.ContainsKey(n.Key)).Select(n => new SerializedItemDataAmount { id = n.Key, amount = n.Value }).ToList();
            asset.overrideTurnInText = Ready(entry, needs, items);
            asset.itemRequirements = new List<ItemCollectionQuestRequirement> { new ItemCollectionQuestRequirement { items2 = needs } };
        }

        // Once everything is there the game shows this line alone, so it lists the items too.
        static string Ready(Entry entry, List<SerializedItemDataAmount> needs, Dictionary<int, ItemSellInfo> items)
        {
            var lines = needs.Select(n => Amount(n.amount, items[n.id])).ToList();
            // Quest Chest Delivery counts what is in chests. A Snaccoon takes it from the bag only, and so does a repair by itself.
            var away = entry.Progress == "" ? new List<string>() : needs.Where(n => Usable(entry, n.id) < n.amount).Select(n => Amount(n.amount - Usable(entry, n.id), items[n.id])).ToList();
            if (away.Count > 0) lines.Add("Get from your chests: " + string.Join(", ", away.ToArray()));
            lines.Add(entry.Finish);
            return string.Join("\n - ", lines.ToArray());
        }

        static int Usable(Entry entry, int item)
        {
            // Looked up late, since it may load after this mod.
            if (!looked)
            {
                looked = true;
                var other = AccessTools.TypeByName("CraftFromAnyFarm.Plugin");
                if (other != null) reach = AccessTools.DeclaredMethod(other, "Reach");
            }
            return entry.IsRepair && reach != null ? (int)reach.Invoke(null, new object[] { item }) : Player.Instance.Inventory.GetAmount(item);
        }

        static string Amount(int amount, ItemSellInfo item)
        {
            return amount.ToString("N0", CultureInfo.InvariantCulture) + " " + LocalizeText.TranslateText(item.keyName, item.name);
        }

        static void Drop(QuestList log, string quest)
        {
            var bundle = log.questLog[quest];
            if (bundle.questPanel) UnityEngine.Object.Destroy(bundle.questPanel.gameObject);
            if (bundle.questTrackingDescription) UnityEngine.Object.Destroy(bundle.questTrackingDescription.gameObject);
            if (bundle.questNavigation) UnityEngine.Object.Destroy(bundle.questNavigation.gameObject);
            log.questLog.Remove(quest);
            log.ReloadQuestList();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Clear()
        {
            var log = Player.Instance ? Player.Instance.QuestList : null;
            if (!log) return;
            foreach (var quest in log.questLog.Keys.Where(Ours).ToList()) Drop(log, quest);
        }
    }
}
