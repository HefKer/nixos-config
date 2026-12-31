using System.Reflection;
using HarmonyLib;
using Shared;
using UnityEngine;
using Wish;

namespace GiftNotes
{
    // Whoever the player talks with or picks a gift for stands still, and a while longer if the player stays beside them.
    static class Waiting
    {
        const float Linger = 10f, Near = 4f;

        static FieldInfo faced;
        static NPCAI who;
        static Direction facing;
        static float until;

        internal static void Start()
        {
            // The way they looked before the game turned them to the player.
            faced = Parts.Need(AccessTools.DeclaredField(typeof(NPCAI), "previousFacingDirection"));
            who = null;
        }

        internal static void Hold(NPCAI npc)
        {
            if (who != npc)
            {
                Release();
                who = npc;
                facing = npc.watchingPlayer ? (Direction)faced.GetValue(npc) : npc.FacingDirection;
            }
            npc.watchingPlayer = true;
            until = Time.unscaledTime + Linger;
        }

        // The game lets them go 1.5 seconds after its own talks, and not at all watches over our gift list.
        internal static void Tick()
        {
            if (ReferenceEquals(who, null)) return;
            // A scene of the story moves its people itself.
            if (!who || !Player.Instance || Cutscene.Active || GameManager.SceneTransitioning)
            {
                who = null;
                return;
            }
            var busy = DialogueController.Instance.DialogueOnGoing || UIHandler.InventoryOpen;
            if (busy) until = Time.unscaledTime + Linger;
            Vector2 here = Player.Instance.transform.position, there = who.transform.position;
            if (busy || Time.unscaledTime < until && Vector2.Distance(here, there) < Near) who.watchingPlayer = true;
            else Release();
        }

        static void Release()
        {
            if (who)
            {
                who.watchingPlayer = false;
                who.FacingDirection = facing;
            }
            who = null;
        }
    }
}
