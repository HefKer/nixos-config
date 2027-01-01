using System;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;
using Shared;
using UnityEngine;
using Wish;

namespace WarpHome
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.warphome";
        public const string Name = "Warp Home";

        const string Warping = "warping home and back";
        // Where the game's own teleport spell lands.
        const string Farm = "2playerfarm";
        static readonly Vector2 Door = new Vector2(366f, 124f);
        // Fights, and places that start anew or are paid for each time one enters.
        static readonly Regex once = new Regex("dungeon|arena|boss|mines(small|medium|large)$", RegexOptions.IgnoreCase);

        static Parts parts;
        static ConfigEntry<KeyCode> key;
        // Where the last warp home was from, for the rest of that day.
        static string from;
        static Vector2 spot;
        static int day;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            from = null;
            key = Config.Bind("Warp", "Key", KeyCode.H, "Takes you to your farm from anywhere, and from there back to where you were. None turns it off.");
            Logger.LogInfo(Name + " loaded: " + parts.State(Warping, key.Value != KeyCode.None));
        }

        void Update()
        {
            parts.Tell();
            if (parts.Off(Warping)) return;
            try
            {
                if (Input.GetKeyDown(key.Value)) Press();
            }
            catch (Exception e) { parts.TurnOff(Warping, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Press()
        {
            var player = Player.Instance;
            // Also while the key is a letter being typed.
            if (!player || !PlayerInput.AllowInput || UIHandler.InventoryOpen || player.pause || GameManager.SceneTransitioning || player.Teleporting || player.Dying || player.Sleeping || player.InMineCart) return;
            // The clock stands still during festivals and the story's fights, which have to end their own way.
            if (Cutscene.Active || Cutscene.DelayedStart || Cutscene.WithinMultipartCutscene || !SingletonBehaviour<DayCycle>.Instance.IncrementTime)
            {
                Say("You can't warp from here");
                return;
            }
            if (player.InCombat)
            {
                Say("Not in the middle of a fight");
                return;
            }
            if (!player.Grounded) return;
            if (from != null && day != DayCycle.Day) from = null;
            var here = ScenePortalManager.ActiveSceneName;
            if (from != null && (here == Farm || Ours(here)))
            {
                var to = from;
                from = null;
                Go(spot, to);
                return;
            }
            if (here == Farm)
            {
                Say("You are home already");
                return;
            }
            from = once.IsMatch(here) ? null : here;
            spot = player.transform.position;
            day = DayCycle.Day;
            Go(Door, Farm);
            if (from == null) Say("There is no warp back to there");
        }

        // A building of the player's own. The farms in the other towns are places like any other.
        static bool Ours(string here)
        {
            SceneSettings settings;
            return !here.EndsWith("Farm", StringComparison.Ordinal) && SceneSettingsManager.Instance.sceneNameDictionary.TryGetValue(here, out settings) && settings && settings.playerMap;
        }

        static void Go(Vector2 to, string where)
        {
            Player.Instance.UnMount();
            SingletonBehaviour<ScenePortalManager>.Instance.ChangeScene(to, where);
        }

        static void Say(string text) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(text); }
    }
}
