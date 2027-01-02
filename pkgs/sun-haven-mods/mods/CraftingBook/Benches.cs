using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using PSS;
using Shared;
using UnityEngine;
using Wish;
using ZeroFormatter;

namespace CraftingBook
{
    // One station: around the player, or on a farm of theirs and only in the save.
    class Bench
    {
        internal int Id;
        internal CraftingTable Live;
        internal DecorationPositionData Place;
        // Null in a town.
        internal Farm Farm;
        internal CraftingTableData Data;

        internal string Where { get { return Farm == null ? "" : Farm.Name; } }
    }

    // What one item is up to at the stations of one kind and farm.
    class Job
    {
        internal int Item, Amount;
        internal string Station, Where;
        internal bool Done;
        // Game minutes until the last of it is done.
        internal float Ready;
        internal List<Bench> Benches = new List<Bench>();
        internal string Key { get { return Done + " " + Item + " " + Station + " " + Where; } }
    }

    // Crafts at stations and empties them, wherever they stand. A far one is worked by a hidden copy that holds its saved queue, so the game's own rules for costs, times and bonuses apply.
    static class Benches
    {
        static FieldInfo data, queueTime, list, plain, locked, opening;
        static MethodInfo open, bubble, speed;
        static CraftingTable copy;
        // Where the hidden copies stand: off, so the game never starts them.
        static GameObject hidden;
        static List<Bench> all = new List<Bench>();
        static bool taking;
        static int landed;

