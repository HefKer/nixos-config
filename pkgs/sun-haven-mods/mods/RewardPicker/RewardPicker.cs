using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using Wish;

namespace RewardPicker
{
    // A quest's choice of rewards is made for the player, unless one of them is a matter of taste.
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.rewardpicker";
        public const string Name = "Reward Picker";

        const string Picking = "picking quest rewards";
        const int Coins = 60000, Orbs = 60001, Tickets = 60002, Mana = 60007, Health = 60009, Doubloons = 60014, Token = 18013;
        static readonly int[] stats = { Health, Mana };
        static readonly int[] money = { Coins, Orbs, Tickets, Doubloons, Token };
        static readonly Dictionary<int, ProfessionType> skills = new Dictionary<int, ProfessionType>
        {
            { 60003, ProfessionType.Combat }, { 60004, ProfessionType.Farming }, { 60005, ProfessionType.Exploration }, { 60006, ProfessionType.Mining }, { 60008, ProfessionType.Fishing },
        };

        static Parts parts;
        static ConfigEntry<bool> on;
        static FieldInfo choices, sure;
        // Arenas, the museum and cutscenes use the same window, and keep it.
        static int completing;
        static Func<Dictionary<int, int>> missing;
        static Func<int, string> dishLine;
        static bool looked;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            completing = 0;
            looked = false;
            on = Config.Bind("Quests", "Pick rewards", true, "Where a quest lets you choose, this takes what you still need, else bonus health or mana, else experience for your lowest skill, else money. Gear, pets, cosmetics and other rare things are still yours to choose.");
            parts.Start(Picking, () =>
            {
                Recipes.Read("recipes.txt");
                Stock.Forget();
                choices = Parts.Need(AccessTools.DeclaredField(typeof(QuestRewards), "questChoiceRewards"));
                sure = Parts.Need(AccessTools.DeclaredField(typeof(QuestRewards), "questGuaranteedRewards"));
                var harmony = new Harmony(Id);
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Quest), "CompleteQuest")), Parts.Patch(typeof(Plugin), "BeforeQuest"), finalizer: Parts.Patch(typeof(Plugin), "AfterQuest"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(QuestRewards), "EnableRewardsPopup")), Parts.Patch(typeof(Plugin), "BeforeWindow"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Picking, on.Value));
        }

        void Update() { parts.Tell(); }

        // For Hand In Anywhere: whether a quest with these to choose from ends without its window.
        public static bool Decides(List<SerializedItemDataAmount> offered)
        {
            if (!on.Value || parts.Off(Picking)) return false;
            try { return offered.Count > 0 && Best(offered) != null; }
            catch (Exception e) { parts.TurnOff(Picking, e); }
            return false;
        }

        static void BeforeQuest() { completing++; }

        static void AfterQuest() { completing--; }

        // The pick joins what the quest gives anyway, and the game hands it all over as if accepted.
        static bool BeforeWindow(QuestRewards __instance)
        {
            if (completing == 0 || !on.Value || parts.Off(Picking)) return true;
            try
            {
                if (!Pick(__instance)) return true;
            }
            catch (Exception e)
            {
                parts.TurnOff(Picking, e);
                return true;
            }
            // Not in the try: the window must not open for rewards already given.
            __instance.AcceptRewards();
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Pick(QuestRewards window)
        {
            var offered = (List<SerializedItemDataAmount>)choices.GetValue(window);
            // Nothing to choose: as the game does it.
            if (offered == null || offered.Count == 0) return false;
            var pick = Best(offered);
            if (pick == null) return false;
            AudioManager.Instance.PlayAudio(SingletonBehaviour<Prefabs>.Instance.questCompleteSound, 0.4f);
            if (offered.Count > 1) SingletonBehaviour<NotificationStack>.Instance.SendNotification("Picked " + Named(pick.id) + " over " + string.Join(", ", offered.Where(o => o != pick).Select(o => Named(o.id)).ToArray()), pick.id, pick.amount);
            // A list of its own: the quest keeps its.
            sure.SetValue(window, ((List<SerializedItemDataAmount>)sure.GetValue(window) ?? new List<SerializedItemDataAmount>()).Concat(new[] { pick }).ToList());
            return true;
        }

        // Null to leave it to the player.
        static SerializedItemDataAmount Best(List<SerializedItemDataAmount> offered)
        {
            if (!offered.All(o => stats.Contains(o.id) || money.Contains(o.id) || skills.ContainsKey(o.id) || Recipes.Loose.Contains(o.id) || Recipes.Seeds.ContainsKey(o.id))) return null;
            if (!looked)
            {
                missing = Others.Find<Func<Dictionary<int, int>>>("ItemMarks.Plugin", "Missing");
                dishLine = Others.Find<Func<int, string>>("ChestTerminal.Plugin", "DishLine");
            }
            looked = true;
            var lacks = missing == null ? new Dictionary<int, int>() : missing();
            var levels = SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Professions;
            return offered.FirstOrDefault(o => o.id < Coins && Needed(o.id, lacks))
                ?? stats.Select(s => offered.Find(o => o.id == s)).FirstOrDefault(o => o != null)
                ?? offered.Where(o => skills.ContainsKey(o.id)).OrderBy(o => levels[skills[o.id]].level).FirstOrDefault()
                ?? money.Select(m => offered.Find(o => o.id == m)).FirstOrDefault(o => o != null)
                ?? (offered.Count == 1 ? offered[0] : null);
        }

        // By a quest, the museum or better gear, or for a first taste.
        static bool Needed(int id, Dictionary<int, int> lacks)
        {
            if (lacks.ContainsKey(id)) return true;
            if (Player.Instance.Inventory.GetAmount(id) > 0 || Stock.InChests(id).Count > 0) return false;
            return Recipes.Uneaten(id) || dishLine != null && dishLine(id) != null;
        }

        static string Named(int id)
        {
            ItemSellInfo item;
            return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.TryGetValue(id, out item) ? LocalizeText.TranslateText(item.keyName, item.name) : "a reward";
        }
    }
}
