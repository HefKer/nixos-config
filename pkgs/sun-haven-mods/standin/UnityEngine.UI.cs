using UnityEngine.Events;

namespace UnityEngine.UI
{
    public class Graphic : MonoBehaviour
    {
        public virtual Color color { get; set; }
        public virtual bool raycastTarget { get; set; }
        public virtual void SetNativeSize() { }
    }

    public class MaskableGraphic : Graphic { }
    public class Image : MaskableGraphic { public Sprite sprite { get; set; } }
    public class Selectable : MonoBehaviour { }

    public class Button : Selectable
    {
        public class ButtonClickedEvent : UnityEvent { }
        public ButtonClickedEvent onClick { get; set; } = new ButtonClickedEvent();
    }
}
