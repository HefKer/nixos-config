using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using TMPro;
using UnityEngine;
using Wish;

namespace WhatToDo
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.whattodo";
        public const string Name = "What To Do";
        public const string ButtonName = "WhatToDoButton";

        const string Whole = "the to-do page";
        // People, quests and the farms' count take a moment to load. Until then nothing counts as done.
        const float Settled = 30f, CheckEvery = 10f;

        static Parts parts;
        internal static Dictionary<string, ConfigEntry<bool>> Sections;
        static ConfigEntry<bool> remind, lead;
        static FieldInfo boardType;
        static float inWorldSince, nextCheck;
        static HashSet<string> notes;
        static string notesOf;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            inWorldSince = -1f;
            nextCheck = 0f;
            notes = null;
            notesOf = null;
            Sections = new Dictionary<string, ConfigEntry<bool>>();
            foreach (var section in Tasks.Sections) Sections[section] = Config.Bind("Sections", section, true, "The page lists these. Its own switches change this.");
            remind = Config.Bind("Festivals", "Tell the evening before", true, "At 6 pm the day before a festival a message says when it starts and what its stalls take.");
            lead = Config.Bind("Festivals", "Lead there on the day", true, "Once a festival starts, Quest Guide's arrow leads to whoever takes you there, unless it leads somewhere else already.");
            Stock.Forget();
            parts.Start(Whole, () =>
            {
                Farm.Read("chests.txt");
                Recipes.Read("recipes.txt");
                Tasks.Start();
                Festivals.Start();
                Page.Start();
                boardType = Parts.Need(AccessTools.DeclaredField(typeof(BulletinBoard), "bulletinBoardType"));
                var harmony = new Harmony(Id);
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(BulletinBoard), "Initialize")), postfix: Parts.Patch(typeof(Plugin), "AfterBoard"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(UIHandler), "OpenInventory")), postfix: Parts.Patch(typeof(Plugin), "AfterBag"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Whole));
        }

        void Update()
        {
            parts.Tell();
            Try(Tick);
        }

        internal static void Try(Action action)
        {
            if (parts.Off(Whole)) return;
            try { action(); }
            catch (Exception e)
            {
                parts.TurnOff(Whole, e);
                try { Page.Drop(); }
                catch (Exception) { }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Tick()
        {
            if (!Player.Instance)
            {
                inWorldSince = -1f;
                return;
            }
            if (GameManager.SceneTransitioning || ScenePortalManager.ActiveSceneIndex < 0) return;
            if (inWorldSince < 0f) inWorldSince = Time.unscaledTime;
            Tasks.Visit(ScenePortalManager.ActiveSceneName);
            Page.Tick();
            if (Time.unscaledTime < nextCheck || Time.unscaledTime < inWorldSince + Settled) return;
            nextCheck = Time.unscaledTime + CheckEvery;
            Tasks.Check();
            Festivals.Tick(remind.Value, lead.Value);
        }

        internal static void Say(string text) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(text); }

        static void AfterBag(UIHandler __instance) { Try(() => AddToBag(__instance)); }

        // Beside Crafting Book's button, between the bag's sorting and its trash can.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AddToBag(UIHandler ui)
        {
            var row = ui._inventoryUI.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "UtilityButtons");
            if (!row) throw new MissingMemberException("the bag has no row of buttons");
            if (row.Find(ButtonName)) return;
            var font = ui._inventoryUI.transform.GetComponentsInChildren<TextMeshProUGUI>(true).First();
            var button = Vanilla.Button(ButtonName, row, new Vector2(0.5f, 0.5f), new Vector2(10.5f, -63f), new Vector2(45f, 20f), font, 12f, () => Try(Page.Open));
            Sheet.Text(button).text = "To do";
        }

        static void AfterBoard(BulletinBoard __instance) { Try(() => Note(boardType.GetValue(__instance).ToString(), true)); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Note(string line, bool on)
        {
            if (!(on ? Notes.Add(line) : Notes.Remove(line))) return;
            Directory.CreateDirectory(Path.GetDirectoryName(notesOf));
            File.WriteAllLines(notesOf, notes.ToArray());
        }

        // The boards and places the player has been at, so nothing is told of before, and the quests to ignore.
        internal static HashSet<string> Notes
        {
            get
            {
                var file = Parts.Beside("WhatToDo");
                if (notes != null && file == notesOf) return notes;
                notesOf = file;
                return notes = new HashSet<string>(File.Exists(file) ? File.ReadAllLines(file) : new string[0]);
            }
        }
    }
}
