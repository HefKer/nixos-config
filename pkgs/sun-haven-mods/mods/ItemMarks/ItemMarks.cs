using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using UnityEngine.UI;
using Wish;

namespace ItemMarks
{
    [BepInPlugin(Id, Name, "1.0.0")]
    // Loads after it, so its tooltip is there to change.
    [BepInDependency("com.hiccups.sunhaven.qolfixes", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.itemmarks";
        public const string Name = "Item Marks";
        public const string MuseumMark = "MuseumMark", QuestMark = "QuestMark", FoodMark = "FoodMark", GiftMark = "GiftMark", SpareMark = "SpareMark";

        internal const string Museum = "marking what the museum needs";
        internal const string Quests = "marking what a quest needs";
        internal const string Food = "marking food you haven't eaten";
        internal const string Gifts = "marking gifts";
        internal const string Spares = "marking what is safe to sell";
        const string Tooltip = "hiding Already donated";
        const string Reasons = "saying what items are needed for";
        const string Counts = "counting what the chests hold";
        const string Lights = "pointing at chests";
        const string Planting = "saying what a seed brings";
        const string Selling = "marking what shops sell";
        const float LookEvery = 2f, Slot = 28f;

        static Parts parts;
        static ConfigEntry<bool> point, shops;
        static float nextLook;
        static HashSet<int> museum;
        // The same with amounts, null until the museum has been read.
        static Dictionary<int, int> museumWants;
        // By item, the quests that want it and how many.
        static Dictionary<int, string> quests;
        static Dictionary<int, int> questNeeds;
        // By item, who likes it: empty without Gift Notes.
        static Dictionary<int, string> liked;
        static Func<Dictionary<int, string>> likedBy;
        static bool lookedForOthers;
        // More than to keep: empty without Chest Terminal.
        static HashSet<int> spare;
        static Func<HashSet<int>> overstocked;
        // What better gear and stations still take.
        static Func<Dictionary<int, int>> gearNeeds;
        static Func<int, int> mineFloor, stored;
        static Func<int, string> keepLine, kindLine, dishLine;
        // Null while no character is loaded.
        static Dictionary<int, int> eaten;
        static int eatenCount;
        // The game stops counting those that give the same each time there.
        const int SameBites = 100;
        // Icons whose item data the game is still loading.
        static HashSet<ItemIcon> unknown;
        static FieldInfo hoveredIcon, hoveredImage;
        // The icon or picture whose tooltip the game is filling in right now.
        static object filling;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            nextLook = 0f;
            museum = new HashSet<int>();
            museumWants = null;
            spare = new HashSet<int>();
            overstocked = null;
            gearNeeds = null;
            mineFloor = stored = null;
            keepLine = null;
            kindLine = null;
            dishLine = null;
            quests = new Dictionary<int, string>();
            questNeeds = new Dictionary<int, int>();
            Shops.Clear();
            liked = new Dictionary<int, string>();
            likedBy = null;
            lookedForOthers = false;
            filling = null;
            unknown = new HashSet<ItemIcon>();
            eaten = null;
            eatenCount = 0;
            Stock.Forget();
            Chests.Clear();
            point = Config.Bind("Chests", "Point at chests", true, "Pointing at an item puts an arrow over each chest near you that holds it, for a few seconds.");
            shops = Config.Bind("Shops", "Mark goods", true, "A shop's list shows how many of an item your quests, the museum and better gear still miss, and what a plot of each seed earns before the season ends, the best one marked.");
            parts.Start(Counts, () => Farm.Read("chests.txt"));
            parts.Start(Planting, () => Recipes.Read("recipes.txt"));
            var harmony = new Harmony(Id);
            MethodInfo initialize = null;
            foreach (var part in new[] { Museum, Quests, Food, Gifts, Spares })
                parts.Start(part, () =>
                {
                    if (part == Museum) ItemMarks.Museum.Start();
                    if (initialize != null) return;
                    initialize = Parts.Need(AccessTools.DeclaredMethod(typeof(ItemIcon), "Initialize", new[] { typeof(Item), typeof(int), typeof(Slot), typeof(int) }));
                    harmony.Patch(initialize, postfix: Parts.Patch(typeof(Plugin), "AfterInitialize"));
                });
            parts.Start(Reasons, () =>
            {
                hoveredIcon = Parts.Need(AccessTools.DeclaredField(typeof(ItemIcon), "_currentHoveredIcon"));
                hoveredImage = Parts.Need(AccessTools.DeclaredField(typeof(ItemImage), "_currentHoveredIcon"));
                var icon = Parts.Need(AccessTools.DeclaredMethod(typeof(ItemIcon), "SetupTooltip"));
                var image = Parts.Need(AccessTools.DeclaredMethod(typeof(ItemImage), "Select"));
                var text = Parts.Need(AccessTools.DeclaredMethod(typeof(Tooltip), "SetText"));
                foreach (var hover in new[] { icon, image })
                    harmony.Patch(hover, Parts.Patch(typeof(Plugin), "BeforeHover"), finalizer: Parts.Patch(typeof(Plugin), "AfterHover"));
                // After Hiccups QOL Fixes, which writes a tooltip again from the text it was given.
                var last = Parts.Patch(typeof(Plugin), "BeforeText");
                last.priority = Priority.Last;
                harmony.Patch(text, last);
            });
            parts.Start(Selling, () => harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(BuyableItem), "LateUpdate")), postfix: Parts.Patch(typeof(Plugin), "AfterOffer")));
            var other = AccessTools.TypeByName("HiccupsQOLFixes.Features.MuseumTooltip");
            if (other != null)
                parts.Start(Tooltip, () => harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(other, "Status")), postfix: Parts.Patch(typeof(Plugin), "AfterStatus")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Museum) + ", " + parts.State(Quests) + ", " + parts.State(Food) + ", " + parts.State(Gifts) + ", " + parts.State(Spares) + ", " + parts.State(Reasons) + ", " + parts.State(Counts) + ", " + parts.State(Planting) + ", " + parts.State(Lights, point.Value) + ", " + parts.State(Selling, shops.Value) + ", " + parts.State(Tooltip, other != null));
        }

        // What the museum still needs and how many, null while that is unknown. For Chest Terminal, which looks it up by name.
        public static Dictionary<int, int> MuseumWants() { return museumWants; }

        // By item, the quests that want it. For Farm Rounds.
        public static Dictionary<int, string> QuestWants() { return quests; }

        // What quests, the museum and better gear want beyond what the player owns. For Quest Guide's mine planner.
        public static Dictionary<int, int> Missing()
        {
            var wants = questNeeds.Keys.Concat(museumWants == null ? new int[0] : museumWants.Keys.ToArray()).Concat(gearNeeds == null ? new int[0] : gearNeeds().Keys.ToArray());
            return Player.Instance ? wants.Distinct().ToDictionary(i => i, Misses).Where(m => m.Value > 0).ToDictionary(m => m.Key, m => m.Value) : new Dictionary<int, int>();
        }

        static int Misses(int id)
        {
            int asked = 0, shown = 0, gear = 0;
            questNeeds.TryGetValue(id, out asked);
            if (museumWants != null) museumWants.TryGetValue(id, out shown);
            if (gearNeeds != null) gearNeeds().TryGetValue(id, out gear);
            return asked + shown + gear == 0 ? 0 : Math.Max(0, asked + shown + gear - Player.Instance.Inventory.GetAmount(id) - Stock.InChests(id).Sum(c => c.Value));
        }

        static void AfterOffer(BuyableItem __instance) { if (shops.Value) Shops.Seen(__instance); }

        static void MarkOffer(Transform picture, int id, bool missing)
        {
            var at = new Vector2(1f, -1f);
            Show(picture, MuseumMark, missing && museum.Contains(id), Badge.Temple, ref at);
            Show(picture, QuestMark, missing && !museum.Contains(id) || missing && quests.ContainsKey(id), Badge.Exclamation, ref at);
        }

        // By display: its progress, then its id, a slot, the item that goes there and how many. Null until all are known. For Chest Terminal.
        public static List<KeyValuePair<string, int[]>> MuseumSlots() { return museumWants == null ? null : ItemMarks.Museum.Slots(); }

        // A heart on a picture in another mod's list, or off it.
        public static void Heart(Transform picture, bool on)
        {
            var mark = picture.Find(FoodMark);
            if (mark) mark.gameObject.SetActive(on);
            else if (on) Draw(picture, FoodMark, Badge.Heart).anchoredPosition = new Vector2(1f, -1f);
        }

        static void AfterStatus(ref string __result)
        {
            if (__result != null && __result.Contains("Already donated")) __result = "";
        }

        static void BeforeHover(object __instance) { filling = __instance; }
        static void AfterHover() { filling = null; }

        static void BeforeText(ref string description, int lineHeight)
        {
            var text = description;
            Try(Reasons, () => text = Why(lineHeight) + text);
            description = text;
        }

        // Small and close together: the game's own text stands below it, in the line height it asked for, since closing ours would leave it at none.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Why(int lineHeight)
        {
            var icon = filling as ItemIcon ?? (filling == null ? (ItemIcon)hoveredIcon.GetValue(null) : null);
            var image = filling as ItemImage ?? (filling == null && !icon ? (ItemImage)hoveredImage.GetValue(null) : null);
            var item = icon ? icon.item : image ? image.Item : null;
            if (item == null || item.ID() == 0) return "";
            var lines = new List<string>();
            string kind = null;
            Try(Spares, () => kind = kindLine == null ? null : kindLine(item.ID()));
            string wanted;
            if (quests.TryGetValue(item.ID(), out wanted)) lines.Add("<b>Needed for:</b> " + wanted);
            Try(Planting, () => lines.AddRange(Seeds.Lines(item.ID(), museumWants, quests, dishLine)));
            if (image) Try(Selling, () => lines.AddRange(Shops.Lines(image)));
            string likers;
            if (liked.TryGetValue(item.ID(), out likers)) lines.Add("<b>Gift for:</b> " + likers);
            Try(Counts, () =>
            {
                var closed = Gates.Closed(item.ID());
                if (closed > 0) lines.Add("<b>Mine gates:</b> " + closed + " still to open for good, " + Gates.Floors(item.ID()));
                var locked = Gates.Locked(item.ID());
                if (locked > 0) lines.Add("<b>Locked chests:</b> " + locked + " still to open");
                var floor = mineFloor == null ? 0 : mineFloor(item.ID());
                if (floor > 0) lines.Add("<b>Most in the mines:</b> floor " + floor + " of those open to you");
            });
            var heart = icon ? icon.transform.Find(FoodMark) : null;
            if (heart && heart.gameObject.activeSelf) lines.Add(eaten != null && eaten.ContainsKey(item.ID()) ? "<b>Eat more:</b> still a lasting bonus" : "<b>Not eaten yet:</b> lasting bonus");
            Try(Counts, () =>
            {
                var held = Chests.Line(item.ID());
                if (held == null) return;
                lines.Add(held + (kind == null ? "" : ", " + kind));
                kind = null;
            });
            if (kind != null) lines.Add("<b>Storage:</b> " + kind);
            Try(Spares, () =>
            {
                var keep = keepLine == null ? null : keepLine(item.ID());
                if (keep != null) lines.Add(keep);
            });
            return lines.Count == 0 ? "" : "<align=center><size=66%><line-height=64%>" + string.Join("\n", lines.ToArray()) + "\n</size><line-height=" + lineHeight + "%></align>";
        }

        static void AfterInitialize(ItemIcon __instance)
        {
            try { Mark(__instance); }
            catch (Exception e)
            {
                foreach (var part in new[] { Museum, Quests, Food, Gifts, Spares }) Fail(part, e);
            }
        }

        // What shops take out of chests besides the bag.
        internal static int Stored(int id) { return stored == null ? 0 : stored(id); }

        void Update()
        {
            parts.Tell();
            var changed = false;
            Try(Museum, () =>
            {
                var now = ItemMarks.Museum.Look();
                if (now == null) return;
                museumWants = now;
                changed |= Replace(ref museum, new HashSet<int>(now.Keys));
            });
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                if (!lookedForOthers)
                {
                    likedBy = Others.Find<Func<Dictionary<int, string>>>("GiftNotes.Plugin", "LikedBy");
                    mineFloor = Others.Find<Func<int, int>>("QuestGuide.Plugin", "MineFloor");
                    stored = Others.Find<Func<int, int>>("CraftFromAnyFarm.Plugin", "Stored");
                    gearNeeds = Others.Find<Func<Dictionary<int, int>>>("ChestTerminal.Plugin", "GearNeeds");
                    overstocked = Others.Find<Func<HashSet<int>>>("ChestTerminal.Plugin", "Overstocked");
                    keepLine = Others.Find<Func<int, string>>("ChestTerminal.Plugin", "KeepLine");
                    kindLine = Others.Find<Func<int, string>>("ChestTerminal.Plugin", "KindLine");
                    dishLine = Others.Find<Func<int, string>>("ChestTerminal.Plugin", "DishLine");
                    lookedForOthers = true;
                }
                Try(Quests, () =>
                {
                    var now = Wanted();
                    changed |= !new HashSet<int>(now.Keys).SetEquals(quests.Keys);
                    quests = now;
                });
                Try(Food, () => changed |= LookEaten());
                Try(Gifts, () =>
                {
                    if (likedBy == null || !Player.Instance) return;
                    var now = likedBy();
                    changed |= !new HashSet<int>(now.Keys).SetEquals(liked.Keys);
                    liked = now;
                });
                Try(Spares, () =>
                {
                    if (overstocked != null && Player.Instance) changed |= Replace(ref spare, overstocked());
                });
            }
            if (Player.Instance) Try(Selling, () => Shops.Look(Misses, MarkOffer));
            if (point.Value && Player.Instance) Try(Lights, () => Chests.Look(Hovered()));
            if (changed) MarkAll();
            else if (unknown.Count > 0) Try(Food, MarkKnown);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Hovered()
        {
            if (hoveredIcon == null || hoveredImage == null) return 0;
            var icon = (ItemIcon)hoveredIcon.GetValue(null);
            var image = (ItemImage)hoveredImage.GetValue(null);
            var item = icon ? icon.item : image ? image.Item : null;
            return item == null ? 0 : item.ID();
        }

        static void Try(string part, Action work)
        {
            if (parts.Off(part)) return;
            try { work(); }
            catch (Exception e) { Fail(part, e); }
        }

        internal static void Fail(string part, Exception why)
        {
            parts.TurnOff(part, why);
            if (part == Museum) museum.Clear();
            if (part == Quests) quests.Clear();
            if (part == Quests) questNeeds.Clear();
            if (part == Selling) Shops.Clear();
            if (part == Food) eaten = null;
            if (part == Gifts) liked.Clear();
            if (part == Museum) museumWants = null;
            if (part == Spares) spare.Clear();
            if (part == Lights) Chests.Clear();
            try { MarkAll(); }
            catch (Exception) { }
        }

        static bool Replace(ref HashSet<int> known, HashSet<int> now)
        {
            if (now.SetEquals(known)) return false;
            known = now;
            return true;
        }

        // Until it is handed in: held items count too, so they aren't sold by accident.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static Dictionary<int, string> Wanted()
        {
            var wanted = new Dictionary<int, string>();
            questNeeds = new Dictionary<int, int>();
            var log = Player.Instance ? Player.Instance.QuestList : null;
            if (!log || log.questLog == null) return wanted;
            foreach (var quest in log.questLog.Values)
            {
                var asset = quest.quest.questAsset;
                foreach (var item in asset.itemRequirements.SelectMany(n => n.items2).GroupBy(i => i.id))
                {
                    string others;
                    wanted.TryGetValue(item.Key, out others);
                    int already;
                    questNeeds.TryGetValue(item.Key, out already);
                    questNeeds[item.Key] = already + item.Sum(i => i.amount);
                    wanted[item.Key] = (others == null ? "" : others + "\n") + asset.LocalizedQuestName + " (" + item.Sum(i => i.amount) + ")";
                }
            }
            return wanted;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool LookEaten()
        {
            var save = Player.Instance && SingletonBehaviour<GameSave>.Instance ? SingletonBehaviour<GameSave>.Instance.CurrentSave : null;
            var now = save == null ? null : save.characterData.FoodStats;
            var count = now == null ? 0 : now.Values.Sum();
            if (ReferenceEquals(now, eaten) && count == eatenCount) return false;
            eaten = now;
            eatenCount = count;
            return true;
        }

        static void MarkKnown()
        {
            foreach (var icon in new List<ItemIcon>(unknown))
                if (!icon || Known(icon))
                {
                    unknown.Remove(icon);
                    if (icon) Mark(icon);
                }
        }

        static bool Known(ItemIcon icon) { return icon.itemData && icon.item != null && icon.itemData.id == icon.item.ID(); }

        // A food that still raises a stat for good: less each time, or the same up to a hundred times.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Strengthens(ItemIcon icon)
        {
            if (eaten == null || icon.item == null || icon.item.ID() == 0) return false;
            if (!Known(icon))
            {
                unknown.Add(icon);
                return false;
            }
            var food = icon.itemData as FoodData;
            if (!food || food.isPotion) return false;
            int bites;
            eaten.TryGetValue(food.id, out bites);
            return food.foodStat.increase != StatIncrease.None && bites < Recipes.Worthwhile || food.maxStats != null && food.maxStats.Count > 0 && bites < SameBites;
        }

        static void MarkAll()
        {
            foreach (var icon in UnityEngine.Object.FindObjectsOfType<ItemIcon>(true)) Mark(icon);
        }

        static void Mark(ItemIcon icon)
        {
            var id = icon.item == null ? 0 : icon.item.ID();
            // Down the left edge: the amount is at the bottom right, the hotbar's number top right.
            var at = new Vector2(1f, -1f);
            Show(icon.transform, MuseumMark, museum.Contains(id), Badge.Temple, ref at);
            Show(icon.transform, QuestMark, quests.ContainsKey(id), Badge.Exclamation, ref at);
            var eat = false;
            if (!parts.Off(Food))
                try { eat = Strengthens(icon); }
                catch (Exception e)
                {
                    Fail(Food, e);
                    return;
                }
            Show(icon.transform, FoodMark, eat, Badge.Heart, ref at);
            Show(icon.transform, GiftMark, liked.ContainsKey(id), Badge.Present, ref at);
            Show(icon.transform, SpareMark, spare.Contains(id), Badge.Coin, ref at);
        }

        static void Show(Transform icon, string name, bool on, Badge badge, ref Vector2 at)
        {
            var mark = icon.Find(name);
            if (mark) mark.gameObject.SetActive(on);
            if (!on) return;
            var place = mark ? mark.GetComponent<RectTransform>() : Draw(icon, name, badge);
            // Two fit above each other in a slot, the rest stand in a second column.
            if (at.y - badge.Height < -Slot) at = new Vector2(at.x + 12f, -1f);
            place.anchoredPosition = at;
            at.y -= badge.Height + 1f;
        }

        static RectTransform Draw(Transform on, string name, Badge badge)
        {
            var mark = new GameObject(name, typeof(RectTransform), typeof(Image));
            var place = mark.GetComponent<RectTransform>();
            place.SetParent(on, false);
            place.anchorMin = place.anchorMax = place.pivot = new Vector2(0f, 1f);
            place.sizeDelta = new Vector2(badge.Width, badge.Height);
            var image = mark.GetComponent<Image>();
            image.sprite = badge.Sprite;
            // The icon under it keeps its clicks and tooltip.
            image.raycastTarget = false;
            return place;
        }
    }
}
