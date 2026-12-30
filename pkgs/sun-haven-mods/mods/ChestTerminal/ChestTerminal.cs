using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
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
        static HashSet<int> over = new HashSet<int>();
        static float nextOver;

        void Awake()
        {
            nextOver = 0f;
            parts = new Parts(Name, Logger);
            parts.Start(Whole, Keep.Start);
            Logger.LogInfo(Name + " loaded: " + parts.State(Whole));
        }

        void Update() { parts.Tell(); }

        internal static void Try(Action action)
        {
            if (parts.Off(Whole)) return;
            try { action(); }
            catch (Exception e)
            {
                parts.TurnOff(Whole, e);
                over = new HashSet<int>();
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
            var over = Keep.Overstock(id);
            return "<b>Keep:</b> " + keep + (over > 0 ? ", <color=" + Vanilla.Green + ">" + over + " to spare</color>" : "");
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
