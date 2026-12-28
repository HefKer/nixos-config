using UnityEngine;

namespace GiftNotes
{
    // The birthday card's picture, in pixels: o rim; gold L light, G; red p light, r, m shade.
    static class Present
    {
        static readonly string[] picture =
        {
            "...ooo...ooo...",
            "..oLGGo.oGGLo..",
            "..oGooGoGooGo..",
            "...oGGGGGGGo...",
            "ooooooGGGoooooo",
            "opprrroLorrrrmo",
            "oprrrroGorrrrmo",
            "ooooooooooooooo",
            ".oprrroLorrrmo.",
            ".oprrroGorrrmo.",
            ".oLGGGGGGGGGGo.",
            ".oprrroGorrrmo.",
            ".oprrroGorrrmo.",
            ".ormmmoGommmmo.",
            ".ooooooooooooo.",
        };
        static Sprite drawn;

        internal static Sprite Sprite { get { return drawn ? drawn : drawn = Draw(); } }

        static Sprite Draw()
        {
            int width = picture[0].Length, height = picture.Length;
            // Without smoothing, like the game's own pixel art.
            var texture = new Texture2D(width, height) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    texture.SetPixel(x, height - 1 - y, Paint(picture[y][x]));
            texture.Apply();
            return UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 24f);
        }

        static Color Paint(char pixel)
        {
            switch (pixel)
            {
                case 'o': return Rgb(58, 30, 16);
                case 'L': return Rgb(255, 248, 196);
                case 'G': return Rgb(255, 214, 90);
                case 'p': return Rgb(255, 150, 150);
                case 'r': return Rgb(232, 58, 70);
                case 'm': return Rgb(160, 28, 52);
                default: return new Color(0f, 0f, 0f, 0f);
            }
        }

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
    }
}
