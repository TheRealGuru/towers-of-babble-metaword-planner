// Signatures only, so the plugin compiles without the game's files. Never shipped: the real game supplies these.
using UnityEngine;
using UnityEngine.UI;

namespace TMPro
{
    public enum TextAlignmentOptions { Center = 514 }
    public class TMP_FontAsset : ScriptableObject { }
    public class TMP_TextInfo { public int characterCount; }

    public abstract class TMP_Text : MaskableGraphic
    {
        public string text { get { throw null; } set { } }
        public TMP_FontAsset font { get { throw null; } set { } }
        public float fontSize { get { throw null; } set { } }
        public TextAlignmentOptions alignment { get { throw null; } set { } }
        public TMP_TextInfo textInfo { get { throw null; } }
        public Bounds textBounds { get { throw null; } }
    }

    public class TextMeshPro : TMP_Text
    {
        public int sortingLayerID { get { throw null; } set { } }
        public int sortingOrder { get { throw null; } set { } }
    }
}
