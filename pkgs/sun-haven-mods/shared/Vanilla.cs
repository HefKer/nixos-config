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
        // The same shape in brown, for what only shows or changes something: red ones do things.
        static readonly string[] brown =
        {
            "ollllllllo",
            "olLbbbbLlo",
            "olbBBBBblo",
            "olBBBBBBlo",
            "olLBBBBLlo",
            "ollllllllo",
            "oooooooooo",
            ".oooooooo.",
        };
        // What a list's heading stands on.
        static readonly string[] strip = { "ooo", "ooo", "ooo" };
        // The paper of a recipe's row, without its columns: d dark edge, l the line inside it, p paper.
        static readonly string[] paper =
        {
            "ddddd",
            "dllld",
            "dlpld",
            "dllld",
            "ddddd",
        };
        static Sprite button, quietButton, blank, dark;

        // Its text is in a child named Label.
        internal static Transform Button(string name, Transform parent, Vector2 anchor, Vector2 at, Vector2 size, TMP_Text like, float fontSize, UnityAction click, bool quiet = false)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            Place(box, parent, anchor, at, size);
            var image = box.GetComponent<Image>();
            if (quiet) Show(image, quietButton ? quietButton : quietButton = Draw(brown, new Vector4(3f, 4f, 3f, 3f)));
            else Show(image, button ? button : button = Draw(picture, new Vector4(3f, 4f, 3f, 3f)));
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

        // Text too long for its box ends in "...". The game's font needs twice its size in height, and TextMeshPro drops a line it can't fit altogether.
        internal static void Cut(TextMeshProUGUI text, int lines = 1)
        {
            var rect = text.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, System.Math.Max(rect.sizeDelta.y, text.fontSize * (1f + 1.1f * lines)));
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableWordWrapping = lines > 1;
        }

        internal static void Paper(Image image) { Show(image, blank ? blank : blank = Draw(paper, new Vector4(2f, 2f, 2f, 2f))); }

        internal static void Strip(Image image) { Show(image, dark ? dark : dark = Draw(strip, new Vector4(1f, 1f, 1f, 1f))); }

        static void Show(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            // A pixel of the picture is one unit of the screen layout, as in the game's own art.
            image.pixelsPerUnitMultiplier = 1f / image.pixelsPerUnit;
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

        static Sprite Draw(string[] picture, Vector4 border)
        {
            int width = picture[0].Length, height = picture.Length;
            var texture = new Texture2D(width, height) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    texture.SetPixel(x, height - 1 - y, Paint(picture[y][x]));
            texture.Apply();
            // `border`, left, bottom, right, top: what keeps its size when the button is wider.
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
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
                case 'd': return Rgb(68, 14, 4);
                case 'b': return Rgb(94, 58, 34);
                case 'B': return Rgb(118, 76, 46);
                case 'L': return Rgb(226, 190, 150);
                case 'l': return Rgb(206, 162, 132);
                case 'p': return Rgb(196, 170, 122);
                default: return new Color(0f, 0f, 0f, 0f);
            }
        }

        internal static readonly Color Gold = Rgb(255, 215, 100);
        // For words on paper.
        internal static readonly Color Ink = Rgb(72, 14, 4);

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
    }
}
