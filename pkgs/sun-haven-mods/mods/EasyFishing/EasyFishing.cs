using System;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Shared;
using UnityEngine;
using UnityEngine.Events;
using Wish;

namespace EasyFishing
{
    [BepInPlugin(Id, Name, "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "hefker.sunhaven.easyfishing";
        public const string Name = "Easy Fishing";

        const string Calling = "fish coming to the bobber", Choosing = "needed fish first", Catching = "catching by itself", Again = "casting again";
        // In seconds: until it bites, from the bite to the pull, how long the rod is held back, and between two tries.
        const float Bite = 1f, Pull = 0.4f, Hold = 0.35f, Retry = 3f;
        // From this hour on the day is nearly over.
        const int Late = 23, Dawn = 6;

        static Parts parts;
        static ConfigEntry<bool> call, choose, catches, again;

        static FishingRod rod;
        static Fish fish;
        // What the last cast was like, to do it again.
        static Vector2 way;
        static float power;
        static Vector3 stood;
        // Going: casts again after a catch. Pulled: the line came in with something on it. Aiming: the next cast goes where the last one went.
        static bool landed, going, pulled, aiming, casting, bitten;
        static float biteAt, castAt, callAt;

        void Awake()
        {
            parts = new Parts(Name, Logger);
            rod = null;
            Forget();
            Waters.Forget();
            call = Config.Bind("Fish", "Come to the bobber", true, "Fish come to your bobber from anywhere around, and there is always one. Off: only fish that swim past it, as in the game. Always off online.");
            choose = Config.Bind("Fish", "Needed ones first", true, "What bites is a fish the museum, a quest or a dish not eaten yet still needs, as long as that water has one this season. Needs the one above, and Farm Rounds.");
            catches = Config.Bind("Line", "Catch by itself", true, "Fish bite soon and are pulled in by themselves, without the minigame or the message to click away. Each counts as a perfect catch.");
            again = Config.Bind("Line", "Cast again", true, "After a catch the line goes out again, until you move, click, fill your bag or it gets late.");
            var harmony = new Harmony(Id);
            parts.Start(Calling, Waters.Start);
            parts.Start(Choosing, () => { });
            parts.Start(Catching, () =>
            {
                Line.Start();
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(DialogueController), "PushDialogue")), Parts.Patch(typeof(Plugin), "BeforeDialogue"));
            });
            parts.Start(Again, () =>
            {
                Line.Start();
                harmony.Patch(Parts.Need(AccessTools.DeclaredMethod(typeof(UseItem), "GetOffset", new Type[0])), postfix: Parts.Patch(typeof(Plugin), "AfterAim"));
            });
            Logger.LogInfo(Name + " loaded: " + parts.State(Calling, call.Value) + ", " + parts.State(Choosing, choose.Value) + ", " + parts.State(Catching, catches.Value) + ", " + parts.State(Again, again.Value));
        }

        static void Forget()
        {
            fish = null;
            landed = going = pulled = aiming = casting = bitten = false;
            callAt = 0f;
        }

        static bool On(ConfigEntry<bool> option, string part) { return option.Value && !parts.Off(part); }

        static void Try(string part, Action work)
        {
            try { work(); }
            catch (Exception e)
            {
                parts.TurnOff(part, e);
                Forget();
            }
        }

        static void Say(string text) { SingletonBehaviour<NotificationStack>.Instance.SendNotification(text); }

        void Update()
        {
            parts.Tell();
            if (!Line.Known) return;
            if (!Player.Instance || GameManager.SceneTransitioning)
            {
                Forget();
                return;
            }
            var held = Player.Instance.UseItem as FishingRod;
            if (held != rod) Forget();
            rod = held;
            if (!rod) return;
            if (Line.Out(rod)) OnTheLine();
            else if (On(again, Again)) Try(Again, Ashore);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void OnTheLine()
        {
            casting = false;
            if (rod.Reeling || !rod.ReadyForFish) return;
            if (!landed)
            {
                landed = true;
                aiming = pulled = bitten = false;
                fish = null;
                callAt = 0f;
                way = Line.Way(rod);
                power = Line.Power(rod);
                stood = Player.Instance.transform.position;
                going = On(again, Again);
            }
            if (going && Walks())
            {
                going = false;
                Try(Again, () => Line.Cancel(rod));
                return;
            }
            if (On(call, Calling) && !GameManager.Multiplayer && !fish && !rod.CurrentFish && Time.unscaledTime >= callAt) Try(Calling, Call);
            if (On(catches, Catching)) Try(Catching, Catch);
        }

        // Once per cast, and again when one got away.
        static void Call()
        {
            if (callAt > 0f && rod.TargetFish) return;
            callAt = Time.unscaledTime + Retry;
            var bobber = Line.Bobber(rod);
            var comes = Waters.Call(bobber.transform.position, On(choose, Choosing), e => parts.TurnOff(Choosing, e));
            if (!comes || comes == rod.TargetFish) return;
            if (rod.TargetFish) rod.TargetFish.Flee();
            Waters.Hook(comes, bobber);
        }

        // The game's own bite and pull, without the waiting and the minigame between them.
        static void Catch()
        {
            var bobber = Line.Bobber(rod);
            if (!fish)
            {
                fish = rod.CurrentFish ? rod.CurrentFish : rod.TargetFish;
                if (!fish) return;
                // Ends what the game had planned for it, and keeps the others off.
                fish.Flee();
                rod.TargetFish = fish;
                biteAt = Time.unscaledTime + Bite;
                bitten = false;
            }
            if (!bitten && Time.unscaledTime >= biteAt)
            {
                bitten = true;
                rod.CurrentFish = fish;
                bobber.Bite();
            }
            if (!bitten || Time.unscaledTime < biteAt + Pull) return;
            bobber.ResetMiniGame();
            rod.CurrentFish = fish;
            if (!Line.PullIn(rod, way)) return;
            pulled = true;
            landed = false;
            fish = null;
        }

        static void Ashore()
        {
            landed = false;
            fish = null;
            // Also after a minigame the player won.
            if (rod.Reeling) pulled = true;
            if (rod.Reeling || !going) return;
            // Without a catch it was the player who took the line in.
            if (!casting && !pulled || Walks() || Far())
            {
                if (casting) Line.Cancel(rod);
                casting = going = aiming = false;
                return;
            }
            if (casting)
            {
                if (Time.unscaledTime < castAt) return;
                casting = pulled = false;
                Line.Throw(rod, way, power);
                return;
            }
            if (Line.Busy(rod) || UIHandler.InventoryOpen || DialogueController.Instance.DialogueOnGoing || Cutscene.Active) return;
            var hour = SingletonBehaviour<DayCycle>.Instance.Time.Hour;
            var why = Full() ? "your bag is full" : hour >= Late || hour < Dawn ? "it is late" : null;
            if (why != null)
            {
                going = false;
                Say("No more fishing: " + why);
                return;
            }
            aiming = true;
            if (!Line.Raise(rod, way)) return;
            casting = true;
            castAt = Time.unscaledTime + Hold;
        }

        static bool Walks() { return PlayerInput.GetAxis("Horizontal") != 0f || PlayerInput.GetAxis("Vertical") != 0f; }

        static bool Far()
        {
            var at = Player.Instance.transform.position;
            return Math.Abs(at.x - stood.x) + Math.Abs(at.y - stood.y) > 0.5f;
        }

        static bool Full() { return !Supply.Bag.Items.Take(Supply.BagEnd).Any(s => s.amount == 0 || s.item.ID() == 0); }

        // Away from the mouse, which may be anywhere by now.
        static void AfterAim(UseItem __instance, ref Vector2 __result)
        {
            if (aiming && __instance == rod) __result = way;
        }

        // "You caught a Bluegill!" stops everything for a click. What lands in the bag is told at the side anyway.
        static bool BeforeDialogue(UnityAction onComplete)
        {
            if (!pulled || onComplete == null || !On(catches, Catching) || !FromRod(onComplete.Method.DeclaringType)) return true;
            onComplete();
            return false;
        }

        static bool FromRod(Type type)
        {
            while (type != null && type != typeof(FishingRod)) type = type.DeclaringType;
            return type != null;
        }
    }
}
