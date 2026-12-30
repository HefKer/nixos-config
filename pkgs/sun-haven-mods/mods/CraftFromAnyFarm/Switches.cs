using System.Linq;
using Shared;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CraftFromAnyFarm
{
    // Switches that look like the crafting window's own, whose pictures and text they use.
    static class Switches
    {
        internal const string Prefix = "CraftFromAnyFarm ";

        internal static Toggle Add(string name, string label, Toggle like, Transform parent, float fontSize, UnityAction<bool> onChange)
        {
            var words = like.GetComponentsInChildren<TextMeshProUGUI>(true).First();
            var box = new GameObject(Prefix + name, typeof(RectTransform), typeof(Image), typeof(Toggle));
            Vanilla.Place(box, parent, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(12f, 12f));
            var back = Picture(box, (Image)like.targetGraphic);
            var mark = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            Vanilla.Place(mark, box.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(12f, 12f));
            var text = Vanilla.Label("Label", box.transform, new Vector2(1f, 0.5f), new Vector2(3f, 0f), new Vector2(110f, 14f), words, fontSize);
            text.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
            // The words switch it too, as in the game.
            text.raycastTarget = true;
            text.text = label;
            var toggle = box.GetComponent<Toggle>();
            toggle.targetGraphic = back;
            toggle.graphic = Picture(mark, (Image)like.graphic);
            toggle.onValueChanged.AddListener(onChange);
            return toggle;
        }

        static Image Picture(GameObject box, Image like)
        {
            var image = box.GetComponent<Image>();
            image.sprite = like.sprite;
            image.color = like.color;
            return image;
        }
    }
}
