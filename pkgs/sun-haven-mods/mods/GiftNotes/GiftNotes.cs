using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using TMPro;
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
        const string Celebrations = "showing birthdays";
        const string Staying = "people waiting for you";
        const string Round = "showing today's gifts";
        const string Handing = "giving from your chests";
        const string GuideName = "GiftNotesGuide", OwnedName = "GiftNotesOwned";

        // Wedding ring, love letter and memory potion: given for what they do, not for taste.
        static readonly HashSet<int> notGifts = new HashSet<int> { 6107, 502, 503 };
        // Objects at home that name what their owner can't stand; all others name what they like.
        static readonly HashSet<string> against = new HashSet<string> { "Anne.Examinable02", "Claude.Examinable04", "Donovan.Examinable05" };
        const int MostNames = 6;
        static readonly Regex named = new Regex("<color=[^>]*>(.*?)</color>");

        static Parts parts;
        static ConfigEntry<bool> birthdays, stay;
        static MethodInfo refuses;
        // Quest Guide's arrow, and whom it leads to now.
        static Func<string, string, string, string, float, float, bool> lead;
        static Func<string> leading;
        static Func<string, Func<List<string[]>>, bool> tour;
        static bool lookedForGuide;
        const string RoundOf = "Gift round";
        // The round as last worked out: the arrow asks four times a second.
        static List<string[]> stops;
        static float nextStops;
        static FieldInfo giftTable, panels, trackingPanel;
        static Notes notes;
        static string notesOf;
        static Dictionary<string, QuestTrackingDescription> cards;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            notes = null;
            notesOf = null;
            cards = new Dictionary<string, QuestTrackingDescription>();
            lookedForGuide = false;
            tour = null;
            nextStops = 0f;
            birthdays = Config.Bind("Birthdays", "Show birthdays", true,
                "On the birthday of someone you have met, a card among your tracked quests, until you gave them a gift.");
            Stock.Forget();
            parts.Start(Round, () => Farm.Read("chests.txt"));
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
            parts.Start(Round, () => Parts.Need(refuses));
            parts.Start(Handing, () =>
            {
                Parts.Need(refuses);
                Farm.Read("chests.txt");
                Giving.Start();
                harmony.Patch(Parts.Need(AccessTools.PropertyGetter(typeof(NPCAI), "InteractionPoint")), postfix: Parts.Patch(typeof(Plugin), "AfterPrompt"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(NPCAI), "Interact")), postfix: Parts.Patch(typeof(Plugin), "AfterInteract"));
            });
            stay = Config.Bind("People", "Wait for me", true,
                "Whoever you talk with or pick a gift for stands still meanwhile, and up to 10 seconds more while you stay beside them.");
            parts.Start(Staying, () =>
            {
                Waiting.Start();
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(NPCAI), "Interact")), postfix: Parts.Patch(typeof(Plugin), "AfterTalk"));
            });
            parts.Start(Celebrations, () =>
            {
                Parts.Need(giftTable);
                Parts.Need(refuses);
                trackingPanel = Parts.Need(AccessTools.DeclaredField(typeof(QuestList), "questTrackingPanel"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestList), "ResizeQuestTrackingPanel")), postfix: Parts.Patch(typeof(Plugin), "AfterTracker"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Noting) + ", " + parts.State(Hints) + ", " + parts.State(Showing) + ", " + parts.State(Round) + ", " + parts.State(Handing) + ", " + parts.State(Staying, stay.Value) + ", " + parts.State(Celebrations, birthdays.Value));
        }

        void Update()
        {
            parts.Tell();
            if (stay.Value) Try(Staying, Waiting.Tick);
        }

        static void AfterTalk(NPCAI __instance, int interactType) { if (interactType == 0 && __instance.watchingPlayer) Stay(__instance); }
        internal static void Stay(NPCAI npc) { if (stay.Value) Try(Staying, () => Waiting.Hold(npc)); }

        static void Try(string part, Action work)
        {
            if (parts.Off(part)) return;
            try { work(); }
            catch (Exception e) { parts.TurnOff(part, e); }
        }

        static void AfterGift(NPCAI __instance, ItemData item) { Try(Noting, () => NoteGift(__instance, item)); }
        static void AfterInspect(Inspectable __instance, int interactType) { Try(Hints, () => NoteHint(__instance, interactType)); }
        static void AfterPanels(Relationships __instance) { Try(Showing, () => ShowNotes(__instance)); }

        // The game answers its second key only where there is a second line.
        static void AfterPrompt(NPCAI __instance, InteractionInfo __result)
        {
            Try(Handing, () =>
            {
                var line = Giving.Line(__instance);
                if (line != null) __result.interactionText.Add(line);
            });
        }

        static void AfterInteract(NPCAI __instance, int interactType) { if (interactType == 1) TryGiving(() => Giving.Ask(__instance)); }
        internal static void TryGiving(Action work) { Try(Handing, work); }

        static void AfterTracker(QuestList __instance)
        {
            Try(Celebrations, () => ShowBirthdays(__instance));
            if (parts.Off(Celebrations)) RemoveCards(new List<string>(cards.Keys));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Notes Known()
        {
            var file = Parts.Beside("GiftNotes");
            if (notes != null && file == notesOf) return notes;
            notes = new Notes(file);
            notesOf = file;
            return notes;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void NoteGift(NPCAI npc, ItemData item)
        {
            var table = (NPCGiftTable)giftTable.GetValue(npc);
            if (!npc.Romanceable || !table || notGifts.Contains(item.id) || Refuses(npc)) return;
            Known().Gave(npc.OriginalName, item.id, table.GetGiftIncrease(item.id, item.hearts));
        }

        internal static bool Refuses(NPCAI npc) { return (bool)refuses.Invoke(npc, null); }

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
                Try(Round, () => ShowRound(panel.Value, npc));
            }
        }

        static void LookForGuide()
        {
            if (lookedForGuide) return;
            lookedForGuide = true;
            lead = Others.Find<Func<string, string, string, string, float, float, bool>>("QuestGuide.Plugin", "Lead");
            leading = Others.Find<Func<string>>("QuestGuide.Plugin", "Leading");
            tour = Others.Find<Func<string, Func<List<string[]>>, bool>>("QuestGuide.Plugin", "Tour");
        }

        // For What To Do: how many can still get a gift today, for how many of them there is something they like, and whether the round is under way. Null without Quest Guide.
        public static string[] GiftRound()
        {
            string[] round = null;
            Try(Round, () =>
            {
                LookForGuide();
                if (tour == null || leading == null) return;
                var all = Stops();
                round = new[] { all.Count.ToString(), all.Count(s => s[5] != "").ToString(), leading() == RoundOf ? "on" : "" };
            });
            return round;
        }

        // Past everyone who can still get a gift today, or the end of it. False when there is nothing to show it on.
        public static bool StartRound()
        {
            var shows = false;
            Try(Round, () =>
            {
                LookForGuide();
                shows = tour != null && tour(RoundOf, Stops);
            });
            return shows;
        }

        // Text, person, area, x, y and the gift. Each gift is counted once, for whoever likes it best.
        static List<string[]> Stops()
        {
            if (stops != null && Time.unscaledTime < nextStops) return stops;
            nextStops = Time.unscaledTime + 2f;
            var open = Open().ToList();
            var gifts = new Dictionary<string, int>();
            var used = new Dictionary<int, int>();
            foreach (var want in open.SelectMany(n => Wants(Known(), n.OriginalName).Select(w => new { Npc = n.OriginalName, Item = w.Key, Taste = w.Value })).OrderByDescending(w => w.Taste))
            {
                int gone;
                used.TryGetValue(want.Item, out gone);
                if (gifts.ContainsKey(want.Npc) || Held(want.Item) <= gone) continue;
                gifts[want.Npc] = want.Item;
                used[want.Item] = gone + 1;
            }
            return stops = open.Select(n =>
            {
                int item;
                var gift = gifts.TryGetValue(n.OriginalName, out item) ? ItemName(item) : null;
                return new[] { gift == null ? n.LocalizedActualNPCName + ": any gift, nothing known they like" : "Give " + n.LocalizedActualNPCName + " your " + gift, n.OriginalName, "", "0", "0", gift ?? "" };
            }).ToList();
        }

        // As close as they can be for now: the game lets no gift raise it, until they date or marry.
        static bool Full(NPCAI npc)
        {
            float hearts;
            return SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Relationships.TryGetValue(npc.OriginalName, out hearts) && hearts >= (npc.IsMarriedToPlayer() ? 100f : npc.IsDatingPlayer() ? 75f : 50f);
        }

        // Everyone met who can still get a gift today.
        static IEnumerable<NPCAI> Open()
        {
            return SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Relationships.Keys.ToList().Select(met => SingletonBehaviour<NPCManager>.Instance.GetRealNPC(met))
                .Where(npc => npc && npc.Romanceable && !npc.gaveGiftForDay && !Full(npc) && !Refuses(npc));
        }

        // Below the portrait and beside the game's own gift checkbox, for who can still get one today.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ShowRound(RelationshipPanel panel, NPCAI npc)
        {
            LookForGuide();
            var open = !npc.gaveGiftForDay && !Full(npc) && !Refuses(npc);
            var middle = new Vector2(0.5f, 0.5f);
            var owned = panel.transform.Find(OwnedName);
            if (open && !owned)
            {
                var text = Vanilla.Label(OwnedName, panel.transform, middle, new Vector2(52f, -48f), new Vector2(76f, 14f), panel.npcNameTMP, 11f);
                Vanilla.Cut(text);
                text.alignment = TextAlignmentOptions.MidlineLeft;
                owned = text.transform;
            }
            if (owned)
            {
                owned.gameObject.SetActive(open);
                owned.GetComponent<TextMeshProUGUI>().text = open ? string.Join(", ", Owned(npc.OriginalName).Take(1).Select(i => "<color=" + Vanilla.Green + ">" + i + "</color>").ToArray()) : "";
            }
            if (lead == null || leading == null) return;
            var title = "Gift for " + npc.LocalizedActualNPCName;
            var button = panel.transform.Find(GuideName);
            if (open && !button)
                button = Vanilla.Button(GuideName, panel.transform, middle, new Vector2(-62f, -47f), new Vector2(54f, 16f), panel.npcNameTMP, 12f,
                    () => Try(Round, () => lead(title, "Give them a gift", npc.OriginalName, null, 0f, 0f)), true);
            if (!button) return;
            button.gameObject.SetActive(open);
            button.Find("Label").GetComponent<TextMeshProUGUI>().text = leading() == title ? "Stop" : "Guide me";
        }

        // What they like, as far as known: by item, how much.
        internal static Dictionary<int, int> Wants(Notes known, string npc)
        {
            var wants = new Dictionary<int, int>();
            var journal = Journal(npc);
            foreach (var words in Words(known, npc, false).Concat(journal == null ? new string[0] : journal.Split(',')))
                foreach (var item in Names.Items(words)) wants[item] = Notes.Likes;
            // A gift given says it best.
            foreach (var taste in new[] { Notes.Likes, Notes.Loves })
                foreach (var item in known.Given(npc, taste)) wants[item] = taste;
            foreach (var taste in new[] { Notes.Fine, Notes.Dislikes })
                foreach (var item in known.Given(npc, taste)) wants.Remove(item);
            return wants;
        }

        // For Farm Rounds: whose birthday is today and still without a gift.
        public static List<string> Birthdays()
        {
            var names = new List<string>();
            Try(Celebrations, () => names = Celebrating().Select(n => n.LocalizedActualNPCName).ToList());
            return names;
        }

        // For What To Do, who can still get a gift today and has a birthday or something of theirs that they are known to like: name, name to show, that item or 0, "birthday" or nothing.
        public static List<string[]> Today()
        {
            var today = new List<string[]>();
            Try(Celebrations, () =>
            {
                var birthday = new HashSet<string>(Celebrating().Select(n => n.OriginalName));
                foreach (var npc in Open())
                {
                    var best = Wants(Known(), npc.OriginalName).Where(w => Held(w.Key) > 0).OrderByDescending(w => w.Value).Select(w => w.Key).FirstOrDefault();
                    if (best > 0 || birthday.Contains(npc.OriginalName)) today.Add(new[] { npc.OriginalName, npc.LocalizedActualNPCName, best.ToString(), birthday.Contains(npc.OriginalName) ? "birthday" : "" });
                }
            });
            return today;
        }

        // By item, who likes it, those who can still get a gift today first. For Item Marks and Chest Terminal, which look it up by name.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static Dictionary<int, string> LikedBy()
        {
            var likers = new Dictionary<int, List<KeyValuePair<int, string>>>();
            if (!Player.Instance || !SingletonBehaviour<NPCManager>.Instance) return new Dictionary<int, string>();
            foreach (var met in SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Relationships.Keys)
            {
                var npc = SingletonBehaviour<NPCManager>.Instance.GetRealNPC(met);
                if (!npc || !npc.Romanceable || Full(npc)) continue;
                foreach (var want in Wants(Known(), met))
                {
                    var name = npc.LocalizedActualNPCName + (want.Value == Notes.Loves ? " (loves)" : " (likes)");
                    List<KeyValuePair<int, string>> all;
                    if (!likers.TryGetValue(want.Key, out all)) all = likers[want.Key] = new List<KeyValuePair<int, string>>();
                    all.Add(new KeyValuePair<int, string>(want.Value - (npc.gaveGiftForDay ? 10 : 0), npc.gaveGiftForDay ? "<color=#8C8C8C>" + name + "</color>" : name));
                }
            }
            return likers.ToDictionary(l => l.Key, l =>
                string.Join(", ", l.Value.OrderByDescending(n => n.Key).Select(n => n.Value).Take(MostNames).ToArray()) + (l.Value.Count > MostNames ? " and " + (l.Value.Count - MostNames) + " more" : ""));
        }

        static IEnumerable<string> Owned(string npc)
        {
            return Wants(Known(), npc).Where(w => Held(w.Key) > 0).OrderByDescending(w => w.Value).Select(w => ItemName(w.Key)).Where(n => n != null).Distinct();
        }

        internal static int Held(int item)
        {
            return Player.Instance.Inventory.GetAmount(item) + Stock.InChests(item).Sum(c => c.Value);
        }

        // What is in the bag and no gift or hint has told about yet.
        static IEnumerable<string> Untried(Notes known, string npc)
        {
            var bag = Player.Instance.Inventory.Items;
            if (bag == null) return new string[0];
            var told = Told(known, npc);
            return bag.Where(s => s.amount > 0).Select(s => s.id).Distinct().Where(i => !told.Contains(i) && IsGift(i)).Select(ItemName).Take(MostNames);
        }

        // What a gift or hint has told about.
        internal static HashSet<int> Told(Notes known, string npc)
        {
            return new HashSet<int>(new[] { Notes.Loves, Notes.Likes, Notes.Fine, Notes.Dislikes }.SelectMany(t => known.Given(npc, t))
                .Concat(Wants(known, npc).Keys).Concat(Words(known, npc, true).SelectMany(Names.Items)));
        }

        internal static bool IsGift(int id)
        {
            ItemSellInfo item;
            return !notGifts.Contains(id) && SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item)
                && item.itemType != ItemType.Tool && item.itemType != ItemType.WateringCan && item.itemType != ItemType.Animal && item.itemType != ItemType.Pet
                && (item.sellPrice > 0f || item.orbSellPrice > 0f || item.ticketSellPrice > 0f);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Describe(string npc)
        {
            var known = Known();
            var lines = new List<string>();
            Line(lines, "You have for them", Owned(npc));
            Line(lines, "Loves", Items(known, npc, Notes.Loves));
            Line(lines, "Likes", Items(known, npc, Notes.Likes));
            Line(lines, "Okay with", Items(known, npc, Notes.Fine));
            Line(lines, "Dislikes", Items(known, npc, Notes.Dislikes).Concat(Words(known, npc, true)).Distinct());
            var journal = Journal(npc);
            if (journal != null) Line(lines, "From their journal", new[] { journal });
            Line(lines, "Seen at their home", Words(known, npc, false));
            if (lines.Count == 0) lines.Add("Nothing known yet. Give a gift, or look around their home.");
            Line(lines, "Not tried yet, in your bag", Untried(known, npc));
            return string.Join("\n", lines.ToArray());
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

        internal static string ItemName(int id)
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
            // What another mod has added is in here too.
            var top = list.sizeDelta.y;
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
                if (!npc || !npc.Romanceable || npc.gaveGiftForDay || !met.ContainsKey(npc.OriginalName) || Full(npc)) return false;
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
