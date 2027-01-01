// Compiled into each mod: what stands around the player. Unity's own search goes through everything loaded, some 20 ms each time.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Wish;

namespace Shared
{
    internal static class Present
    {
        // Each kind noted as it appears, and all its subclasses.
        static readonly Type[] kinds = { typeof(Entity), typeof(ScenePortalSpot) };
        static readonly HashSet<MonoBehaviour> known = new HashSet<MonoBehaviour>();
        static HashSet<Type> noted;
        static int tidyAt = 1000;

        // As FindObjectsOfType: the active ones. Not for BulletinBoard, which skips its base's Awake. A kind the game makes some other way is searched for as ever.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static T[] All<T>() where T : MonoBehaviour
        {
            if (noted == null) Start();
            if (!noted.Any(k => k.IsAssignableFrom(typeof(T)))) return UnityEngine.Object.FindObjectsOfType<T>();
            Tidy();
            return known.OfType<T>().Where(t => t.gameObject.activeInHierarchy).ToArray();
        }

        static void Start()
        {
            noted = new HashSet<Type>();
            var harmony = new Harmony("hefker.sunhaven.around." + typeof(Present).Assembly.GetName().Name);
            foreach (var kind in kinds)
            {
                var awake = AccessTools.DeclaredMethod(kind, "Awake");
                if (awake == null) continue;
                try { harmony.Patch(awake, postfix: new HarmonyMethod(typeof(Present), "AfterAwake")); }
                catch (Exception) { continue; }
                noted.Add(kind);
            }
            // Those that were there before.
            known.UnionWith(UnityEngine.Object.FindObjectsOfType<Entity>(true));
            known.UnionWith(UnityEngine.Object.FindObjectsOfType<ScenePortalSpot>(true));
        }

        static void AfterAwake(MonoBehaviour __instance)
        {
            known.Add(__instance);
            if (known.Count > tidyAt) Tidy();
        }

        static void Tidy()
        {
            known.RemoveWhere(k => !k);
            tidyAt = Math.Max(1000, known.Count * 2);
        }
    }
}
