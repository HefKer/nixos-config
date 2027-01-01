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
    public class Image : MaskableGraphic
    {
        public enum Type { Simple, Sliced, Tiled, Filled }
        public Sprite sprite { get; set; }
        public Type type { get; set; }
        public float pixelsPerUnit { get { return 1f; } }
        public float pixelsPerUnitMultiplier { get; set; }
        public bool preserveAspect { get; set; }
    }
    public class Selectable : MonoBehaviour { public Graphic targetGraphic { get; set; } public bool interactable { get; set; } = true; }

    public class LayoutElement : MonoBehaviour { public virtual bool ignoreLayout { get; set; } }
    public class ScrollRect : MonoBehaviour { public float verticalNormalizedPosition { get; set; } }

    public class Toggle : Selectable
    {
        public class ToggleEvent : UnityEvent<bool> { }
        public Graphic graphic;
        public ToggleEvent onValueChanged = new ToggleEvent();
        bool on;
        public bool isOn { get { return on; } set { if (on == value) return; on = value; onValueChanged.Invoke(value); } }
        public void SetIsOnWithoutNotify(bool value) { on = value; }
    }

    public class Slider : Selectable { }

    public class Button : Selectable
    {
        public class ButtonClickedEvent : UnityEvent { }
        public ButtonClickedEvent onClick { get; set; } = new ButtonClickedEvent();
    }
}

namespace UnityEngine.EventSystems
{
    public class BaseEventData { }
    public class PointerEventData : BaseEventData
    {
        public enum InputButton { Left, Right, Middle }
        public InputButton button { get; set; }
    }
}
