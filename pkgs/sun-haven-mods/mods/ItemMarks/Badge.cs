using UnityEngine;

namespace ItemMarks
{
    // A little picture in pixels: o rim, w white; gold L light, G, S shade; blue l, b, d; red p, r, m.
    public class Badge
    {
        public static readonly Badge Temple = new Badge(
            ".....o.....",
            "...ooLoo...",
            ".ooLLGGGoo.",
            "oLLGGGGGGSo",
            "ooooooooooo",
            ".oLoLoLoLo.",
            ".oLoGoGoSo.",
            ".oGoGoGoSo.",
            "oLLGGGGGGSo",
            "ooooooooooo");

        public static readonly Badge Exclamation = new Badge(
            ".ooo.",
            "olbbo",
            "olbbo",
            "olbbo",
            "olbdo",
            ".obo.",
            ".ooo.",
            "olbbo",
            "obbdo",
            ".ooo.");

        public static readonly Badge Heart = new Badge(
            ".ooo.ooo.",
            "opprorrmo",
            "opwrrrrmo",
            "oprrrrrmo",
            ".orrrrmo.",
            "..orrmo..",
            "...omo...",
            "....o....");

        public static readonly Badge Present = new Badge(
            ".oo...oo.",
            "oLGo.oGGo",
            ".ooGoGoo.",
            "ooooGoooo",
            "opprGrrmo",
            "orrrGrrmo",
            "oLGGGGGGo",
            "orrrGrrmo",
            "ommmGmmmo",
            "ooooooooo");

        public static readonly Badge Coin = new Badge(
            "..ooooo..",
            ".oLLLGGo.",
            "oLLGGGGSo",
            "oLGSSLGSo",
            "oLGSGLGSo",
            "oLGSGLGSo",
            "oGGLLLGSo",
            "oGGGGGSSo",
            ".oGGSSSo.",
            "..ooooo..");

        public static readonly Badge Down = new Badge(
            "....ooooooo....",
            "....oLLGGSo....",
            "....oLGGGSo....",
            "....oLGGGSo....",
            "....oLGGGSo....",
            "ooooLLGGGGSoooo",
            "oLLLLGGGGGGSSSo",
            ".oLGGGGGGGGGSo.",
            "..oLGGGGGGGSo..",
            "...oLGGGGGSo...",
            "....oLGGGSo....",
            ".....oLGSo.....",
            "......oSo......",
            ".......o.......");

        readonly string[] picture;
        Sprite drawn;

        Badge(params string[] picture) { this.picture = picture; }

        public int Width { get { return picture[0].Length; } }
        public int Height { get { return picture.Length; } }
        public Sprite Sprite { get { return drawn ? drawn : drawn = Draw(); } }

        Sprite Draw()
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
                case 'w': return Rgb(255, 255, 255);
                case 'L': return Rgb(255, 248, 196);
                case 'G': return Rgb(255, 226, 110);
                case 'S': return Rgb(201, 128, 38);
                case 'l': return Rgb(190, 232, 255);
                case 'b': return Rgb(86, 170, 240);
                case 'd': return Rgb(44, 104, 180);
                case 'p': return Rgb(255, 150, 150);
                case 'r': return Rgb(232, 58, 70);
                case 'm': return Rgb(160, 28, 52);
                default: return new Color(0f, 0f, 0f, 0f);
            }
        }

        static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
    }
}
