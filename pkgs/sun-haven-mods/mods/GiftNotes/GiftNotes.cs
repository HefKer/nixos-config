using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace GiftNotes
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.giftnotes";
        public const string Name = "Gift Notes";

        const string Noting = "noting gifts";
        const string Hints = "noting hints";
        const string Showing = "showing the notes";
        const string Birthdays = "showing birthdays";

        // Wedding ring, love letter and memory potion: given for what they do, not for taste.
        static readonly HashSet<int> notGifts = new HashSet<int> { 6107, 502, 503 };
        // Objects at home that name what their owner can't stand; all others name what they like.
        static readonly HashSet<string> against = new HashSet<string> { "Anne.Examinable02", "Claude.Examinable04", "Donovan.Examinable05" };
        static readonly Regex named = new Regex("<color=[^>]*>(.*?)</color>");

        static Parts parts;
        static ConfigEntry<bool> birthdays;
        static MethodInfo refuses;
        static FieldInfo giftTable, panels, trackingPanel, trackingHeight;
        static Notes notes;
        static string notesOf;
        static Dictionary<string, QuestTrackingDescription> cards;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            notes = null;
            notesOf = null;
            cards = new Dictionary<string, QuestTrackingDescription>();
            birthdays = Config.Bind("Birthdays", "Show birthdays", true,
                "On the birthday of someone you have met, a card among your tracked quests, until you gave them a gift.");
            var harmony = new Harmony(Id);
            parts.Start(Noting, () =>
            {
                giftTable = Parts.Need(AccessTools.DeclaredField(typeof(NPCAI), "giftTable"));
                refuses = Parts.Need(AccessTools.DeclaredMethod(typeof(NPCAI), "CheckRejectGift"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(NPCAI), "GiftResponse")), postfix: Parts.Patch(typeof(Plugin), "AfterGift"));
            });
            parts.Start(Hints, () =>
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Inspectable), "Interact")), postfix: Parts.Patch(typeof(Plugin), "AfterInspect")));
            parts.Start(Showing, () =>
            {
                panels = Parts.Need(AccessTools.DeclaredField(typeof(Relationships), "relationshipPanels"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Relationships), "SetupRelationshipPanel")), postfix: Parts.Patch(typeof(Plugin), "AfterPanels"));
            });
            parts.Start(Birthdays, () =>
            {
                Parts.Need(giftTable);
                Parts.Need(refuses);
                trackingPanel = Parts.Need(AccessTools.DeclaredField(typeof(QuestList), "questTrackingPanel"));
                trackingHeight = Parts.Need(AccessTools.DeclaredField(typeof(QuestList), "yPosition"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "ResizeQuestTrackingPanel")), postfix: Parts.Patch(typeof(Plugin), "AfterTracker"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Noting) + ", " + parts.State(Hints) + ", " + parts.State(Showing) + ", " + parts.State(Birthdays, birthdays.Value));
        }

        void Update() { parts.Tell(); }

        static void Try(string part, Action work)
        {
            if (parts.Off(part)) return;
            try { work(); }
            catch (Exception e) { parts.TurnOff(part, e); }
        }

        static void AfterGift(NPCAI __instance, ItemData item) { Try(Noting, () => NoteGift(__instance, item)); }
        static void AfterInspect(Inspectable __instance, int interactType) { Try(Hints, () => NoteHint(__instance, interactType)); }
        static void AfterPanels(Relationships __instance) { Try(Showing, () => ShowNotes(__instance)); }

        static void AfterTracker(QuestList __instance)
        {
            Try(Birthdays, () => ShowBirthdays(__instance));
            if (parts.Off(Birthdays)) RemoveCards(new List<string>(cards.Keys));
        }

        // Beside the saves, so every profile reads the same notes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static Notes Known()
        {
            var save = SingletonBehaviour<GameSave>.Instance.CurrentSave;
            var name = string.IsNullOrWhiteSpace(save.fileName) ? save.characterData.characterName : Path.GetFileNameWithoutExtension(save.fileName);
            if (notes != null && name == notesOf) return notes;
            var file = string.Join("_", name.Split(Path.GetInvalidFileNameChars())) + ".txt";
            notes = new Notes(Path.Combine(Path.Combine(Application.persistentDataPath, "GiftNotes"), file));
            notesOf = name;
            return notes;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void NoteGift(NPCAI npc, ItemData item)
        {
            var table = (NPCGiftTable)giftTable.GetValue(npc);
            if (!npc.Romanceable || !table || notGifts.Contains(item.id) || Refuses(npc)) return;
            Known().Gave(npc.OriginalName, item.id, table.GetGiftIncrease(item.id, item.hearts));
        }

        static bool Refuses(NPCAI npc) { return (bool)refuses.Invoke(npc, null); }

        // A journal isn't noted: the game itself remembers which ones were read.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void NoteHint(Inspectable what, int interactType)
        {
            var key = what.keyInspectionText;
            if (interactType != 0 || string.IsNullOrEmpty(key) || what is MagazineInspectable || !named.IsMatch(what.inspectionText ?? "")) return;
            var dot = key.IndexOf(".Examinable", StringComparison.Ordinal);
            if (dot <= 0) return;
            var npc = SingletonBehaviour<NPCManager>.Instance.GetRealNPC(key.Substring(0, dot));
            if (npc && npc.Romanceable) Known().Read(key);
        }

        // The portrait in the game's relationships tab gets the game's own tooltip.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowNotes(Relationships tab)
        {
            foreach (var panel in (Dictionary<string, RelationshipPanel>)panels.GetValue(tab))
            {
                var npc = SingletonBehaviour<NPCManager>.Instance.GetRealNPC(panel.Key);
                if (!npc || !panel.Value) continue;
                var portrait = panel.Value.npcImage.gameObject;
                var popup = portrait.GetComponent<Popup>();
                if (!popup) popup = portrait.AddComponent<Popup>();
                popup.text = "Gifts for " + npc.LocalizedActualNPCName;
                popup.description = Describe(panel.Key);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Describe(string npc)
        {
            var known = Known();
            var lines = new List<string>();
            Line(lines, "Loves", Items(known, npc, Notes.Loves));
            Line(lines, "Likes", Items(known, npc, Notes.Likes));
            Line(lines, "Okay with", Items(known, npc, Notes.Fine));
            Line(lines, "Dislikes", Items(known, npc, Notes.Dislikes).Concat(Words(known, npc, true)).Distinct());
            var journal = Journal(npc);
            if (journal != null) Line(lines, "From their journal", new[] { journal });
            Line(lines, "Seen at their home", Words(known, npc, false));
            return lines.Count > 0 ? string.Join("\n", lines.ToArray()) : "Nothing known yet. Give a gift, or look around their home.";
        }

        static void Line(List<string> lines, string title, IEnumerable<string> what)
        {
            var all = string.Join(", ", what.ToArray());
            if (all != "") lines.Add("<color=#FFFFFF>" + title + ":</color> " + all);
        }

        static IEnumerable<string> Items(Notes known, string npc, int taste)
        {
            return known.Given(npc, taste).Select(ItemName).Where(n => n != null).OrderBy(n => n);
        }

        static string ItemName(int id)
        {
            ItemSellInfo item;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item) ? LocalizeText.TranslateText(item.keyName, item.name) : null;
        }

        // The list the game itself unlocks with the journal.
        static string Journal(string npc)
        {
            if (!SingletonBehaviour<GameSave>.Instance.GetProgressBoolCharacter(npc + "Magazine")) return null;
            var key = "RNPC." + npc + ".Likes";
            var text = LocalizeText.TranslateText(key);
            return string.IsNullOrWhiteSpace(text) || text == key ? null : text;
        }

        // The game colours the things a text hints at.
        static IEnumerable<string> Words(Notes known, string npc, bool disliked)
        {
            return known.Hints(npc).Where(h => against.Contains(h) == disliked)
                .SelectMany(h => named.Matches(LocalizeText.TranslateText(h)).Cast<Match>())
                .Select(m => m.Groups[1].Value.Trim(' ', '.', ',', '!')).Distinct();
        }

        // Above the tracked quests, laid out as the game does each of those; the game redoes the list twice a second.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowBirthdays(QuestList log)
        {
            var today = birthdays.Value ? Celebrating() : new List<NPCAI>();
            RemoveCards(cards.Where(c => !c.Value || today.TrueForAll(n => n.OriginalName != c.Key)).Select(c => c.Key).ToList());
            var list = (RectTransform)(Transform)trackingPanel.GetValue(log);
            if (today.Count == 0 || !list) return;
            var top = (float)trackingHeight.GetValue(log);
            foreach (var npc in today)
            {
                QuestTrackingDescription card;
                if (!cards.TryGetValue(npc.OriginalName, out card))
                {
                    card = NewCard(log, list, npc);
                    if (!card) return;
                    cards[npc.OriginalName] = card;
                }
                var text = card.questDescription;
                text.text = "- Give them a gift today" + Ideas(npc.OriginalName);
                text.ForceMeshUpdate();
                var rect = card.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(130f, text.GetRenderedValues().y + 20f);
                var body = text.transform.parent.GetComponent<RectTransform>();
                body.offsetMax = new Vector2(body.offsetMax.x, -20f);
                body.offsetMin = new Vector2(body.offsetMax.x, 0f);
                rect.anchoredPosition = new Vector2(67f, top + rect.sizeDelta.y / 2f);
                top += rect.sizeDelta.y + 6f;
            }
            list.sizeDelta = new Vector2(list.sizeDelta.x, top);
        }

        static List<NPCAI> Celebrating()
        {
            var met = SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Relationships;
            var season = SingletonBehaviour<DayCycle>.Instance.Season;
            return SingletonBehaviour<NPCManager>.Instance._npcs.Values.Where(npc =>
            {
                if (!npc || !npc.Romanceable || npc.gaveGiftForDay || !met.ContainsKey(npc.OriginalName)) return false;
                var table = (NPCGiftTable)giftTable.GetValue(npc);
                return table && table.birthMonth == season && table.birthDay == DayCycle.MonthDay && !Refuses(npc);
            }).ToList();
        }

        // A copy of a tracked quest's card. Without a quest the game hides the whole list.
        static QuestTrackingDescription NewCard(QuestList log, Transform list, NPCAI npc)
        {
            var tracked = log.questLog.Values.Select(q => q.questTrackingDescription).FirstOrDefault(d => d);
            if (!tracked) return null;
            var card = UnityEngine.Object.Instantiate(tracked, list);
            card.gameObject.name = "Birthday";
            card.gameObject.SetActive(true);
            // It has no quest for a click to open.
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            card.questName.text = npc.LocalizedActualNPCName + "'s birthday";
            card.questImage.sprite = Present.Sprite;
            card.questImage.SetNativeSize();
            return card;
        }

        static string Ideas(string npc)
        {
            var known = Known();
            var ideas = Items(known, npc, Notes.Loves).Concat(Items(known, npc, Notes.Likes)).Concat(Words(known, npc, false)).Distinct().Take(3).ToList();
            var journal = Journal(npc);
            if (ideas.Count == 0 && journal != null) ideas = journal.Split(',').Take(3).Select(w => w.Trim()).ToList();
            return ideas.Count == 0 ? "" : "\n- Likes " + string.Join(", ", ideas.ToArray());
        }

        static void RemoveCards(List<string> gone)
        {
            foreach (var npc in gone)
            {
                if (cards[npc]) UnityEngine.Object.Destroy(cards[npc].gameObject);
                cards.Remove(npc);
            }
        }
    }
}
