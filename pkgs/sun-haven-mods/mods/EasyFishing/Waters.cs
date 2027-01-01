using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace EasyFishing
{
    // Which fish comes to the bobber: one that is needed, else any that is around, else a new one of this water.
    static class Waters
    {
        // How far water still counts as the bobber's, and how near to it a fish turns up.
        const float Reach = 30f, Beside = 1.5f, Tilt = 1.4142135f;
        // Above the numbers the game gives its own fish, a hundred to an area.
        const ushort Ours = 65000;

        static MethodInfo target;
        // Why a fish is needed, null for no need.
        static Func<int, string> need;
        static bool lookedForOthers, needed;

        internal static void Forget() { lookedForOthers = needed = false; }

        internal static void Start()
        {
            Line.Start();
            target = Parts.Need(AccessTools.DeclaredMethod(typeof(Fish), "TargetBobber"));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Fish Call(Vector3 bobber, bool choose, Action<Exception> failed)
        {
            var spot = UnityEngine.Object.FindObjectsOfType<FishSpawner>().Where(s => Far(s, bobber) <= Reach).OrderBy(s => Far(s, bobber)).FirstOrDefault();
            if (!spot) return null;
            FishData wanted = null;
            if (choose)
            {
                try { wanted = Needed(spot); }
                catch (Exception e) { failed(e); }
            }
            if (needed && !wanted) SingletonBehaviour<NotificationStack>.Instance.SendNotification("Nothing you still need bites here now");
            needed = wanted;
            var around = UnityEngine.Object.FindObjectsOfType<Fish>().Where(f => !f.Caught && f.fishData && f.gameObject.activeInHierarchy && Here(f) && Far(f, bobber) <= Reach).OrderBy(f => Far(f, bobber));
            var fish = around.FirstOrDefault(f => !wanted || f.fishData.id == wanted.id);
            if (!fish) fish = Spawn(wanted ? wanted : spot.GetFish(), spot);
            if (!fish) return null;
            // On the side where the water is.
            var near = Math.Min(1f, Beside / Math.Max(Beside, Far(spot, bobber)));
            var middle = spot.transform.position;
            if (Far(fish, bobber) > Beside) fish.transform.position = new Vector3(bobber.x + (middle.x - bobber.x) * near, bobber.y + (middle.y - bobber.y) * near, fish.transform.position.z);
            fish.SetHomePosition();
            return fish;
        }

        // Fish of areas left behind are still about.
        static bool Here(Fish fish) { return string.IsNullOrEmpty(fish.Scene) || fish.Scene == ScenePortalManager.ActiveSceneName; }

        static Fish Spawn(FishData kind, FishSpawner spot)
        {
            // Off while a story has a fish of its own.
            if (!kind || !FishSpawnManager.CanSpawnFish) return null;
            return SingletonBehaviour<FishSpawnManager>.Instance.SpawnFishLocal(kind.name, spot.transform.position, Ours);
        }

        // As the game does when one swims into it.
        internal static void Hook(Fish fish, Bobber bobber) { target.Invoke(fish, new object[] { bobber.GetComponent<CircleCollider2D>(), bobber }); }

        // The likeliest of this water's that are.
        static FishData Needed(FishSpawner spot)
        {
            if (!lookedForOthers) need = Others.Find<Func<int, string>>("FarmRounds.Plugin", "FishNeed");
            lookedForOthers = true;
            var today = Seasons.Today(spot);
            if (need == null || today == null || today.drops == null) return null;
            return today.drops.Where(d => d.fish && d.dropChance > 0f).OrderByDescending(d => d.dropChance).Select(d => d.fish).FirstOrDefault(f => need(f.id) != null);
        }

        static float Far(Component thing, Vector3 from)
        {
            float x = thing.transform.position.x - from.x, y = (thing.transform.position.y - from.y) / Tilt;
            return (float)Math.Sqrt(x * x + y * y);
        }
    }
}
