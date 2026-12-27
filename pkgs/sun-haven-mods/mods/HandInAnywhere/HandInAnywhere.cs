using System;
using System.Runtime.CompilerServices;
using BepInEx;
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

        static Parts parts;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            parts.Start(HandIn, () => new Harmony(Id).Patch(
                Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "UpdateQuestVisualsAndText")),
                postfix: Parts.Patch(typeof(Plugin), "AfterLogUpdate")));
            Logger.LogInfo(Name + " loaded: " + parts.State(HandIn));
        }

        void Update() { parts.Tell(); }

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

        static void AddButton(QuestPanel panel, string quest)
        {
            var box = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            // Under the "Turn in to" line, in the panel's to-do column, left of Quest Guide's button.
            Place(box, panel.transform, new Vector2(184f, -36f), new Vector2(60f, 18f), new Vector2(0f, 0.5f));
            box.GetComponent<Image>().color = new Color(0.22f, 0.48f, 0.2f);
            box.GetComponent<Button>().onClick.AddListener(() => Click(quest));

            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            Place(label, box.transform, new Vector2(0f, 0f), new Vector2(60f, 18f), new Vector2(0.5f, 0.5f));
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = panel.questNameTMP.font;
            text.fontSize = 13f;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = "Hand in";
        }

        static void Place(GameObject what, Transform parent, Vector2 at, Vector2 size, Vector2 anchor)
        {
            var rect = what.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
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
            if (UIHandler.InventoryOpen) UIHandler.Instance.CloseInventory();
            npc.QuestReadyToTurnIn(name);
            npc.CompleteQuest();
        }
    }
}
