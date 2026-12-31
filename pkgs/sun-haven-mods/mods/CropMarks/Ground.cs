using System;
using System.Collections.Generic;
using UnityEngine;

namespace CropMarks
{
    // One tile of ground in the game's pixel size: a soft fill, a light line, and a dark rim with its corners cut.
    public static class Ground
    {
        public const int Tile = 24;
        // A rock or trunk fills its own tile, so its mark reaches out this far.
        const int Reach = 4;
        static Sprite blue, gold;
        // Each mark without its fill, for what hides behind something.
        static readonly Dictionary<Sprite, Sprite> edges = new Dictionary<Sprite, Sprite>();
        static readonly Dictionary<int, Sprite> around = new Dictionary<int, Sprite>();

        public static Sprite Blue { get { return blue ? blue : blue = Draw(Tile, Tile, new Color(0.05f, 0.2f, 0.45f), new Color(0.55f, 0.85f, 1f), new Color(0.2f, 0.55f, 0.95f)); } }
        public static Sprite Gold { get { return gold ? gold : gold = Golden(Tile, Tile); } }

        public static Sprite Around(int wide, int high)
        {
            Sprite known;
            if (!around.TryGetValue(wide * 1000 + high, out known) || !known) around[wide * 1000 + high] = known = Golden(wide + 2 * Reach, high + 2 * Reach);
            return known;
        }

        static Sprite Golden(int wide, int high) { return Draw(wide, high, new Color(0.45f, 0.25f, 0.02f), new Color(1f, 0.93f, 0.5f), new Color(1f, 0.75f, 0.15f)); }

        public static Sprite Edge(Sprite of) { return edges[of]; }

        static Sprite Draw(int wide, int high, Color rim, Color line, Color fill)
        {
            var mark = Draw(wide, high, rim, line, Faded(fill, 0.4f), 0.9f);
            edges[mark] = Draw(wide, high, rim, line, new Color(0f, 0f, 0f, 0f), 1f);
            return mark;
        }

        static Sprite Draw(int wide, int high, Color rim, Color line, Color fill, float strong)
        {
            var texture = new Texture2D(wide, high) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < high; y++)
                for (var x = 0; x < wide; x++)
                {
                    var side = Math.Min(x, wide - 1 - x);
                    var end = Math.Min(y, high - 1 - y);
                    var inside = Math.Min(side, end);
                    var cut = side + end;
                    texture.SetPixel(x, y, cut < 2 ? new Color(0f, 0f, 0f, 0f) : inside == 0 || cut == 2 ? Faded(rim, 0.7f) : inside == 1 || cut == 3 ? Faded(line, strong) : fill);
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, wide, high), new Vector2(0.5f, 0.5f), 24f);
        }

        static Color Faded(Color color, float alpha) { return new Color(color.r, color.g, color.b, alpha); }
    }
}
