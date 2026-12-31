using System;
using System.Collections.Generic;
using System.Linq;
using I2.Loc;
using PSS;
using Shared;
using UnityEngine;
using Wish;

namespace GiftNotes
{
    // Beside a person: their gift from the bag or any chest, one they are known to like or something new.
    static class Giving
    {
        const int Choices = 4, Plenty = 5;
        const float Fresh = 3f;

        class Idea { internal int Item; internal string Taste; }

        class Ideas { internal float Until; internal List<Idea> All; }

        static Dictionary<string, Ideas> ideas = new Dictionary<string, Ideas>();
        static Func<HashSet<int>> spare;
        static bool lookedForSpare;

        internal static void Start()
        {
            Forget();
            lookedForSpare = false;
        }

        internal static void Forget() { ideas = new Dictionary<string, Ideas>(); }

        // The second line beside a person, null for none. The game asks for it several times a frame.
        internal static string Line(NPCAI npc)
        {
            var all = For(npc);
            return all.Count == 0 ? null : all[0].Taste == null ? "Give something new" : "Give a gift: " + Plugin.ItemName(all[0].Item);
        }

        static List<Idea> For(NPCAI npc)
        {
            if (!npc.Romanceable || npc.gaveGiftForDay || Plugin.Refuses(npc)) return new List<Idea>();
            Ideas known;
            if (!ideas.TryGetValue(npc.OriginalName, out known) || Time.unscaledTime >= known.Until)
                ideas[npc.OriginalName] = known = new Ideas { Until = Time.unscaledTime + Fresh, All = Find(npc.OriginalName) };
            return known.All;
        }

        static List<Idea> Find(string npc)
        {
            if (!SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Relationships.ContainsKey(npc)) return new List<Idea>();
            var liked = Plugin.Wants(Plugin.Known(), npc).Where(w => Plugin.Held(w.Key) > 0 && Plugin.ItemName(w.Key) != null).OrderByDescending(w => w.Value)
                .ThenByDescending(w => Plugin.Held(w.Key)).Take(Choices - 1).Select(w => new Idea { Item = w.Key, Taste = w.Value == Notes.Loves ? "loves" : "likes" }).ToList();
            return liked.Concat(New(npc).Take(Choices - liked.Count).Select(i => new Idea { Item = i })).ToList();
        }

        // What there is to spare and they never got: kinds they took well first, kinds they didn't last.
        static IEnumerable<int> New(string npc)
        {
            if (!lookedForSpare) spare = Others.Find<Func<HashSet<int>>>("ChestTerminal.Plugin", "Overstocked");
            lookedForSpare = true;
            var known = Plugin.Known();
            var told = Plugin.Told(known, npc);
            var kinds = new Dictionary<string, int>();
            foreach (var taste in new[] { Notes.Loves, Notes.Likes, Notes.Fine, Notes.Dislikes })
                foreach (var item in known.Given(npc, taste))
                {
                    int score;
                    kinds.TryGetValue(Kind(item), out score);
                    kinds[Kind(item)] = score + (taste >= Notes.Likes ? 2 : taste == Notes.Fine ? -1 : -2);
                }
            // Without the Chest Terminal nothing tells what is needed, so only what there is plenty of.
            var most = spare != null ? spare().ToList() : SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.Keys.Where(i => Plugin.Held(i) >= Plenty).ToList();
            return most.Where(i => !told.Contains(i) && Plugin.IsGift(i) && Plugin.ItemName(i) != null && Plugin.Held(i) > 0)
                .OrderByDescending(i => { int score; return kinds.TryGetValue(Kind(i), out score) ? score : 0; }).ThenByDescending(Plugin.Held).ThenBy(i => i);
        }

        static string Kind(int id)
        {
            ItemSellInfo item;
            if (!SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item)) return "";
            return item.isPotion ? "potion" : item.isGem ? "gem" : item.isForageable ? "forage" : item.isFruit ? "fruit" : item.isAnimalProduct ? "animal" : item.isArtisanryItem ? "artisan" : item.itemType.ToString();
        }

        internal static void Ask(NPCAI npc)
        {
            var talk = DialogueController.Instance;
            if (talk.DialogueOnGoing) return;
            Forget();
            var all = For(npc);
            if (all.Count == 0) return;
            var chosen = 0;
            var answers = new Dictionary<int, Response>();
            foreach (var idea in all)
            {
                var item = idea.Item;
                var text = Plugin.ItemName(item) + " (" + (idea.Taste ?? "new") + ", you have " + Plugin.Held(item) + ")";
                answers[answers.Count] = new Response { responseText = () => text, action = () => chosen = item };
            }
            answers[answers.Count] = new Response { responseText = () => ScriptLocalization.Quest_NotRightNow };
            talk.SetDialogueBustVisuals(npc);
            // Given once these words are gone, since what they answer needs the same box.
            talk.PushDialogue(new DialogueNode { dialogueText = new List<string> { "Which gift for " + npc.LocalizedActualNPCName + "?" }, responses = answers }, () => { if (chosen != 0) Plugin.TryGiving(() => Give(npc, chosen)); });
            Plugin.Stay(npc);
        }

        static void Give(NPCAI npc, int item)
        {
            Database.GetData<ItemData>(item, data => Plugin.TryGiving(() =>
            {
                if (!npc || npc.gaveGiftForDay) return;
                var taken = Supply.Take(item, 1);
                if (taken.Count == 0) return;
                try { npc.Gift(taken[0].item); }
                finally
                {
                    if (!npc.gaveGiftForDay) Supply.Land(taken);
                    Forget();
                }
                if (!npc.gaveGiftForDay) return;
                bool pleased;
                var answer = npc.GiftResponse(data, out pleased);
                DialogueController.Instance.SetDialogueBustVisuals(npc);
                DialogueController.Instance.PushDialogue(new DialogueNode { dialogueText = new List<string> { answer } }, null, true, true);
            }));
        }
    }
}
