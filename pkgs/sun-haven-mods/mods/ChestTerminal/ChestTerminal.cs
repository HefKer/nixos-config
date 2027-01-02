using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace ChestTerminal
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.chestterminal";
        public const string Name = "Chest Terminal";

        // It writes to the save, so it stands or falls as a whole.
        const string Whole = "the terminal";
        const string Earning = "the money report";

        static Parts parts;
        internal static ConfigEntry<bool> SellToo, MorningMoney;
        internal static ConfigEntry<int> Supplies, ForCrafting, Goal, OrbGoal, TicketGoal;
        static HashSet<int> over = new HashSet<int>();
        static float nextOver;

        void Awake()
        {
            nextOver = 0f;
            parts = new Parts(Name, Logger);
            SellToo = Config.Bind("Stash", "Sell overstock when I stash", false,
                "The terminal's Stash button also sends what your chests hold more of than to keep to the shipping portal. Off: only what is over in your bag, and from the chests while you have less gold, orbs or tickets than the goals below. The switch in the terminal changes this.");
            Supplies = Config.Bind("Stash", "Food to carry", 20, "The terminal's Stash button leaves this many of your best mana food and of your best health food in your bag, and fills up from your chests. 0: none.");
            ForCrafting = Config.Bind("Stash", "Kept for crafting", 50, "Of anything a recipe somewhere takes, this many are kept beyond what is already asked for, before the rest counts as overstock to sell. Of crops, forage, fish and food at most 10.");
            Goal = Config.Bind("Stash", "Gold goal", 10000, "While you have less gold than this, what waits in the shipping portal included, the Stash button also sells from your chests what is over the amount to keep, starting with what you have most of, until the goal is met. 0: never.");
            OrbGoal = Config.Bind("Stash", "Orb goal", 1000, "The same for mana orbs, from what sells for those.");
            TicketGoal = Config.Bind("Stash", "Ticket goal", 1000, "The same for tickets, from what sells for those.");
            MorningMoney = Config.Bind("Money", "Report each morning", true, "Each morning a message says what came in the day before, what earned most, and how far your goals are.");
            parts.Start(Whole, () =>
            {
                Keep.Start();
                Portal.Start();
                Moves.Start();
                Museum.Start();
                Ideas.Forget();
                Window.Start();
                var open = Parts.Need(AccessTools.DeclaredMethod(typeof(Chest), "Interact"));
                var rename = Parts.Need(AccessTools.DeclaredMethod(typeof(Chest), "SetChestNameAndUpdate"));
                var move = Parts.Need(AccessTools.DeclaredMethod(typeof(ItemIcon), "MoveBetweenActionBar"));
                var harmony = new Harmony(Id);
                harmony.Patch(open, postfix: Parts.Patch(typeof(Plugin), "AfterChest"));
                harmony.Patch(rename, postfix: Parts.Patch(typeof(Plugin), "AfterChest"));
                harmony.Patch(move, Parts.Patch(typeof(Plugin), "BeforeMove"));
            });
            parts.Start(Earning, () => Money.Start(new Harmony(Id)));
            Logger.LogInfo(Name + " loaded: " + parts.State(Whole) + ", " + parts.State(Earning, MorningMoney.Value));
        }

        void Update()
        {
            parts.Tell();
            Try(Window.Tick);
        }

        static void AfterChest(Chest __instance) { Try(() => Window.Look(__instance)); }

        // The game would move it into the terminal's own slots, which don't show.
        static bool BeforeMove(ItemIcon __instance)
        {
            var done = false;
            Try(() => done = Window.PutAway(__instance));
            return !done;
        }

        static void BeforeMorning() { TryMoney(() => Money.Morning(MorningMoney.Value)); }

        // It only reads, so the terminal goes on without it.
        static void TryMoney(Action action)
        {
            if (parts.Off(Earning)) return;
            try { action(); }
            catch (Exception e) { parts.TurnOff(Earning, e); }
        }

        // For What To Do: what came in, as a title and a line below it. Null while nothing did.
        public static string[] Earnings()
        {
            string[] report = null;
            TryMoney(() => report = Money.Report());
            return report;
        }

        // For Crafting Book: what is worth making now, as recipe, how often and why.
        public static List<string[]> WorthMaking()
        {
            var ideas = new List<string[]>();
            Try(() => ideas = new List<string[]>(ChestTerminal.Ideas.All()));
            return ideas;
        }

        internal static void Try(Action action)
        {
            if (parts.Off(Whole)) return;
            try { action(); }
            catch (Exception e)
            {
                parts.TurnOff(Whole, e);
                over = new HashSet<int>();
                try { Window.Leave(); }
                catch (Exception) { }
            }
        }

        // For Item Marks, which looks both up by name: what the tooltip says about keeping an item, null for nothing.
        public static string KeepLine(int id)
        {
            string line = null;
            Try(() => line = Line(id));
            return line;
        }

        // The kinds a storage chest can be named after that take it.
        public static string KindLine(int id)
        {
            var kinds = parts.Off(Whole) ? new List<string>() : Storage.Of(id);
            return kinds.Count == 0 ? null : string.Join(", ", kinds.ToArray());
        }

        // For Item Marks: the dishes not eaten yet that this goes into, null for none.
        public static string DishLine(int id)
        {
            string line = null;
            Try(() => line = Keep.Dish(id));
            return line;
        }

        // For What To Do: how many of an item are over what to keep.
        public static int Spare(int id)
        {
            var spare = 0;
            Try(() => spare = Keep.Over(id));
            return spare;
        }

        // For What To Do: the recipes of tools and gear better than what the player has.
        public static List<string> Upgrades()
        {
            var better = new List<string>();
            Try(() => better = Keep.Better());
            return better;
        }

        // For Item Marks: what those and missing stations take.
        public static Dictionary<int, int> GearNeeds()
        {
            var needs = new Dictionary<int, int>();
            Try(() => needs = Keep.ForGear);
            return needs;
        }

        // For Farm Rounds: what lies in a shipping portal although a quest, the museum, the first bite or something still to craft asks for it, with how many.
        public static List<string> Regrets()
        {
            var lines = new List<string>();
            Try(() => lines = Portal.Held().Select(h => new KeyValuePair<int, int>(h.Key, Keep.Short(h.Key, h.Value))).Where(h => h.Value > 0).Select(h => h.Value + " " + Moves.Name(h.Key)).ToList());
            return lines;
        }

        // The items there are more of than to keep.
        public static HashSet<int> Overstocked()
        {
            if (parts.Off(Whole)) return new HashSet<int>();
            Try(Recount);
            return over;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Line(int id)
        {
            if (!Keep.CanSell(id)) return null;
            var keep = Keep.Amount(id);
            if (keep == Keep.Never) return "<b>Never sell</b>";
            var over = Keep.Over(id);
            var better = over > 0 ? WorthMore.Better(id) : null;
            var why = Keep.Why(id);
            var sold = Moves.SoldToday(id);
            var dish = Keep.Dish(id);
            var plan = Keep.ByHand(id) ? null : Plans.For(id);
            return "<b>Keep:</b> " + keep + (why == "" ? "" : " (" + why + ")") + (over > 0 ? ", <color=" + Vanilla.Green + ">" + over + " to spare</color>" : "") + (plan == null ? "" : "\n<b>To craft:</b> " + plan) + (better == null ? "" : "\n<b>Worth more as</b> " + better) + (dish == null ? "" : "\n<b>Makes</b> " + dish + ", not eaten yet") + (sold == 0 ? "" : "\n<b>Sold today:</b> " + sold + ", over the amount to keep");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Recount()
        {
            // A count takes long enough to feel, and its coins are looked at in the bag.
            if (Time.unscaledTime < nextOver || !UIHandler.InventoryOpen) return;
            nextOver = Time.unscaledTime + 4f;
            over = new HashSet<int>(Keep.Held().Where(i => Keep.Overstock(i) > 0));
        }
    }
}
