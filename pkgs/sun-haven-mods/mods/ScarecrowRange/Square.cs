using System;
using UnityEngine;

namespace ScarecrowRange
{
    // The game's own blue range square with a light line inside its edge, stretched to any size.
    public static class Square
    {
        const int Size = 8, Edge = 2;
        static Sprite outline, filled;

        public static Sprite Outline { get { return outline ? outline : outline = Draw(0.47f, 0.59f, 0.09f); } }
        public static Sprite Filled { get { return filled ? filled : filled = Draw(0.86f, 0.9f, 0.36f); } }

        static Sprite Draw(float rim, float line, float fill)
        {
            var texture = new Texture2D(Size, Size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                {
                    var inside = Math.Min(Math.Min(x, y), Math.Min(Size - 1 - x, Size - 1 - y));
                    texture.SetPixel(x, y, inside == 0 ? new Color(0f, 0.24f, 0.37f, rim) : inside == 1 ? new Color(0.67f, 0.88f, 1f, line) : new Color(0f, 0.31f, 0.48f, fill));
                }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 24f, 0, SpriteMeshType.FullRect, new Vector4(Edge, Edge, Edge, Edge));
        }
    }
}
