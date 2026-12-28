using UnityEngine;

namespace MuseumMarks
{
    // A little temple in pixels: o rim, L light, G gold, S shade.
    public static class Badge
    {
        static readonly string[] picture =
        {
            ".....o.....",
            "...ooLoo...",
            ".ooLLGGGoo.",
            "oLLGGGGGGSo",
            "ooooooooooo",
            ".oLoLoLoLo.",
            ".oLoGoGoSo.",
            ".oGoGoGoSo.",
            "oLLGGGGGGSo",
            "ooooooooooo",
        };

        public static readonly int Width = picture[0].Length, Height = picture.Length;
        static Sprite drawn;

        public static Sprite Sprite { get { return drawn ? drawn : drawn = Draw(); } }

        static Sprite Draw()
        {
            // Without smoothing, like the game's own pixel art.
            var texture = new Texture2D(Width, Height) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                    texture.SetPixel(x, Height - 1 - y, Paint(picture[y][x]));
            texture.Apply();
            return UnityEngine.Sprite.Create(texture, new Rect(0f, 0f, Width, Height), new Vector2(0.5f, 0.5f), 24f);
        }

        static Color Paint(char pixel)
        {
            switch (pixel)
            {
                case 'o': return Rgb(58, 30, 16);
                case 'L': return Rgb(255, 248, 196);
                case 'G': return Rgb(255, 226, 110);
                case 'S': return Rgb(201, 128, 38);
                default: return new Color(0f, 0f, 0f, 0f);
            }
        }

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
    }
}
