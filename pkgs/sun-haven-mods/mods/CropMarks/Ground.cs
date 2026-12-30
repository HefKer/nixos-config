using System;
using UnityEngine;

namespace CropMarks
{
    // One tile of ground in the game's pixel size: a soft fill, a light line, and a dark rim with its corners cut.
    public static class Ground
    {
        const int Size = 24;
        static Sprite blue, gold;

        public static Sprite Blue { get { return blue ? blue : blue = Draw(new Color(0.05f, 0.2f, 0.45f), new Color(0.55f, 0.85f, 1f), new Color(0.2f, 0.55f, 0.95f)); } }
        public static Sprite Gold { get { return gold ? gold : gold = Draw(new Color(0.45f, 0.25f, 0.02f), new Color(1f, 0.93f, 0.5f), new Color(1f, 0.75f, 0.15f)); } }

        static Sprite Draw(Color rim, Color line, Color fill)
        {
            var texture = new Texture2D(Size, Size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var side = Math.Min(x, Size - 1 - x);
                    var end = Math.Min(y, Size - 1 - y);
                    var inside = Math.Min(side, end);
                    var cut = side + end;
                    texture.SetPixel(x, y, cut < 2 ? new Color(0f, 0f, 0f, 0f) : inside == 0 || cut == 2 ? Faded(rim, 0.7f) : inside == 1 || cut == 3 ? Faded(line, 0.9f) : Faded(fill, 0.4f));
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 24f);
        }

        static Color Faded(Color color, float alpha) { return new Color(color.r, color.g, color.b, alpha); }
    }
}
