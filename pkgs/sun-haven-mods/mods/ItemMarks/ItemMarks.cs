using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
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
        public const string MuseumMark = "MuseumMark", QuestMark = "QuestMark", FoodMark = "FoodMark";

        internal const string Museum = "marking what the museum needs";
        internal const string Quests = "marking what a quest needs";
        internal const string Food = "marking food you haven't eaten";
        const string Tooltip = "hiding Already donated";
        const float LookEvery = 2f;

        static Parts parts;
        static float nextLook;
        static HashSet<int> museum, quests;
        // Null while no character is loaded.
        static Dictionary<int, int> eaten;
        static int eatenCount;
        // Icons whose item data the game is still loading.
        static HashSet<ItemIcon> unknown;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            nextLook = 0f;
            museum = new HashSet<int>();
            quests = new HashSet<int>();
            unknown = new HashSet<ItemIcon>();
            eaten = null;
            eatenCount = 0;
            var harmony = new Harmony(Id);
            MethodInfo initialize = null;
            foreach (var part in new[] { Museum, Quests, Food })
                parts.Start(part, () =>
                {
                    if (part == Museum) ItemMarks.Museum.Start();
                    if (initialize != null) return;
                    initialize = Parts.Need(AccessTools.DeclaredMethod(typeof(ItemIcon), "Initialize", new[] { typeof(Item), typeof(int), typeof(Slot), typeof(int) }));
                    harmony.Patch(initialize, postfix: Parts.Patch(typeof(Plugin), "AfterInitialize"));
                });
            var other = AccessTools.TypeByName("HiccupsQOLFixes.Features.MuseumTooltip");
            if (other != null)
                parts.Start(Tooltip, () => harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(other, "Status")), postfix: Parts.Patch(typeof(Plugin), "AfterStatus")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Museum) + ", " + parts.State(Quests) + ", " + parts.State(Food) + ", " + parts.State(Tooltip, other != null));
        }

        static void AfterStatus(ref string __result)
        {
            if (__result != null && __result.Contains("Already donated")) __result = "";
        }

        static void AfterInitialize(ItemIcon __instance) 
        {
            try { Mark(__instance); }
            catch (Exception e)
            {
                foreach (var part in new[] { Museum, Quests, Food }) Fail(part, e);
            }
        }

        void Update()
        {
            parts.Tell();
            var changed = false;
            Try(Museum, () =>
            {
                var now = ItemMarks.Museum.Look();
                if (now != null) changed |= Replace(ref museum, now);
            });
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                Try(Quests, () => changed |= Replace(ref quests, Wanted()));
                Try(Food, () => changed |= LookEaten());
            }
            if (changed) MarkAll();
            else if (unknown.Count > 0) Try(Food, MarkKnown);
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
            if (part == Food) eaten = null;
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
        static HashSet<int> Wanted()
        {
            var wanted = new HashSet<int>();
            var log = Player.Instance ? Player.Instance.QuestList : null;
            if (!log || log.questLog == null) return wanted;
            foreach (var quest in log.questLog.Values)
                foreach (var need in quest.quest.questAsset.itemRequirements)
                    foreach (var item in need.items2) wanted.Add(item.id);
            return wanted;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool LookEaten()
        {
            var save = Player.Instance && SingletonBehaviour<GameSave>.Instance ? SingletonBehaviour<GameSave>.Instance.CurrentSave : null;
            var now = save == null ? null : save.characterData.FoodStats;
            var count = now == null ? 0 : now.Count;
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

        // A food that raises a stat for good, most of all the first time.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Uneaten(ItemIcon icon)
        {
            if (eaten == null || icon.item == null || icon.item.ID() == 0) return false;
            if (!Known(icon))
            {
                unknown.Add(icon);
                return false;
            }
            var food = icon.itemData as FoodData;
            return food && !food.isPotion && !eaten.ContainsKey(food.id)
                && (food.foodStat.increase != StatIncrease.None || food.maxStats != null && food.maxStats.Count > 0);
        }

        static void MarkAll()
        {
            foreach (var icon in UnityEngine.Object.FindObjectsOfType<ItemIcon>(true)) Mark(icon);
        }

        static void Mark(ItemIcon icon)
        {
            var id = icon.item == null ? 0 : icon.item.ID();
            // Down the left edge: the amount is at the bottom right, the hotbar's number top right.
            var top = -1f;
            Show(icon, MuseumMark, museum.Contains(id), Badge.Temple, ref top);
            Show(icon, QuestMark, quests.Contains(id), Badge.Exclamation, ref top);
            var uneaten = false;
            if (!parts.Off(Food))
                try { uneaten = Uneaten(icon); }
                catch (Exception e)
                {
                    Fail(Food, e);
                    return;
                }
            Show(icon, FoodMark, uneaten, Badge.Heart, ref top);
        }

        static void Show(ItemIcon icon, string name, bool on, Badge badge, ref float top)
        {
            var mark = icon.transform.Find(name);
            if (mark) mark.gameObject.SetActive(on);
            if (!on) return;
            var place = mark ? mark.GetComponent<RectTransform>() : Draw(icon, name, badge);
            place.anchoredPosition = new Vector2(1f, top);
            top -= badge.Height + 1f;
        }

        static RectTransform Draw(ItemIcon icon, string name, Badge badge)
        {
            var mark = new GameObject(name, typeof(RectTransform), typeof(Image));
            var place = mark.GetComponent<RectTransform>();
            place.SetParent(icon.transform, false);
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
