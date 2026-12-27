using UnityEngine;
using UnityEngine.UI;

namespace TMPro
{
    public class TMP_FontAsset : Object { }
    public enum TextAlignmentOptions { Center = 514 }

    public class TMP_Text : MaskableGraphic
    {
        public string text { get; set; }
        public float fontSize { get; set; }
        public TMP_FontAsset font { get; set; }
        public TextAlignmentOptions alignment { get; set; }
    }

    public class TextMeshProUGUI : TMP_Text { }
}
