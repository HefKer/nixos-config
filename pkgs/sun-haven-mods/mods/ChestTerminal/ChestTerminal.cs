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

        static Parts parts;
        internal static ConfigEntry<bool> SellToo;
        static HashSet<int> over = new HashSet<int>();
        static float nextOver;

        void Awake()
        {
            nextOver = 0f;
            parts = new Parts(Name, Logger);
            SellToo = Config.Bind("Stash", "Sell overstock when I stash", false,
                "The terminal's Stash button also sends what your chests hold more of than to keep to the shipping portal. Off: only what is over in your bag. The switch in the terminal changes this.");
            parts.Start(Whole, () =>
            {
                Keep.Start();
                Portal.Start();
                Moves.Start();
                Window.Start();
                var open = Parts.Need(AccessTools.DeclaredMethod(typeof(Chest), "Interact"));
                var rename = Parts.Need(AccessTools.DeclaredMethod(typeof(Chest), "SetChestNameAndUpdate"));
                var move = Parts.Need(AccessTools.DeclaredMethod(typeof(ItemIcon), "MoveBetweenActionBar"));
                var harmony = new Harmony(Id);
                harmony.Patch(open, postfix: Parts.Patch(typeof(Plugin), "AfterChest"));
                harmony.Patch(rename, postfix: Parts.Patch(typeof(Plugin), "AfterChest"));
                harmony.Patch(move, Parts.Patch(typeof(Plugin), "BeforeMove"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Whole));
        }

        void Update() { parts.Tell(); }

        static void AfterChest(Chest __instance) { Try(() => Window.Look(__instance)); }

        // The game would move it into the terminal's own slots, which don't show.
        static bool BeforeMove(ItemIcon __instance)
        {
            var done = false;
            Try(() => done = Window.PutAway(__instance));
            return !done;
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
            return "<b>Keep:</b> " + keep + (over > 0 ? ", <color=" + Vanilla.Green + ">" + over + " to spare</color>" : "") + (better == null ? "" : "\n<b>Worth more as</b> " + better);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Recount()
        {
            if (Time.unscaledTime < nextOver) return;
            nextOver = Time.unscaledTime + 4f;
            over = new HashSet<int>(Recipes.Loose.Where(i => Keep.Overstock(i) > 0));
        }
    }
}
