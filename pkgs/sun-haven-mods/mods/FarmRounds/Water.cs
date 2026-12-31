using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Wish;

namespace FarmRounds
{
    // What bites where the player stands today and is still needed. A fish never caught isn't named.
    static class Water
    {
        const float SearchEvery = 10f, LookEvery = 2f, Near = 12f;

        static List<FishSpawner> spots;
        static float nextSearch, nextLook;
        static int searchedIn;

        internal static List<string> Lines { get; private set; }

        internal static void Forget()
        {
            spots = new List<FishSpawner>();
            Lines = new List<string>();
            nextSearch = nextLook = 0f;
            searchedIn = -1;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Look()
        {
            if (!Player.Instance || GameManager.SceneTransitioning || ScenePortalManager.ActiveSceneIndex < 0) return;
            var moved = searchedIn != ScenePortalManager.ActiveSceneIndex;
            if (!moved && Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + LookEvery;
            if (moved || Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + SearchEvery;
                searchedIn = ScenePortalManager.ActiveSceneIndex;
                spots = Object.FindObjectsOfType<FishSpawner>().ToList();
            }
            Lines = new List<string>();
            var at = Player.Instance.transform.position;
            // With a rod in hand, all of this area's water.
            var fishing = Player.Instance.UseItem is FishingRod;
            var bites = spots.Where(s => s && (fishing || Vector2.Distance(s.transform.position, at) <= Near)).Select(Today).Where(f => f != null && f.drops != null)
                .SelectMany(f => f.drops).Where(d => d.fish && d.dropChance > 0f).Select(d => d.fish.id).Distinct().ToList();
            var had = SingletonBehaviour<GameSave>.Instance.CurrentSave.characterData.Encylopdeia;
            var wanted = bites.Select(f => new { Fish = f, Why = LastChance.Why(f) }).Where(f => f.Why != null).ToList();
            foreach (var fish in wanted.Where(f => had.ContainsKey((short)f.Fish))) Lines.Add(LastChance.Name(fish.Fish) + " (" + fish.Why + ")");
            foreach (var some in wanted.Where(f => !had.ContainsKey((short)f.Fish)).GroupBy(f => f.Why)) Lines.Add((some.Count() == 1 ? "Something new" : some.Count() + " new kinds") + " (" + some.Key + ")");
        }

        // As the game picks from.
        static RandomFishArray Today(FishSpawner spot)
        {
            if (!spot.hasSeasonalFish) return spot.fish;
            var season = SingletonBehaviour<DayCycle>.Instance.Season;
            return season == Season.Spring ? spot.fishSpring : season == Season.Summer ? spot.fishSummer : season == Season.Fall ? spot.fishFall : spot.fishWinter;
        }
    }
}
