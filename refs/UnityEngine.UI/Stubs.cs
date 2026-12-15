// Signatures only, so the plugin compiles without the game's files. Never shipped: the real game supplies these.
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace UnityEngine.EventSystems
{
    public abstract class UIBehaviour : MonoBehaviour { }
}

namespace UnityEngine.UI
{
    public abstract class Graphic : UIBehaviour
    {
        public virtual Color color { get { throw null; } set { } }
        public RectTransform rectTransform { get { throw null; } }
    }

    public abstract class MaskableGraphic : Graphic { }

    public struct ColorBlock
    {
        public Color normalColor { get { throw null; } set { } }
        public Color highlightedColor { get { throw null; } set { } }
        public Color selectedColor { get { throw null; } set { } }
    }

    public class Selectable : UIBehaviour
    {
        public ColorBlock colors { get { throw null; } set { } }
        public bool interactable { get { throw null; } set { } }
    }

    public class Button : Selectable
    {
        public class ButtonClickedEvent : UnityEvent { }
        public ButtonClickedEvent onClick { get { throw null; } set { } }
    }
}
