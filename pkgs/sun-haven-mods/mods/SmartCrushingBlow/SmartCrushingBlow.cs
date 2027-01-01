using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace SmartCrushingBlow
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.smartcrushingblow";
        public const string Name = "Smart Crushing Blow";

        const string Aiming = "choosing the rocks", Telling = "the skill's new text";
        const string Skill = "Mining8a", Nearby = "nearby nodes";
        // The game's ground is tilted: a step north is this much longer than one east.
        const float Tilt = 1.4142135f;
        // Stone, Elven Stone and Dead Stone. Anything else in a rock is worth more.
        static readonly int[] plain = { 2001, 2021, 2015 };

        static Parts parts;
        static ConfigEntry<bool> on;
        static ConfigEntry<int> rocks;
        static FieldInfo needs, strength, health, full, holds, there;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            on = Config.Bind("Crushing Blow", "Choose the rocks", true, "The skill's splash damage goes anywhere around: ores first, then pots and crates, then the stones farthest from you. Off: to everything close to the rock you hit, as in the game.");
            rocks = Config.Bind("Crushing Blow", "Rocks", 6, new ConfigDescription("How many rocks, pots and crates one splash hits.", new AcceptableValueRange<int>(1, 20)));
            var harmony = new Harmony(Id);
            parts.Start(Aiming, () =>
            {
                needs = Parts.Need(AccessTools.DeclaredField(typeof(Rock), "_requiredPower"));
                health = Parts.Need(AccessTools.DeclaredField(typeof(Rock), "_currentHealth"));
                full = Parts.Need(AccessTools.DeclaredField(typeof(Rock), "_health"));
                holds = Parts.Need(AccessTools.DeclaredField(typeof(Rock), "_itemData"));
                there = Parts.Need(AccessTools.DeclaredField(typeof(Forageable), "data"));
                strength = Parts.Need(AccessTools.DeclaredField(typeof(Pickaxe), "_breakingPower"));
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(Pickaxe), "Action")), transpiler: Parts.Patch(typeof(Plugin), "Aim"));
            });
            parts.Start(Telling, () => harmony.Patch(Parts.Need(AccessTools.DeclaredPropertyGetter(typeof(SkillNode), "SkillDescription")), postfix: Parts.Patch(typeof(Plugin), "AfterDescription")));
            Logger.LogInfo(Name + " loaded: " + parts.State(Aiming, on.Value) + ", " + parts.State(Telling, on.Value));
        }

        void Update() { parts.Tell(); }

        // The chance and the damage stay the game's: only its list of rocks is another.
        static IEnumerable<CodeInstruction> Aim(IEnumerable<CodeInstruction> codes)
        {
            var all = codes.ToList();
            var asks = all.Where(Asks).ToList();
            if (asks.Count != 1) throw new MissingMethodException("a pickaxe looks for rocks around it " + asks.Count + " times");
            var at = all.IndexOf(asks[0]);
            all[at].operand = Parts.Need(AccessTools.DeclaredMethod(typeof(Plugin), "Choose"));
            all.Insert(at, new CodeInstruction(OpCodes.Ldarg_0));
            return all;
        }

        static bool Asks(CodeInstruction code)
        {
            var method = code.operand as MethodInfo;
            return method != null && method.Name == "CircleCast" && method.DeclaringType == typeof(Utilities) && method.ReturnType == typeof(List<Rock>) && method.GetParameters().Length == 2;
        }

        static List<Rock> Choose(Vector2 center, float radius, Pickaxe pickaxe)
        {
            if (on.Value && !parts.Off(Aiming))
            {
                try { return Best(center, pickaxe); }
                catch (Exception e) { parts.TurnOff(Aiming, e); }
            }
            return Utilities.CircleCast<Rock>(center, radius);
        }

        // Among equals, one already cracked comes first, so they break instead of all being chipped.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<Rock> Best(Vector2 hit, Pickaxe pickaxe)
        {
            var power = (int)strength.GetValue(pickaxe);
            var player = Player.Instance.transform.position;
            // Rocks of quests and bosses do more than break.
            var stand = UnityEngine.Object.FindObjectsOfType<Rock>()
                .Where(r => r.GetType() == typeof(Rock) && !r.Dying && (float)needs.GetValue(r) <= power && Far(r, hit) > 0.01f);
            var chosen = stand.Cast<Decoration>().Concat(UnityEngine.Object.FindObjectsOfType<Forageable>().Where(Breaks).Cast<Decoration>())
                .OrderBy(Turn).ThenBy(d => Cracked(d as Rock) ? 0 : 1).ThenByDescending(d => Far(d, player))
                .Take(rocks.Value).ToList();
            // The game's own splash is for rocks alone; any hit breaks these.
            foreach (var pot in chosen.OfType<Forageable>()) pot.Break();
            return chosen.OfType<Rock>().ToList();
        }

        static bool Breaks(Forageable thing)
        {
            var data = (ForageableSaveData)there.GetValue(thing);
            return thing.GetType() == typeof(Forageable) && thing.collectionType == ForageCollectType.Breakable && data != null && data.active;
        }

        static int Turn(Decoration thing)
        {
            var rock = thing as Rock;
            return !rock ? 1 : Plain(rock) ? 2 : 0;
        }

        static bool Cracked(Rock rock) { return rock && (float)health.GetValue(rock) < (float)full.GetValue(rock); }

        static bool Plain(Rock rock)
        {
            var item = (ItemData)holds.GetValue(rock);
            return !item || plain.Contains(item.id);
        }

        static float Far(Decoration thing, Vector2 from)
        {
            float x = thing.Center.x - from.x, y = (thing.Center.y - from.y) / Tilt;
            return x * x + y * y;
        }

        static void AfterDescription(SkillNode __instance, ref string __result)
        {
            if (!on.Value || parts.Off(Aiming) || parts.Off(Telling)) return;
            try { __result = Describe(__instance, __result); }
            catch (Exception e) { parts.TurnOff(Telling, e); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Describe(SkillNode node, string text)
        {
            return node.nodeName == Skill ? text.Replace(Nearby, rocks.Value + " others: ores first, then pots and crates, then the farthest stones") : text;
        }
    }
}
