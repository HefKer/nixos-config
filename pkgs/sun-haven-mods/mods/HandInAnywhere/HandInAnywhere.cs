using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace HandInAnywhere
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.handinanywhere";
        public const string Name = "Hand In Anywhere";
        public const string ButtonName = "HandInAnywhere";

        const string HandIn = "handing in quests from the log";

        const string AtOnce = "handing in what you accept";
        // The quest log finishes a new quest's panel a frame later.
        const float Settle = 0.1f;

        static Parts parts;
        static ConfigEntry<bool> atOnce;
        static FieldInfo popupQuest;
        static List<string> accepted;
        static float acceptedAt;
        static Func<List<SerializedItemDataAmount>, bool> decides;
        static bool looked;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            accepted = new List<string>();
            looked = false;
            atOnce = Config.Bind("Notice boards", "Hand in at once", true, "A quest you accept from a notice board, there or on the to-do page, is handed in right away if you have what it asks for, in your bag or your chests. Not when it asks for a tool or gear.");
            parts.Start(HandIn, () => new Harmony(Id).Patch(
                Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")),
                postfix: Parts.Patch(typeof(Plugin), "AfterLogUpdate")));
            parts.Start(AtOnce, () =>
            {
                Farm.Read("chests.txt");
                Recipes.Read("recipes.txt");
                Stock.Forget();
                popupQuest = Parts.Need(AccessTools.DeclaredField(typeof(TaskPopup), "quest"));
                new Harmony(Id).Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(TaskPopup), "AcceptQuest")), postfix: Parts.Patch(typeof(Plugin), "AfterAccept"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(HandIn) + ", " + parts.State(AtOnce, atOnce.Value));
        }

        void Update()
        {
            parts.Tell();
            if (accepted.Count == 0 || Time.unscaledTime < acceptedAt + Settle) return;
            if (!Player.Instance || parts.Off(HandIn) || parts.Off(AtOnce))
            {
                accepted.Clear();
                return;
            }
            try
            {
                // One before it is still being rewarded.
                if (SingletonBehaviour<QuestRewards>.Instance.AcceptingRewards) return;
                var quest = accepted[0];
                accepted.RemoveAt(0);
                Finish(quest);
            }
            catch (Exception e) { parts.TurnOff(AtOnce, e); }
        }

        static void AfterAccept(TaskPopup __instance)
        {
            if (parts.Off(AtOnce)) return;
            try { Accepted(((QuestAsset)popupQuest.GetValue(__instance)).name); }
            catch (Exception e) { parts.TurnOff(AtOnce, e); }
        }

        // For What To Do, which accepts them too.
        public static void Accepted(string quest)
        {
            if (!atOnce.Value || parts.Off(AtOnce)) return;
            accepted.Add(quest);
            acceptedAt = Time.unscaledTime;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Finish(string name)
        {
            var log = Player.Instance.QuestList;
            if (!log.HasQuest(name)) return;
            var quest = log.GetQuest(name);
            var asset = quest.questAsset;
            var needs = asset.itemRequirements.SelectMany(r => r.items2).GroupBy(i => i.id).ToDictionary(g => g.Key, g => g.Sum(i => i.amount));
            if (needs.Count == 0 || !ByTalking(asset)) return;
            var lacks = needs.ToDictionary(n => n.Key, n => n.Value - Player.Instance.Inventory.GetAmount(n.Key)).Where(l => l.Value > 0).ToList();
            if (lacks.Any(l => Stock.InChests(l.Key).Sum(c => c.Value) < l.Value)) return;
            if (needs.Keys.Any(i => Recipes.Tools.ContainsKey(i) || Recipes.Gear.ContainsKey(i)))
            {
                Say(asset, "takes a tool or gear of yours, so handing it in is up to you");
                return;
            }
            foreach (var lack in lacks)
            {
                if (Slots.Room(Supply.Bag, lack.Key, 0, Supply.BagEnd) < lack.Value)
                {
                    Say(asset, "your bag has no room for what it asks for");
                    return;
                }
                Supply.Land(Supply.FromChests(null, lack.Key, lack.Value));
            }
            if (!quest.CheckForCompletion(null)) return;
            if (!Quiet(asset))
            {
                Say(asset, "ready to hand in, with a reward to choose");
                return;
            }
            Complete(name);
            Say(asset, "handed in");
        }

        static void Say(QuestAsset quest, string what) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(quest.LocalizedQuestName + ": " + what); }

        // Whether its reward comes without a window.
        static bool Quiet(QuestAsset quest)
        {
            if (!looked) decides = Others.Find<Func<List<SerializedItemDataAmount>, bool>>("RewardPicker.Plugin", "Decides");
            looked = true;
            return quest.choiceRewards2.Count == 0 ? quest.guaranteeRewards2.Count == 0 : decides != null && decides(quest.choiceRewards2);
        }

        // For What To Do: whether handing it in leaves the screen as it is.
        public static bool StaysOpen(string quest)
        {
            if (parts.Off(HandIn) || !Player.Instance.QuestList.HasQuest(quest)) return false;
            try { return Quiet(Player.Instance.QuestList.GetQuest(quest).questAsset); }
            catch (Exception e) { parts.TurnOff(HandIn, e); }
            return false;
        }

        // The game refreshes its quest log here twice a second or so, after working out which quests are complete.
        static void AfterLogUpdate(QuestList __instance)
        {
            if (parts.Off(HandIn)) return;
            try { ShowButtons(__instance); }
            catch (Exception e) { parts.TurnOff(HandIn, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowButtons(QuestList log)
        {
            foreach (var bundle in log.quests)
            {
                if (!bundle.questPanel) continue;
                var button = bundle.questPanel.transform.Find(ButtonName);
                var show = bundle.complete && ByTalking(bundle.quest.questAsset);
                if (show && !button) AddButton(bundle.questPanel, bundle.quest.name);
                else if (button && button.gameObject.activeSelf != show) button.gameObject.SetActive(show);
            }
        }

        // A quest an NPC ends with a thank-you. The others end in a cutscene or at a place, and main story steps stay in person.
        static bool ByTalking(QuestAsset quest)
        {
            switch (quest.questType)
            {
                case QuestType.BulletinBoard:
                case QuestType.SunHavenNorml:
                case QuestType.WithergateNormal:
                case QuestType.NelvariNormal:
                case QuestType.BrinestoneNormal:
                case QuestType.GreatCityNormal:
                    return !string.IsNullOrWhiteSpace(quest.endTex) && Npc(quest);
                default:
                    return false;
            }
        }

        static NPCAI Npc(QuestAsset quest)
        {
            return string.IsNullOrWhiteSpace(quest.npcToTurnInTo)
                ? null
                : SingletonBehaviour<NPCManager>.Instance.GetRealNPCForQuest(quest.npcToTurnInTo);
        }

        // For What To Do: what can be handed in from here, and doing so.
        public static List<string> Ready()
        {
            var ready = new List<string>();
            if (parts.Off(HandIn) || !Player.Instance || !Player.Instance.QuestList) return ready;
            try { ready = Player.Instance.QuestList.questLog.Values.Where(b => b.questPanel && ByTalking(b.quest.questAsset) && b.quest.CheckForCompletion(null)).Select(b => b.quest.name).ToList(); }
            catch (Exception e) { parts.TurnOff(HandIn, e); }
            return ready;
        }

        public static void HandInQuest(string quest) { Click(quest); }

        static void AddButton(QuestPanel panel, string quest)
        {
            // Under the "Turn in to" line, in the panel's to-do column, left of Quest Guide's button.
            var button = Vanilla.Button(ButtonName, panel.transform, new Vector2(0f, 0.5f), new Vector2(184f, -36f), new Vector2(60f, 18f), panel.questProgress, 13f, () => Click(quest));
            button.Find("Label").GetComponent<TextMeshProUGUI>().text = "Hand in";
        }

        static void Click(string quest)
        {
            if (parts.Off(HandIn)) return;
            try { Complete(quest); }
            catch (Exception e) { parts.TurnOff(HandIn, e); }
        }

        // What talking to the NPC runs, so rewards, friendship and follow-up quests are the game's own.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Complete(string name)
        {
            var log = Player.Instance.QuestList;
            // A second hand-in would replace the rewards still waiting to be picked.
            if (SingletonBehaviour<QuestRewards>.Instance.AcceptingRewards || !log.HasQuest(name)) return;
            var quest = log.GetQuest(name);
            // The items may have left the bag since the button appeared.
            if (!quest.CheckForCompletion(null)) return;
            var npc = Npc(quest.questAsset);
            if (!npc) return;
            // The reward window opens behind the menu.
            if (UIHandler.InventoryOpen && !Quiet(quest.questAsset)) UIHandler.Instance.CloseInventory();
            npc.QuestReadyToTurnIn(name);
            npc.CompleteQuest();
        }
    }
}
