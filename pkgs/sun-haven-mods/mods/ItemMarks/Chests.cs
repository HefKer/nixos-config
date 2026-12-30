using System.Collections.Generic;
using System.Linq;
using Shared;
using UnityEngine;
using Wish;

namespace ItemMarks
{
    // An arrow over each chest around the player that holds the item last looked at.
    static class Chests
    {
        internal const string ArrowName = "ItemMarksArrow";
        // A window blurs the world behind it, so the arrows outlast it.
        const float Linger = 6f;

        static readonly Dictionary<Chest, SpriteRenderer> arrows = new Dictionary<Chest, SpriteRenderer>();
        static int lit;
        static float until;

        internal static void Clear()
        {
            foreach (var arrow in arrows.Values)
                if (arrow) Object.Destroy(arrow.gameObject);
            arrows.Clear();
            lit = 0;
        }

        internal static void Look(int hovered)
        {
            if (hovered != 0)
            {
                lit = hovered;
                until = Time.unscaledTime + Linger;
            }
            if (lit == 0) return;
            if (Time.unscaledTime > until || Cutscene.Active)
            {
                Clear();
                return;
            }
            foreach (var chest in Stock.Live)
            {
                SpriteRenderer arrow;
                arrows.TryGetValue(chest, out arrow);
                var on = chest.sellingInventory.GetAmount(lit) > 0;
                if (!arrow && on) arrows[chest] = arrow = Draw(chest);
                if (arrow && arrow.gameObject.activeSelf != on) arrow.gameObject.SetActive(on);
            }
        }

        static SpriteRenderer Draw(Chest chest)
        {
            var arrow = new GameObject(ArrowName).AddComponent<SpriteRenderer>();
            var place = arrow.transform;
            place.SetParent(chest.transform, false);
            var center = chest.RealCenter;
            var corner = chest.transform.position;
            // The camera looks down at an angle: up on screen is north and towards it in equal parts.
            place.localPosition = new Vector3(center.x - corner.x, center.y - corner.y + 1f, center.z - corner.z - 1f);
            place.localScale = new Vector3(1f, 1.4142135f, 1f);
            arrow.sortingOrder = 100;
            arrow.sprite = Badge.Down.Sprite;
            return arrow;
        }

        internal static string Line(int id)
        {
            var held = Stock.InChests(id);
            if (held.Count == 0) return null;
            var where = held.Count == 1 ? held[0].Key : string.Join(", ", held.Select(h => h.Key + " " + h.Value).ToArray());
            return "<b>In chests:</b> " + held.Sum(h => h.Value) + " (" + where + ")";
        }
    }
}
