using UnityEngine;
using UnityEngine.UI;

namespace TMPro
{
    public class TMP_FontAsset : Object { }
    public enum TextAlignmentOptions { Left = 513, Center = 514, MidlineLeft = 4097 }
    public enum TextOverflowModes { Overflow = 0, Ellipsis = 1 }

    public class TMP_Text : MaskableGraphic
    {
        public string text { get; set; }
        public float fontSize { get; set; }
        public TMP_FontAsset font { get; set; }
        public Material fontSharedMaterial { get; set; }
        public bool enableWordWrapping { get; set; }
        public TextOverflowModes overflowMode { get; set; }
        public TextAlignmentOptions alignment { get; set; }
        public virtual void ForceMeshUpdate(bool ignoreActiveState = false, bool forceTextReparsing = false) { }
        public Vector2 GetRenderedValues() { return new Vector2(100f, 13f * text.Split('\n').Length); }
        public Vector2 GetPreferredValues(string text, float width, float height) { return new Vector2(width, 13f * text.Split('\n').Length); }
    }

    public class TextMeshProUGUI : TMP_Text { }
}
