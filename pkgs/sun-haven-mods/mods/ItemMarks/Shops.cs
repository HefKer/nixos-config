using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Shared;
using UnityEngine;
using Wish;

namespace ItemMarks
{
    // In a shop's list: how many of an item are still missing, and what a seed bought there earns.
    static class Shops
    {
        internal enum Coin { Gold, Orbs, Tickets, Other }

        internal class Offer
        {
            internal BuyableItem Row;
            internal int Id, Missing, Affords, Days;
            internal bool IsSeed, Ripens;
            internal Coin Paid, Earned;
            internal float Earns;
            internal bool Best;
        }

        const float LookEvery = 0.5f;
        const int NoLimit = 9999;
        static readonly string[] pictures = { " <sprite=\"gold_icon\" index=0>", " <sprite=\"orb_icon\" index=0>", " <sprite=\"ticket_icon\" index=0>", "" };

        // The rows on screen since the last look.
        static readonly HashSet<BuyableItem> rows = new HashSet<BuyableItem>();
        static List<Offer> offers = new List<Offer>();
        static float nextLook;

        internal static void Clear()
        {
            rows.Clear();
            offers.Clear();
            nextLook = 0f;
        }

        internal static void Seen(BuyableItem row) { rows.Add(row); }

        internal static void Look(Func<int, int> missing, Action<Transform, int, bool> mark)
        {
            if (rows.Count == 0 || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            // Rows come back for another shop's goods.
            offers = rows.Where(r => r && r.itemImage && r.itemImage.Item != null).Select(r => Read(r, missing)).ToList();
            rows.Clear();
            foreach (var kind in offers.Where(o => o.Ripens && o.Earns > 0f).GroupBy(o => o.Earned.ToString() + o.Paid).Where(g => g.Count() > 1))
                kind.OrderByDescending(o => o.Earns).First().Best = true;
            foreach (var offer in offers)
            {
                mark(offer.Row.itemImage.transform, offer.Id, offer.Missing > 0);
                // A limited one says there how many are left.
                if (offer.Row.Qty > NoLimit - 1000 || offer.Row.qtyTMP.text == "") offer.Row.qtyTMP.text = Text(offer);
            }
        }

        static Offer Read(BuyableItem row, Func<int, int> missing)
        {
            var offer = new Offer { Row = row, Id = row.itemImage.Item.ID() };
            offer.Missing = missing(offer.Id);
            offer.Paid = row.itemToUseAsCurrency ? Coin.Other : row.coinsPrice > 0 ? Coin.Gold : row.orbsPrice > 0 ? Coin.Orbs : Coin.Tickets;
            var price = offer.Paid == Coin.Orbs ? row.orbsPrice : offer.Paid == Coin.Tickets ? row.ticketsPrice : row.coinsPrice;
            var purse = offer.Paid == Coin.Orbs ? GameSave.Orbs : offer.Paid == Coin.Tickets ? GameSave.Tickets : offer.Paid == Coin.Gold ? GameSave.Coins : Player.Instance.Inventory.GetAmount(row.itemToUseAsCurrency.id) + Plugin.Stored(row.itemToUseAsCurrency.id);
            offer.Affords = price > 0 ? Math.Min(purse / price, row.Qty) : 0;
            Seed seed;
            CropInfo crop;
            ItemSellInfo sells;
            var known = SingletonBehaviour<ItemInfoDatabase>.Instance;
            if (!Recipes.Seeds.TryGetValue(offer.Id, out seed) || !known.cropInfos.TryGetValue(offer.Id, out crop) || crop.cropStages.Length == 0 || !known.allItemSellInfos.TryGetValue(seed.Crop, out sells)) return offer;
            offer.IsSeed = true;
            var days = Math.Max(1, Seasons.Growing(crop));
            var left = Seasons.Left(crop.seasons) ?? Math.Max(Seasons.Month, days);
            offer.Days = left;
            offer.Ripens = left >= days;
            if (!offer.Ripens) return offer;
            offer.Earned = sells.sellPrice > 0f ? Coin.Gold : sells.orbSellPrice > 0f ? Coin.Orbs : Coin.Tickets;
            var each = offer.Earned == Coin.Gold ? sells.sellPrice : offer.Earned == Coin.Orbs ? sells.orbSellPrice : sells.ticketSellPrice;
            // One plot until the season ends: a plant that gives once is bought again.
            var harvests = seed.Regrow > 0 ? 1 + (left - days) / seed.Regrow : left / days;
            offer.Earns = harvests * each * seed.Yield - (offer.Paid == offer.Earned ? (seed.Regrow > 0 ? 1 : harvests) * price : 0f);
            return offer;
        }

        static string Text(Offer offer)
        {
            if (offer.Missing > 0) return "<color=" + Vanilla.Green + ">Need " + offer.Missing + "</color>";
            if (!offer.IsSeed) return "";
            if (!offer.Ripens) return "<color=red>Too late";
            var earns = (offer.Earns < 0f ? "-" : "+") + Number(Math.Abs(offer.Earns)) + pictures[(int)offer.Earned];
            return offer.Best ? "<color=" + Vanilla.Green + ">Best</color> " + earns : earns;
        }

        // For the tooltip over a row's picture, empty for anything else.
        internal static List<string> Lines(ItemImage image)
        {
            var lines = new List<string>();
            var offer = image ? offers.Find(o => o.Row && o.Row.itemImage == image && image.Item != null && image.Item.ID() == o.Id) : null;
            if (offer == null) return lines;
            if (offer.Missing > 0) lines.Add("<b>Still missing:</b> " + offer.Missing);
            if (offer.IsSeed && offer.Ripens) lines.Add("<b>Bought here:</b> a plot earns " + Number(offer.Earns) + " " + offer.Earned.ToString().ToLowerInvariant() + " in the " + offer.Days + " days left" + (offer.Best ? ", the most here" : "") + ". You can afford " + offer.Affords);
            return lines;
        }

        static string Number(float n) { return Math.Round(n).ToString("N0", CultureInfo.InvariantCulture); }
    }
}
