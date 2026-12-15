// Signatures only, so the plugin compiles without the game's files. Never shipped: the real game supplies these.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class IntroCinematic : MonoBehaviour { public static bool Active { get { throw null; } } }
public class BuildingScript : MonoBehaviour { public static Material UnlitSpriteMaterial() { throw null; } }
public class UITileRack : MonoBehaviour { public Button DictionaryButton; }
public class UILevelElements : MonoBehaviour { public GameObject CanBeMovedFootnote; }

namespace SticksAndStones.Data
{
    public class UnitDef
    {
        public string word;
        public bool IsStructure { get { throw null; } }
    }
}

namespace SticksAndStones.Game
{
    public class GameController : MonoBehaviour
    {
        public bool RackReady { get { throw null; } }
        public bool PlacingOrMoving { get { throw null; } }
    }
}

namespace SticksAndStones.Map
{
    public class MapGrid
    {
        public static MapGrid Active;
        public readonly float cellSize;
        public bool IsBlocked(Vector2Int c) { throw null; }
        public Vector2Int AnchorFor(Vector3 world, int size) { throw null; }
        public Vector3 FootprintCenter(Vector2Int anchor, int size) { throw null; }
        public Vector3 CellCenter(Vector2Int c) { throw null; }
        public bool FootprintInBounds(Vector2Int anchor, int size) { throw null; }
    }

    public class MapTerrain
    {
        public static MapTerrain Active;
        public bool IsBuildable(Vector3 w) { throw null; }
    }
}

namespace SticksAndStones.Meta
{
    public static class KeyBindings { }
    public class EscapeMenu : MonoBehaviour { public static bool KeyboardCaptured { get { throw null; } } }
    public static class LevelContext
    {
        public static string SeedWord;
        public static bool InLevel { get { throw null; } }
    }
}

namespace SticksAndStones.Sim
{
    public class Building : MonoBehaviour
    {
        public static readonly List<Building> All;
        public Data.UnitDef Base { get { throw null; } }
        public Vector2Int Anchor { get { throw null; } }
        public int FootSize { get { throw null; } }
        public bool Occupying { get { throw null; } }
    }
}

namespace SticksAndStones.View
{
    public static class PrimitiveSprites { public static Sprite Square { get { throw null; } } }
}
