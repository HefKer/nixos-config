using System;
using System.Reflection;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace EasyFishing
{
    // The rod's own steps, in the order its clicks take them.
    static class Line
    {
        static FieldInfo fishing, bobber, usable, collecting, starting, power, offset, won, sweet;
        static MethodInfo attack, startCast, hideSlider, castLine, reelIn, cancel;

        internal static bool Known { get; private set; }

        internal static void Start()
        {
            if (Known) return;
            fishing = Field("_fishing");
            bobber = Field("_bobber");
            usable = Field("_canUseFishingRod");
            collecting = Field("_collectingReward");
            starting = Field("_startCastingLine");
            power = Field("_power");
            offset = Field("offset");
            won = Field("wonMiniGame");
            sweet = Field("hitSweetSpot");
            attack = Parts.Need(AccessTools.DeclaredMethod(typeof(Weapon), "Attack"));
            startCast = Method("StartCast");
            hideSlider = Method("DisableFishingPowerSlider");
            castLine = Method("CastLine");
            reelIn = Method("ReelInFish");
            cancel = Method("CancelFishingAnimation");
            Known = true;
        }

        static FieldInfo Field(string name) { return Parts.Need(AccessTools.DeclaredField(typeof(FishingRod), name)); }
        static MethodInfo Method(string name) { return Parts.Need(AccessTools.DeclaredMethod(typeof(FishingRod), name)); }

        internal static bool Out(FishingRod rod) { return (bool)fishing.GetValue(rod); }
        internal static Bobber Bobber(FishingRod rod) { return (Bobber)bobber.GetValue(rod); }
        internal static Vector2 Way(FishingRod rod) { return (Vector2)offset.GetValue(rod); }
        internal static float Power(FishingRod rod) { return (float)power.GetValue(rod); }

        // Still pulling, or the catch is on its way to the bag.
        internal static bool Busy(FishingRod rod) { return rod.Attacking || !(bool)usable.GetValue(rod) || (bool)collecting.GetValue(rod) || (bool)starting.GetValue(rod); }

        static bool Swing(FishingRod rod, Vector2 way) { return (bool)attack.Invoke(rod, new object[] { way, true }); }

        internal static bool PullIn(FishingRod rod, Vector2 way)
        {
            if (!Swing(rod, way)) return false;
            won.SetValue(rod, true);
            sweet.SetValue(rod, 1f);
            reelIn.Invoke(rod, null);
            return true;
        }

        internal static bool Raise(FishingRod rod, Vector2 way)
        {
            if (!Swing(rod, way)) return false;
            startCast.Invoke(rod, null);
            return true;
        }

        // Nothing when the player let go of it themself meanwhile.
        internal static void Throw(FishingRod rod, Vector2 way, float hard)
        {
            if (!(bool)starting.GetValue(rod)) return;
            hideSlider.Invoke(rod, null);
            starting.SetValue(rod, false);
            power.SetValue(rod, hard);
            offset.SetValue(rod, way);
            castLine.Invoke(rod, null);
        }

        internal static void Cancel(FishingRod rod)
        {
            hideSlider.Invoke(rod, null);
            cancel.Invoke(rod, null);
        }
    }
}
