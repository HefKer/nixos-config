// Compiled into each mod: how high a mark on the ground lies, which weapon is the scythe and which rocks are only stone.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Wish;

namespace Shared
{
    internal static class Field
    {
        // Above the game's soil, which rises to 0.02 where a tile beside it is watered, and under a plant's first pixel.
        internal const float Above = 0.03f;

        // Stone, Elven Stone and Dead Stone. Anything else in a rock is worth more.
        static readonly int[] stones = { 2001, 2021, 2015 };
        internal static bool Plain(ItemData inRock) { return !inRock || stones.Contains(inRock.id); }

        static FieldInfo sources, hit;

        internal static void Start()
        {
            sources = Parts.Need(AccessTools.DeclaredField(typeof(Weapon), "_damageSources"));
            hit = Parts.Need(AccessTools.DeclaredField(typeof(DamageSource), "_hitType"));
        }

        // The game's own weapon type calls it a sword.
        internal static bool IsScythe(Weapon weapon)
        {
            return ((List<DamageSource>)sources.GetValue(weapon)).Any(s => s && (HitType)hit.GetValue(s) == HitType.Scythe);
        }
    }
}
