// Compiled into each mod: buttons and text that look like the game's own.
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Shared
{
    internal static class Vanilla
    {
        // The green the game writes a finished quest step in.
        internal const string Green = "#92FF86";

        // The game's red button: o dark edge, g gold rim, G its corners, s shade, r red.
        static readonly string[] picture =
        {
            "oggggggggo",
            "ogGssssGgo",
            "ogsrrrrsgo",
            "ogrrrrrrgo",
            "ogGrrrrGgo",
            "oggggggggo",
            "oooooooooo",
            ".oooooooo.",
        };
        static Sprite button;

        // Its text is in a child named Label.
        internal static Transform Button(string name, Transform parent, Vector2 anchor, Vector2 at, Vector2 size, TMP_Text like, float fontSize, UnityAction click)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            Place(box, parent, anchor, at, size);
            var image = box.GetComponent<Image>();
            image.sprite = button ? button : button = Draw();
            image.type = Image.Type.Sliced;
            // A pixel of the picture is one unit of the screen layout, as in the game's own art.
            image.pixelsPerUnitMultiplier = 1f / image.pixelsPerUnit;
            box.GetComponent<Button>().onClick.AddListener(click);
            // Above the rim's thicker lower edge.
            var label = Label("Label", box.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), size, like, fontSize);
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            return box.transform;
        }

        // Text in another one's font, outline and colour.
        internal static TextMeshProUGUI Label(string name, Transform parent, Vector2 anchor, Vector2 at, Vector2 size, TMP_Text like, float fontSize)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            Place(box, parent, anchor, at, size);
            var text = box.GetComponent<TextMeshProUGUI>();
            text.font = like.font;
            text.fontSharedMaterial = like.fontSharedMaterial;
            text.fontSize = fontSize;
            text.color = like.color;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return text;
        }

        internal static RectTransform Place(GameObject what, Transform parent, Vector2 anchor, Vector2 at, Vector2 size)
        {
            var rect = what.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = at;
            rect.sizeDelta = size;
            return rect;
        }

        static Sprite Draw()
        {
            int width = picture[0].Length, height = picture.Length;
            var texture = new Texture2D(width, height) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    texture.SetPixel(x, height - 1 - y, Paint(picture[y][x]));
            texture.Apply();
            // Left, bottom, right, top: what keeps its size when the button is wider.
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(3f, 4f, 3f, 3f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static Color Paint(char pixel)
        {
            switch (pixel)
            {
                case 'o': return Rgb(72, 14, 4);
                case 'g': return Rgb(255, 205, 148);
                case 'G': return Rgb(255, 215, 100);
                case 's': return Rgb(144, 51, 3);
                case 'r': return Rgb(161, 38, 30);
                default: return new Color(0f, 0f, 0f, 0f);
            }
        }

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
    }
}
