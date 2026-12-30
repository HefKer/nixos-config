// Compiled into each mod: what a mod can lose on its own, one named part at a time.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Wish;

namespace Shared
{
    // A part's first failure turns it off until the next launch, logs why, and tells the player once.
    internal class Parts
    {
        readonly string mod;
        readonly ManualLogSource log;
        readonly HashSet<string> off = new HashSet<string>();
        readonly Queue<string> untold = new Queue<string>();

        internal Parts(string mod, ManualLogSource log)
        {
            this.mod = mod;
            this.log = log;
        }

        internal bool Off(string part) { return off.Contains(part); }

        internal void Start(string part, Action start)
        {
            try { start(); }
            catch (Exception e) { TurnOff(part, e); }
        }

        internal void TurnOff(string part, Exception why)
        {
            if (!off.Add(part)) return;
            log.LogError(mod + ": " + part + " is off: " + why);
            untold.Enqueue(mod + ": " + part + " is off, the game changed");
        }

        internal string State(string part, bool on = true)
        {
            return part + (on && !Off(part) ? " on" : " off");
        }

        // Call from the plugin's Update: messages wait until the player is in a world.
        internal void Tell()
        {
            if (untold.Count == 0) return;
            try { Show(); }
            catch (Exception e)
            {
                untold.Clear();
                log.LogWarning(mod + ": no on-screen message, " + e.Message);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void Show()
        {
            if (!Player.Instance || !SingletonBehaviour<NotificationStack>.Instance) return;
            SingletonBehaviour<NotificationStack>.Instance.SendNotification(untold.Dequeue());
        }

        // The character's own file for a mod's state, beside the saves, so every profile reads the same one.
        internal static string Beside(string folder)
        {
            var save = SingletonBehaviour<GameSave>.Instance.CurrentSave;
            var name = string.IsNullOrWhiteSpace(save.fileName) ? save.characterData.characterName : Path.GetFileNameWithoutExtension(save.fileName);
            return Path.Combine(Path.Combine(Application.persistentDataPath, folder), string.Join("_", name.Split(Path.GetInvalidFileNameChars())) + ".txt");
        }

        internal static T Need<T>(T member, [CallerLineNumber] int line = 0) where T : MemberInfo
        {
            if (member == null) throw new MissingMemberException("the game no longer has what line " + line + " looks up");
            return member;
        }

        internal static HarmonyMethod Patch(Type plugin, string method)
        {
            return new HarmonyMethod(Need(AccessTools.DeclaredMethod(plugin, method)));
        }
    }
}
