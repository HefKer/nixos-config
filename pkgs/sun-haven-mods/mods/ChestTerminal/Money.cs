using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Shared;
using Wish;

namespace ChestTerminal
{
    // What came in each day, from the list behind the game's own end of day screen, and what earned most this week.
    static class Money
    {
        class Sale
        {
            internal int Day, Item, Amount, Paid;
            internal GoldType Coin;
        }

        const int Week = 7, Most = 3;

        static List<Sale> sales;
        static string file;

        internal static void Start(Harmony harmony)
        {
            sales = new List<Sale>();
            file = null;
            harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(EndOfDayScreen), "ResetCurrencySources")), Parts.Patch(typeof(Plugin), "BeforeMorning"));
        }

        // The night is over and the game is about to forget the day's list.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Morning(bool tell)
        {
            Load();
            var day = DayCycle.Day;
            // A day played again counts once.
            sales.RemoveAll(s => s.Day >= day || s.Day <= day - Week);
            // Everything that isn't sold goods, as one.
            sales.AddRange((SingletonBehaviour<GameSave>.Instance.CurrentWorld.currencySources ?? new List<CurrencySource>()).Where(s => s.currencyAmount > 0).GroupBy(s => new { s.goldType, item = s.source == MoneySource.ShippingPortal && Goods(s.item) ? s.item : 0 })
                .Select(g => new Sale { Day = day, Coin = g.Key.goldType, Item = g.Key.item, Amount = g.Sum(s => s.itemInStack), Paid = g.Sum(s => s.currencyAmount) }));
            Save();
            if (!tell || sales.All(s => s.Day != day)) return;
            var best = Best(s => s.Day == day, 1);
            Tell("Yesterday: " + Total(s => s.Day == day) + (best == "" ? "" : ", most from " + best));
            var goal = Goal();
            if (goal != "") Tell(goal);
        }

        static bool Goods(int id) { return SingletonBehaviour<ItemInfoDatabase>.Instance.allItemSellInfos.ContainsKey(id); }
        static void Tell(string text) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(text); }

        // A title and what is behind it, null while there is nothing to tell.
        internal static string[] Report()
        {
            Load();
            var today = DayCycle.Day;
            var known = sales.Where(s => s.Day <= today && s.Day > today - Week).ToList();
            if (known.Count == 0) return null;
            var last = known.Max(s => s.Day);
            var best = Best(s => known.Contains(s), Most);
            return new[] { (last == today ? "Yesterday: " : "Last sales: ") + Total(s => s.Day == last), "Last " + Week + " days: " + Total(known.Contains) + (best == "" ? "" : ", most from " + best) + ". " + Goal() };
        }

        static string Total(Func<Sale, bool> which)
        {
            Func<GoldType, int> of = coin => sales.Where(s => s.Coin == coin && which(s)).Sum(s => s.Paid);
            return Moves.Price(of(GoldType.Gold), of(GoldType.Tickets), of(GoldType.Orbs));
        }

        // In gold, where there is any.
        static string Best(Func<Sale, bool> which, int most)
        {
            var goods = sales.Where(s => s.Item > 0 && which(s)).ToList();
            if (goods.Any(s => s.Coin == GoldType.Gold)) goods.RemoveAll(s => s.Coin != GoldType.Gold);
            return string.Join(", ", goods.GroupBy(s => s.Item).OrderByDescending(g => g.Sum(s => s.Paid)).Take(most).Select(g => Moves.Name(g.Key) + " (" + Moves.Number(g.Sum(s => s.Paid)) + ")").ToArray());
        }

        static string Goal()
        {
            if (Plugin.Goal.Value <= 0 && Plugin.OrbGoal.Value <= 0 && Plugin.TicketGoal.Value <= 0) return "";
            var missing = Moves.Price(Plugin.Goal.Value - GameSave.Coins, Plugin.TicketGoal.Value - GameSave.Tickets, Plugin.OrbGoal.Value - GameSave.Orbs);
            return missing == "" ? "Your money goals are met." : "To your goals: " + missing + " to go.";
        }

        static void Load()
        {
            var now = Parts.Beside("ChestTerminalMoney");
            if (now == file) return;
            sales = new List<Sale>();
            foreach (var line in File.Exists(now) ? File.ReadAllLines(now) : new string[0])
            {
                var n = new int[5];
                var f = line.Split('\t');
                if (f.Length == 5 && f.Select((t, i) => int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out n[i])).ToList().All(ok => ok)) sales.Add(new Sale { Day = n[0], Coin = (GoldType)n[1], Item = n[2], Amount = n[3], Paid = n[4] });
            }
            file = now;
        }

        static void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file, sales.Select(s => string.Join("\t", new[] { s.Day, (int)s.Coin, s.Item, s.Amount, s.Paid }.Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray())).ToArray());
        }
    }
}