        internal static void Start(Harmony harmony)
        {
            data = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "craftingData"));
            queueTime = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "queueTime"));
            list = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "recipeList"));
            plain = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "_craftingRecipes"));
            locked = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "requireRelationship"));
            opening = Parts.Need(AccessTools.DeclaredField(typeof(CraftingTable), "opening"));
            open = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "OpenRoutine"));
            bubble = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "SetNotificationBubble"));
            speed = Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(CraftingTable), "CraftSpeedMultiplier"));
            var queue = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "SetupCraftingQueue"));
            var pictures = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "SetCraftingQueueImages"));
            var send = Parts.Need(AccessTools.DeclaredMethod(typeof(CraftingTable), "SendNewMeta"));
            var spawn = Parts.Need(AccessTools.DeclaredMethod(typeof(Pickup), "Spawn", new[]
            {
                typeof(float), typeof(float), typeof(float), typeof(Item), typeof(int), typeof(bool), typeof(float),
                typeof(Pickup.BounceAnimation), typeof(float), typeof(float), typeof(bool)
            }));
            harmony.Patch(Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(CraftingTable), "allInventories")), postfix: Parts.Patch(typeof(Benches), "AfterInventories"));
            harmony.Patch(queue, prefix: Parts.Patch(typeof(Benches), "NotCopy"));
            harmony.Patch(pictures, prefix: Parts.Patch(typeof(Benches), "NotCopy"));
            harmony.Patch(send, prefix: Parts.Patch(typeof(Benches), "NotCopy"));
            harmony.Patch(spawn, prefix: Parts.Patch(typeof(Benches), "BeforeDrop"));
            copy = null;
            hidden = null;
            all = new List<Bench>();
            taking = false;
        }

        // A chest just placed or loading has no slots yet, and the game trips over it when it counts.
        static void AfterInventories(List<Inventory> __result) { __result.RemoveAll(i => !i || i.Items == null); }

        // A hidden copy runs no clock and shows nothing, and what it holds goes to its place in the save.
        static bool NotCopy(CraftingTable __instance) { return ReferenceEquals(copy, null) || !ReferenceEquals(__instance, copy); }

        // What is taken from here goes into the bag, not to the ground beside the station.
        static bool BeforeDrop(Item item, ref int amount)
        {
            if (!taking) return true;
            // A full bag drops the rest at the player's feet.
            taking = false;
            try { Player.Instance.Inventory.AddItem(item, amount, 0, true); }
            finally { taking = true; }
            landed++;
            amount = 0;
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look()
        {
            var here = Farm.Of(ScenePortalManager.ActiveSceneName);
            all = Present.All<CraftingTable>().Where(t => Recipes.Stations.ContainsKey(t.id)).Select(t => new Bench { Id = t.id, Live = t, Farm = here, Data = (CraftingTableData)data.GetValue(t) }).ToList();
            // Online, others may stand at the far ones.
            if (!GameManager.Multiplayer) all.AddRange(Farm.Far(Recipes.Stations.ContainsKey).Select(p => new Bench { Id = p.Value.id, Place = p.Value, Farm = p.Key, Data = Saved(p.Value) }));
        }

        static float Now
        {
            get
            {
                // As the game stamps a queue.
                var at = SingletonBehaviour<DayCycle>.Instance.Time;
                return at.Minute + at.Hour * 60 + at.Day * 24 * 60 + at.Second / 60f + at.Year * 28 * 24 * 60;
            }
        }

        static CraftingTableData Saved(DecorationPositionData place)
        {
            CraftingTableData saved = null;
            var known = Decoration.DeserializeMeta(place.meta, ref saved) && saved != null;
            // Lists of its own: the save's are only a view on its bytes.
            return new CraftingTableData
            {
                timeStart = known ? saved.timeStart : 0f,
                items = new List<ItemCraftInfo>(known && saved.items != null ? saved.items : new List<ItemCraftInfo>()),
                completeItems = new List<ItemAmount>(known && saved.completeItems != null ? saved.completeItems : new List<ItemAmount>()),
            };
        }

        // What got done since, as the game works it out when the player comes back.
        static void Settle(CraftingTableData queue)
        {
            var now = Now;
            while (queue.items.Count > 0 && now - queue.timeStart > queue.items[0].craftTime)
            {
                var first = queue.items[0];
                queue.timeStart += first.craftTime;
                queue.completeItems.Add(new ItemAmount { item = first.item, amount = first.amount });
                queue.items.RemoveAt(0);
            }
        }

        // Minutes of the queue that are left.
        internal static float Left(Bench bench)
        {
            if (bench.Data == null || bench.Data.items == null || bench.Data.items.Count == 0) return 0f;
            var gone = Math.Max(0f, Math.Min(Each(bench, bench.Data.items[0]), Now - bench.Data.timeStart));
            return bench.Data.items.Sum(i => Each(bench, i)) - gone;
        }

        // The game stretches it by its day speed, and takes that back only while the station is around the player.
        static float Each(Bench bench, ItemCraftInfo craft) { return bench.Live ? craft.craftTime / Settings.DaySpeedMultiplier : craft.craftTime; }

        // Done first, then what is ready soonest.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Job> Jobs()
        {
            var jobs = new Dictionary<string, Job>();
            foreach (var bench in all)
            {
                if (ReferenceEquals(bench.Place, null))
                {
                    if (!bench.Live) continue;
                    bench.Data = (CraftingTableData)data.GetValue(bench.Live);
                }
                else Settle(bench.Data);
                if (bench.Data == null) continue;
                foreach (var done in bench.Data.completeItems ?? new List<ItemAmount>()) Count(jobs, bench, done.item, done.amount, true, 0f);
                var ready = Left(bench) - (bench.Data.items ?? new List<ItemCraftInfo>()).Sum(i => Each(bench, i));
                foreach (var craft in bench.Data.items ?? new List<ItemCraftInfo>()) Count(jobs, bench, craft.item, craft.amount, false, ready += Each(bench, craft));
            }
            return jobs.Values.OrderBy(j => j.Done ? 0 : 1).ThenBy(j => j.Ready).ToList();
        }

        static void Count(Dictionary<string, Job> jobs, Bench bench, Item item, int amount, bool done, float ready)
        {
            if (item == null || amount <= 0) return;
            var job = new Job { Item = item.ID(), Station = Recipes.Stations[bench.Id], Where = bench.Where, Done = done };
            Job known;
            if (jobs.TryGetValue(job.Key, out known)) job = known;
            else jobs[job.Key] = job;
            job.Amount += amount;
            job.Ready = Math.Max(job.Ready, ready);
            if (!job.Benches.Contains(bench)) job.Benches.Add(bench);
        }

        // Those that can start it from here: the ones around the player, else those on the farms.
        static List<Bench> For(Craft craft)
        {
            var can = all.Where(b => craft.Stations.Contains(b.Id)).ToList();
            var live = can.Where(b => b.Live && !(bool)locked.GetValue(b.Live)).ToList();
            return live.Count > 0 ? live : can.Where(b => !ReferenceEquals(b.Place, null)).ToList();
        }

        // Those of them with less than `low` minutes left, false for none. A live one takes all it is given itself.
        internal static bool Free(Craft craft, float low, out List<Bench> free, out bool idle)
        {
            var can = For(craft);
            if (can.Count > 0 && can[0].Live) can = can.Take(1).ToList();
            foreach (var far in can.Where(b => !ReferenceEquals(b.Place, null))) Settle(far.Data);
            free = can.Where(b => Left(b) < low).ToList();
            idle = free.Any(b => Left(b) <= 0f);
            return free.Count > 0;
        }

        internal static bool Reached(Craft craft) { return For(craft).Count > 0; }

        // Hands over a table that knows the recipe, to ask it things. Never when there is none to craft at from here.
        internal static void Ask(Craft craft, Action<CraftingTable, Recipe> tell)
        {
            var bench = For(craft).FirstOrDefault();
            if (bench == null) return;
            if (bench.Live) Tell(bench.Live, craft, tell);
            else Database.GetData(bench.Id, (ItemData item) => Plugin.Try(() =>
            {
                var table = item.useItem is Placeable ? ((Placeable)item.useItem).Decoration as CraftingTable : null;
                if (table) Tell(table, craft, tell);
            }), () => { });
        }

        static void Tell(CraftingTable table, Craft craft, Action<CraftingTable, Recipe> tell)
        {
            var from = (RecipeList)list.GetValue(table);
            var recipe = (from ? from.craftingRecipes : (List<Recipe>)plain.GetValue(table)).Find(r => r && r.name.Trim() == craft.Name);
            if (recipe && !(recipe is SkillTomeRecipe)) tell(table, recipe);
        }

        internal static float Minutes(CraftingTable table, Recipe recipe) { return recipe.GetHoursToCraft((float)speed.Invoke(table, null)); }

        // `told` hears where, once it is under way.
        internal static void Make(Craft craft, int amount, Action<Bench> told)
        {
            Look();
            Ask(craft, (table, recipe) =>
            {
                if (!table.CanCraft(recipe, amount)) return;
                // The game asks for it again while it crafts, and must not have to wait then.
                Database.GetData(craft.Output, (ItemData item) => Plugin.Try(() =>
                {
                    var benches = For(craft);
                    if (benches.Count == 0) return;
                    if (benches[0].Live)
                    {
                        table.Craft(recipe, amount);
                        told(benches[0]);
                        return;
                    }
                    foreach (var share in Share(benches, amount, Minutes(table, recipe) * Settings.DaySpeedMultiplier))
                        Work(share.Key, table, at => at.Craft(recipe, share.Value), craft.Amount > 0 ? share.Value : 0);
                    told(benches[0]);
                }), () => { });
            });
        }

        // Each craft goes where it is done first.
        static Dictionary<Bench, int> Share(List<Bench> benches, int amount, float each)
        {
            var ready = benches.ToDictionary(b => b, Left);
            var shares = new Dictionary<Bench, int>();
            for (; amount > 0; amount--)
            {
                var first = benches.OrderBy(b => ready[b]).First();
                int already;
                shares.TryGetValue(first, out already);
                shares[first] = already + 1;
                ready[first] += each;
            }
            return shares;
        }

        // Lets the game work a station that is only in the save. `more` is how many crafts that adds to its queue.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Work(Bench bench, CraftingTable like, Action<CraftingTable> what, int more)
        {
            if (!hidden)
            {
                hidden = new GameObject("CraftingBookHidden");
                hidden.SetActive(false);
            }
            var queue = Saved(bench.Place);
            Settle(queue);
            var before = queue.items.Count;
            var at = UnityEngine.Object.Instantiate(like, hidden.transform);
            copy = at;
            try
            {
                data.SetValue(at, queue);
                // Above zero the game keeps the running craft's start.
                bench.Data = queue;
                queueTime.SetValue(at, before == 0 ? 0f : Math.Max(0.01f, Left(bench)));
                try
                {
                    what(at);
                    if (queue.items.Count != before + more) throw new InvalidOperationException("the station took " + (queue.items.Count - before) + " crafts and not " + more);
                    Write(bench.Place, queue);
                }
                catch (Exception)
                {
                    // Emptied halfway: what reached the bag is no longer there.
                    if (more == 0) Write(bench.Place, queue);
                    // What was paid for crafts that never got into the save.
                    foreach (var paid in queue.items.Skip(before).Where(i => i.input != null).SelectMany(i => i.input).ToList()) Player.Instance.Inventory.AddItem(paid.item, paid.amount, 0, true);
                    throw;
                }
            }
            finally
            {
                copy = null;
                UnityEngine.Object.Destroy(at.gameObject);
            }
        }

        static void Write(DecorationPositionData place, CraftingTableData queue)
        {
            var written = ZeroFormatterSerializer.Serialize(queue);
            // The station is only replaced by what reads back the same.
            CraftingTableData back = null;
            if (!Decoration.DeserializeMeta(written, ref back) || !Same(back, queue)) throw new InvalidDataException("a station didn't read back as written");
            place.meta = written;
        }

        static bool Same(CraftingTableData back, CraftingTableData queue)
        {
            return back != null && back.items != null && back.completeItems != null && back.timeStart == queue.timeStart
                && back.items.Select(i => i.item.ID() + "x" + i.amount).SequenceEqual(queue.items.Select(i => i.item.ID() + "x" + i.amount))
                && back.completeItems.Select(i => i.item.ID() + "x" + i.amount).SequenceEqual(queue.completeItems.Select(i => i.item.ID() + "x" + i.amount));
        }

        // Everything of that kind that is done, into the bag. `then` once each station had its turn.
        internal static void Take(Job job, Action then)
        {
            foreach (var bench in job.Benches)
            {
                var one = bench;
                if (one.Live)
                {
                    try { Empty(one.Live, job.Item); }
                    finally
                    {
                        one.Live.SaveMeta();
                        one.Live.SendNewMeta(one.Live.meta);
                    }
                    then();
                }
                else if (!ReferenceEquals(one.Place, null)) Database.GetData(one.Id, (ItemData item) => Plugin.Try(() =>
                {
                    var like = item.useItem is Placeable ? ((Placeable)item.useItem).Decoration as CraftingTable : null;
                    if (!like) throw new MissingMemberException("no station to empty the saved one with");
                    Work(one, like, at => Empty(at, job.Item), 0);
                    then();
                }), () => { });
            }
        }

        static void Empty(CraftingTable table, int item)
        {
            var done = ((CraftingTableData)data.GetValue(table)).completeItems;
            // Being emptied by hand right now.
            if (done == null || (bool)opening.GetValue(table)) return;
            var take = done.Where(i => i.item.ID() == item).ToList();
            var stay = done.Where(i => i.item.ID() != item).ToList();
            if (take.Count == 0) return;
            done.Clear();
            foreach (var one in take) done.Add(one);
            var next = 0;
            var before = 0;
            landed = 0;
            taking = true;
            try
            {
                // The game's own collecting, with its gold and bonuses. In one go: leaving the area halfway would lose the rest.
                var game = (IEnumerator)open.Invoke(table, null);
                for (;; next++)
                {
                    before = landed;
                    if (!game.MoveNext()) break;
                }
            }
            catch (Exception)
            {
                // Its own list is empty by then: what didn't reach the bag goes back.
                if (done.Count == 0) stay.AddRange(take.Skip(landed > before ? next + 1 : next));
                opening.SetValue(table, false);
                throw;
            }
            finally
            {
                taking = false;
                foreach (var one in stay) done.Add(one);
                if (!ReferenceEquals(table, copy)) foreach (var one in stay) bubble.Invoke(table, new object[] { one.item, one.amount });
            }
        }
    }
}
