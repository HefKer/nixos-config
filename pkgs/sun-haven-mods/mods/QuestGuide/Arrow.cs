using System;
using UnityEngine;

namespace QuestGuide
{
    // A pixel-art arrow head, drawn anew for each of 32 directions: turning one picture would blur or tear its pixels.
    public static class Arrow
    {
        public const int Size = 27;
        const int Directions = 32;

        static readonly double[] outlineX = { 11, -9, -4.5, -9 };
        static readonly double[] outlineY = { 0, 9.5, 0, -9.5 };
        static readonly Color none = new Color(0f, 0f, 0f, 0f);
        static readonly Color rim = Rgb(58, 30, 16);
        static readonly Color shade = Rgb(201, 128, 38);
        static readonly Color light = Rgb(255, 226, 110);
        static readonly Color shine = Rgb(255, 248, 196);
        static readonly Sprite[] drawn = new Sprite[Directions];

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }

        // Degrees, counterclockwise from the right.
        public static Sprite Pointing(float angle)
        {
            var i = (int)Math.Round(angle * Directions / 360f) % Directions;
            if (i < 0) i += Directions;
            return drawn[i] ? drawn[i] : drawn[i] = Draw(i * 2 * Math.PI / Directions);
        }

        static Sprite Draw(double angle)
        {
            // Without smoothing, like the game's own pixel art.
            var picture = new Texture2D(Size, Size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < Size; y++)
                for (var x = 0; x < Size; x++)
                    picture.SetPixel(x, y, At(x - Size / 2, y - Size / 2, Math.Cos(angle), Math.Sin(angle)));
            picture.Apply();
            return Sprite.Create(picture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 24f);
        }

        static Color At(int x, int y, double cos, double sin)
        {
            var along = x * cos + y * sin;
            var across = y * cos - x * sin;
            var depth = Depth(along, across);
            if (depth < -1.1) return none;
            if (depth < 0.2) return rim;
            // Two facets meeting on the middle line; the one facing up and to the left is lit.
            var facing = (across > 0 ? 1 : -1) * (0.85 * cos + 0.53 * sin);
            if (facing <= 0) return shade;
            return depth < 1.2 ? shine : light;
        }

        // How far inside the outline, negative outside.
        static double Depth(double x, double y)
        {
            var inside = false;
            var nearest = double.MaxValue;
            for (var i = 0; i < 4; i++)
            {
                double ax = outlineX[i], ay = outlineY[i], bx = outlineX[(i + 1) % 4] - ax, by = outlineY[(i + 1) % 4] - ay;
                if (ay > y != ay + by > y && x < bx * (y - ay) / by + ax) inside = !inside;
                var t = Math.Max(0, Math.Min(1, ((x - ax) * bx + (y - ay) * by) / (bx * bx + by * by)));
                double dx = x - ax - t * bx, dy = y - ay - t * by;
                nearest = Math.Min(nearest, Math.Sqrt(dx * dx + dy * dy));
            }
            return inside ? nearest : -nearest;
        }
    }
}
