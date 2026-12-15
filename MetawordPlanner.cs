using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using SticksAndStones.Data;
using SticksAndStones.Game;
using SticksAndStones.Map;
using SticksAndStones.Meta;
using SticksAndStones.Sim;
using SticksAndStones.View;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Plan mode for Towers of Babble: press Plan (or F10), type a word and place it on the map as ghost tiles, one per building,
/// so the real buildings can be put in the right spots later.
///
/// Ghosts are only sprites and text. They are never added to the game's building list or marked on its grid,
/// so they can't block paths, shoot, harvest, hold mods or count towards the building limit.
/// The only game behaviour this touches is input: in plan mode, keys and map clicks don't also reach the game.
/// </summary>
[BepInPlugin("babblesolver.metawordplanner", "Meta-word Planner", "0.4.0")]
public class MetawordPlanner : BaseUnityPlugin
{
    private const int Foot = 2;         // the game's buildings are 2x2 cells
    private const int MaxWord = 30;
    private const float ClickSlop = 8f; // moving further than this is a drag, which pans the map

    private enum CellState { Open, Resource, Built, Blocked }

    private sealed class Plan
    {
        public string Word;
        public Vector2Int Start;
        public bool Down;

        public Vector2Int Anchor(int i) { return Start + (Down ? new Vector2Int(0, -Foot) : new Vector2Int(Foot, 0)) * i; }

        public bool Covers(Vector2Int cell) { return TileAt(cell) >= 0; }

        /// <summary>Which letter is on this cell, or -1.</summary>
        public int TileAt(Vector2Int cell)
        {
            for (int i = 0; i < Word.Length; i++)
            {
                Vector2Int gap = cell - Anchor(i);
                if (gap.x >= 0 && gap.x < Foot && gap.y >= 0 && gap.y < Foot) return i;
            }
            return -1;
        }

        public bool SameAs(Plan other) { return Word == other.Word && Start == other.Start && Down == other.Down; }
    }

    /// <summary>One ghost tile: a tinted square, a border and a letter.</summary>
    private sealed class Ghost
    {
        public GameObject Root;
        public SpriteRenderer Fill;
        public SpriteRenderer[] Edges;
        public TextMeshPro Text;
    }

    private static MetawordPlanner instance;
    private static readonly FieldInfo PendingField = AccessTools.Field(typeof(GameController), "_pending");
    private static readonly FieldInfo MovingField = AccessTools.Field(typeof(GameController), "_moving");
    private static readonly FieldInfo PanningField = AccessTools.Field(typeof(GameController), "_panning");
    private static readonly MethodInfo OverHudMethod = AccessTools.Method(typeof(GameController), "IsPointerOverHud");

    private static readonly Color Blue = new Color(0.16f, 0.45f, 0.95f);
    private static readonly Color Green = new Color(0.10f, 0.62f, 0.25f);
    private static readonly Color Amber = new Color(0.93f, 0.58f, 0.05f);
    private static readonly Color Red = new Color(0.86f, 0.15f, 0.15f);

    private readonly List<Plan> plans = new List<Plan>();
    private readonly List<Ghost> ghosts = new List<Ghost>();
    private readonly HashSet<Vector2Int> drawn = new HashSet<Vector2Int>();
    private int ghostsUsed;
    private Transform ghostRoot;

    private GameController game;
    private string levelWord;
    private Keyboard hookedKeyboard;

    private bool planMode, down, pressValid;
    private string word = "";
    private int exitFrame = -1;
    private Vector2 pressPosition;

    // A planned word being dragged: it stays in plans where it was until it's dropped somewhere it fits.
    private Plan dragged, dragTo;
    private int dragTile;               // the letter that was grabbed, which the word also turns around
    private Vector2Int dragOffset;
    private bool dragMoved;

    private Texture2D white;
    private GUIStyle titleStyle, wordStyle, hintStyle;

    private static string PlansFile { get { return Path.Combine(Paths.ConfigPath, "MetawordPlanner.plans.txt"); } }

    // ----- lifecycle -----

    private void Awake()
    {
        instance = this;
        Harmony harmony = new Harmony("babblesolver.metawordplanner");
        Patch(harmony, typeof(GameController), "OnText", "SkipInPlanMode");
        Patch(harmony, typeof(GameController), "HandleTyping", "SkipInPlanMode");
        Patch(harmony, typeof(GameController), "HandlePointer", "SkipInPlanMode");
        Patch(harmony, typeof(GameController), "HandleCameraPan", "NoPanWhileDragging");
        Patch(harmony, typeof(EscapeMenu), "EscapeToggle", "SkipInPlanMode");
        Patch(harmony, typeof(KeyBindings), "Pressed", "NoHotkeyInPlanMode");
        Logger.LogInfo("Loaded. Use the Plan button next to Dictionary, or F10, in a level.");
    }

    private void Patch(Harmony harmony, Type type, string method, string prefix)
    {
        MethodInfo target = AccessTools.Method(type, method);
        if (target != null) harmony.Patch(target, new HarmonyMethod(AccessTools.Method(typeof(MetawordPlanner), prefix)));
        else Logger.LogWarning("The game changed: " + type.Name + "." + method + " is missing, so plan mode input may also reach the game.");
    }

    private void OnDestroy()
    {
        if (hookedKeyboard != null) hookedKeyboard.onTextInput -= OnTextInput;
        if (white != null) Destroy(white);
    }

    // ----- input patches: returning false keeps an input from also reaching the game -----

    /// <summary>Includes the frame plan mode closes on, so the key that closed it doesn't do anything else.</summary>
    private static bool Capturing { get { return instance != null && instance.InLevel && (instance.planMode || Time.frameCount <= instance.exitFrame); } }

    private static bool SkipInPlanMode() { return !Capturing; }

    private static bool NoHotkeyInPlanMode(ref bool __result)
    {
        if (!Capturing) return true;
        __result = false;
        return false;
    }

    /// <summary>Only stops the panning, so zooming still works while a word is dragged.</summary>
    private static void NoPanWhileDragging(GameController __instance)
    {
        if (Capturing && instance.dragged != null && PanningField != null) PanningField.SetValue(__instance, false);
    }

    // ----- per frame -----

    private bool InLevel { get { return game != null && game.RackReady && LevelContext.InLevel && MapGrid.Active != null; } }

    /// <summary>Holding a real building or having a menu open rules plan mode out.</summary>
    private bool Busy { get { return game.PlacingOrMoving || EscapeMenu.KeyboardCaptured; } }

    private void Update()
    {
        TrackLevel();
        HookKeyboard();
        if (!InLevel) { planMode = false; dragged = null; return; }

        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (planMode && Busy) ExitPlanMode();
        else if (keyboard != null && keyboard.f10Key.wasPressedThisFrame) TogglePlanMode();
        else if (planMode)
        {
            if (keyboard != null) HandleKeys(keyboard);
            if (mouse != null) HandleMouse(mouse);
        }
        DrawGhosts(mouse);
    }

    private void TrackLevel()
    {
        // The intro runs as a pretend level, so it has to be ruled out separately.
        if (!LevelContext.InLevel || IntroCinematic.Active) { game = null; levelWord = null; return; }
        if (game != null && levelWord == LevelContext.SeedWord) return;
        game = FindFirstObjectByType<GameController>();
        if (game == null) return;
        planMode = false;
        dragged = null;
        levelWord = LevelContext.SeedWord;
        LoadPlans();
    }

    private void HookKeyboard()
    {
        if (hookedKeyboard == Keyboard.current) return;
        if (hookedKeyboard != null) hookedKeyboard.onTextInput -= OnTextInput;
        hookedKeyboard = Keyboard.current;
        if (hookedKeyboard != null) hookedKeyboard.onTextInput += OnTextInput;
    }

    private void OnTextInput(char c)
    {
        c = char.ToUpperInvariant(c);
        if (planMode && dragged == null && c >= 'A' && c <= 'Z' && word.Length < MaxWord) word += c;
    }

    private void ExitPlanMode()
    {
        planMode = false;
        dragged = null;
        word = "";
        exitFrame = Time.frameCount;
    }

    private void HandleKeys(Keyboard keyboard)
    {
        if (keyboard.backspaceKey.wasPressedThisFrame && word.Length > 0) word = word.Substring(0, word.Length - 1);
        if (keyboard.tabKey.wasPressedThisFrame)
        {
            if (dragged == null) down = !down;
            else { dragTo.Down = !dragTo.Down; dragMoved = true; }
        }
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (dragged != null) dragged = null;
            else if (word.Length > 0) word = "";
            else ExitPlanMode();
        }
    }

    private void HandleMouse(Mouse mouse)
    {
        Vector2 screen = mouse.position.ReadValue();
        if (mouse.rightButton.wasPressedThisFrame)
        {
            if (dragged != null) dragged = null;
            else if (word.Length > 0) word = "";
            else if (!OverHud(screen))
            {
                Plan plan = PlanUnder(screen);
                if (plan != null) { plans.Remove(plan); SavePlans(); }
            }
        }
        if (mouse.leftButton.wasPressedThisFrame)
        {
            pressPosition = screen;
            pressValid = !OverHud(screen);
            if (pressValid && word.Length == 0) StartDrag(PlanUnder(screen), screen);
        }
        if (dragged != null)
        {
            if ((screen - pressPosition).magnitude >= ClickSlop * Scale) dragMoved = true;
            Vector2Int grabbed = AnchorUnder(screen) - dragOffset;
            dragTo.Start += grabbed - dragTo.Anchor(dragTile);
            if (mouse.leftButton.wasReleasedThisFrame) Drop(screen);
            else if (!mouse.leftButton.isPressed) dragged = null;   // let go while the game wasn't looking, such as after alt-tabbing
            return;
        }
        // Placing on release, and only if the mouse stayed put, so dragging still pans the map.
        if (mouse.leftButton.wasReleasedThisFrame && pressValid)
        {
            pressValid = false;
            if (word.Length > 0 && (screen - pressPosition).magnitude < ClickSlop * Scale) Place(AnchorUnder(screen));
        }
    }

    // ----- moving a planned word -----

    private void StartDrag(Plan plan, Vector2 screen)
    {
        if (plan == null) return;
        dragged = plan;
        dragTo = new Plan { Word = plan.Word, Start = plan.Start, Down = plan.Down };
        dragTile = plan.TileAt(MapGrid.Active.AnchorFor(World(screen), 1));
        dragOffset = AnchorUnder(screen) - plan.Anchor(dragTile);
        dragMoved = false;
    }

    /// <summary>Dropping it where it doesn't fit, or on the game's buttons, leaves it where it was.</summary>
    private void Drop(Vector2 screen)
    {
        if (dragMoved && !OverHud(screen) && !dragTo.SameAs(dragged) && CanPlace(dragTo))
        {
            dragged.Start = dragTo.Start;
            dragged.Down = dragTo.Down;
            Plan moved = dragged;
            plans.RemoveAll(p => p != moved && p.SameAs(moved));
            SavePlans();
        }
        dragged = null;
    }

    // ----- plans -----

    private void Place(Vector2Int start)
    {
        Plan plan = new Plan { Word = word, Start = start, Down = down };
        if (!CanPlace(plan)) return;
        if (!plans.Exists(p => p.SameAs(plan))) plans.Add(plan);
        SavePlans();
        word = "";
    }

    private bool CanPlace(Plan plan)
    {
        for (int i = 0; i < plan.Word.Length; i++) if (!TileFits(plan, i)) return false;
        return true;
    }

    /// <summary>Words can share a tile if it's the same letter, so they can cross or extend each other.</summary>
    private bool TileFits(Plan plan, int i)
    {
        Vector2Int anchor = plan.Anchor(i);
        if (StateOf(anchor, plan.Word[i]) == CellState.Blocked) return false;
        foreach (Plan other in plans)
        {
            if (other == dragged) continue;
            for (int j = 0; j < other.Word.Length; j++)
            {
                Vector2Int gap = anchor - other.Anchor(j);
                if (!Overlap(gap)) continue;
                if (gap != Vector2Int.zero || plan.Word[i] != other.Word[j]) return false;
            }
        }
        return true;
    }

    private static bool Overlap(Vector2Int gap) { return Mathf.Abs(gap.x) < Foot && Mathf.Abs(gap.y) < Foot; }

    private Plan PlanUnder(Vector2 screen)
    {
        Vector2Int cell = MapGrid.Active.AnchorFor(World(screen), 1);
        return plans.FindLast(p => p.Covers(cell));
    }

    private static CellState StateOf(Vector2Int anchor, char letter)
    {
        MapGrid grid = MapGrid.Active;
        if (!grid.FootprintInBounds(anchor, Foot)) return CellState.Blocked;
        foreach (Building b in Building.All)
        {
            if (b == null || !b.Occupying) continue;
            Vector2Int gap = b.Anchor - anchor;
            if (gap.x <= -b.FootSize || gap.x >= Foot || gap.y <= -b.FootSize || gap.y >= Foot) continue;
            return gap == Vector2Int.zero && b.FootSize == Foot && FirstLetter(b.Base) == letter ? CellState.Built : CellState.Blocked;
        }
        bool resource = false;
        for (int x = 0; x < Foot; x++)
        {
            for (int y = 0; y < Foot; y++)
            {
                Vector2Int cell = new Vector2Int(anchor.x + x, anchor.y + y);
                if (MapTerrain.Active != null && !MapTerrain.Active.IsBuildable(grid.CellCenter(cell))) return CellState.Blocked;
                if (grid.IsBlocked(cell)) resource = true;
            }
        }
        return resource ? CellState.Resource : CellState.Open;
    }

    private static char FirstLetter(UnitDef def)
    {
        if (def == null || !def.IsStructure || string.IsNullOrEmpty(def.word)) return '\0';
        return char.ToUpperInvariant(def.word[0]);
    }

    // ----- saving: plans are kept per level, so a retry of the same level gets them back -----

    private void LoadPlans()
    {
        plans.Clear();
        try
        {
            if (!File.Exists(PlansFile)) return;
            foreach (string line in File.ReadAllLines(PlansFile))
            {
                string[] p = line.Split('\t');
                int x, y;
                if (p.Length != 5 || p[0] != levelWord || !int.TryParse(p[2], out x) || !int.TryParse(p[3], out y)) continue;
                if (p[1].Length < 1 || p[1].Length > MaxWord) continue;
                plans.Add(new Plan { Word = p[1], Start = new Vector2Int(x, y), Down = p[4] == "down" });
            }
        }
        catch (Exception e) { Logger.LogWarning("Couldn't read saved plans: " + e.Message); }
    }

    private void SavePlans()
    {
        try
        {
            List<string> lines = new List<string>();
            if (File.Exists(PlansFile))
            {
                foreach (string line in File.ReadAllLines(PlansFile)) if (!line.StartsWith(levelWord + "\t")) lines.Add(line);
            }
            foreach (Plan p in plans)
            {
                lines.Add(string.Join("\t", new[] { levelWord, p.Word, p.Start.x.ToString(), p.Start.y.ToString(), p.Down ? "down" : "across" }));
            }
            File.WriteAllLines(PlansFile, lines.ToArray());
        }
        catch (Exception e) { Logger.LogWarning("Couldn't save plans: " + e.Message); }
    }

    // ----- ghosts on the map -----

    private void DrawGhosts(Mouse mouse)
    {
        if (ghostRoot == null)
        {
            ghosts.Clear();                      // the old ones went with the previous scene
            ghostRoot = new GameObject("MetawordPlannerGhosts").transform;
        }
        ghostsUsed = 0;
        drawn.Clear();
        Vector2 screen = mouse == null ? Vector2.zero : mouse.position.ReadValue();

        Plan preview = null;
        bool dragging = planMode && dragged != null && dragMoved;
        if (dragging) preview = dragTo;
        else if (planMode && word.Length > 0 && mouse != null) preview = new Plan { Word = word, Start = AnchorUnder(screen), Down = down };
        if (preview != null)
        {
            for (int i = 0; i < preview.Word.Length; i++)
            {
                CellState state = StateOf(preview.Anchor(i), preview.Word[i]);
                bool fits = TileFits(preview, i);
                ShowGhost(preview.Anchor(i), preview.Word[i], fits ? state : CellState.Blocked, !fits ? Red : state == CellState.Resource ? Amber : Blue, true, !fits);
            }
        }

        Plan hovered = !planMode || preview != null || mouse == null ? null : dragged ?? PlanUnder(screen);
        char held = FirstLetter(HeldBuilding());
        Vector2Int heldAt = held == '\0' ? Vector2Int.zero : AnchorUnder(screen);
        foreach (Plan plan in plans)
        {
            if (dragging && plan == dragged) continue;
            for (int i = 0; i < plan.Word.Length; i++)
            {
                Vector2Int anchor = plan.Anchor(i);
                if (drawn.Contains(anchor)) continue;
                CellState state = StateOf(anchor, plan.Word[i]);
                // The right building is there, so there's nothing left to show, except which word the mouse is on.
                if (state == CellState.Built && plan != hovered) continue;
                Color color = state == CellState.Built ? Green : state == CellState.Blocked ? Red : state == CellState.Resource ? Amber : Blue;
                bool strong = plan == hovered, onTop = state == CellState.Built || state == CellState.Blocked;
                // While a real building is held: green where it belongs, red under it if it doesn't.
                if (held != '\0' && state == CellState.Open)
                {
                    bool under = Overlap(anchor - heldAt);
                    onTop = under;       // the game paints its own footprint there
                    if (plan.Word[i] == held && (!under || anchor == heldAt)) { color = Green; strong = true; }
                    else if (under) { color = Red; strong = true; }
                }
                ShowGhost(anchor, plan.Word[i], state, color, strong, onTop);
            }
        }
        for (int i = ghostsUsed; i < ghosts.Count; i++) ghosts[i].Root.SetActive(false);
    }

    private UnitDef HeldBuilding()
    {
        UnitDef pending = PendingField == null ? null : PendingField.GetValue(game) as UnitDef;
        if (pending != null) return pending;
        Building moving = MovingField == null ? null : MovingField.GetValue(game) as Building;
        return moving == null ? null : moving.Base;
    }

    private void ShowGhost(Vector2Int anchor, char letter, CellState state, Color color, bool strong, bool onTop)
    {
        drawn.Add(anchor);
        if (ghostsUsed == ghosts.Count) ghosts.Add(MakeGhost());
        Ghost g = ghosts[ghostsUsed++];
        bool built = state == CellState.Built;
        g.Root.SetActive(true);
        g.Root.transform.position = MapGrid.Active.FootprintCenter(anchor, Foot);
        g.Fill.color = new Color(color.r, color.g, color.b, built ? 0f : strong ? 0.45f : 0.22f);
        // On top of a real building, so a wrong one stands out, but under its health bar.
        foreach (SpriteRenderer edge in g.Edges)
        {
            edge.color = new Color(color.r, color.g, color.b, built ? 0.7f : 0.95f);
            edge.sortingLayerName = onTop ? "Overlay" : "GroundDecal";
            edge.sortingOrder = onTop ? -1 : 4;
        }
        g.Text.gameObject.SetActive(!built);
        string text = letter.ToString();
        if (g.Text.text != text) g.Text.text = text;
        g.Text.color = new Color(color.r * 0.6f, color.g * 0.6f, color.b * 0.6f, 0.85f);
    }

    private Ghost MakeGhost()
    {
        Ghost g = new Ghost();
        g.Root = new GameObject("PlanTile");
        g.Root.transform.SetParent(ghostRoot, false);
        float size = Foot * MapGrid.Active.cellSize;
        float line = size * 0.06f, inner = size - line;
        g.Fill = MakeSquare(g.Root.transform, Vector3.zero, new Vector2(size, size), 3);
        g.Edges = new[]
        {
            MakeSquare(g.Root.transform, new Vector3(0, inner / 2, 0), new Vector2(size, line), 4),
            MakeSquare(g.Root.transform, new Vector3(0, -inner / 2, 0), new Vector2(size, line), 4),
            MakeSquare(g.Root.transform, new Vector3(-inner / 2, 0, 0), new Vector2(line, size), 4),
            MakeSquare(g.Root.transform, new Vector3(inner / 2, 0, 0), new Vector2(line, size), 4),
        };
        GameObject label = new GameObject("Letter");
        label.transform.SetParent(g.Root.transform, false);
        g.Text = label.AddComponent<TextMeshPro>();
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Bahnschrift Bold SDF");
        if (font != null) g.Text.font = font;
        g.Text.rectTransform.sizeDelta = new Vector2(size, size);
        g.Text.alignment = TextAlignmentOptions.Center;
        g.Text.fontSize = size * 8f;
        g.Text.sortingLayerID = SortingLayer.NameToID("GroundDecal");
        g.Text.sortingOrder = 5;
        return g;
    }

    private static SpriteRenderer MakeSquare(Transform parent, Vector3 position, Vector2 size, int order)
    {
        GameObject square = new GameObject("Square");
        square.transform.SetParent(parent, false);
        square.transform.localPosition = position;
        square.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer renderer = square.AddComponent<SpriteRenderer>();
        renderer.sprite = PrimitiveSprites.Square;
        Material unlit = BuildingScript.UnlitSpriteMaterial();
        if (unlit != null) renderer.sharedMaterial = unlit;
        renderer.sortingLayerName = "GroundDecal";
        renderer.sortingOrder = order;
        return renderer;
    }

    private static Vector3 World(Vector2 screen)
    {
        Camera camera = Camera.main;
        return camera == null ? Vector3.zero : camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 0f));
    }

    private static Vector2Int AnchorUnder(Vector2 screen) { return MapGrid.Active.AnchorFor(World(screen), Foot); }

    private bool OverHud(Vector2 screen)
    {
        return OverHudMethod != null && (bool)OverHudMethod.Invoke(game, new object[] { screen });
    }

    // ----- plan button, next to the game's Dictionary button -----

    private const float ButtonWidth = 80f, ButtonGap = 10f;
    private UITileRack rack;
    private UILevelElements levelUi;
    private Button planButton;
    private Color buttonRest;

    private void TogglePlanMode()
    {
        if (planMode) ExitPlanMode();
        else if (InLevel && !Busy) { planMode = true; word = ""; pressValid = false; dragged = null; }
    }

    /// <summary>LateUpdate, because the game lays its own buttons and notes out again every frame.</summary>
    private void LateUpdate()
    {
        if (!InLevel) return;
        if (planButton == null && !MakePlanButton()) return;

        RectTransform dictionary = (RectTransform)rack.DictionaryButton.transform, plan = (RectTransform)planButton.transform;
        float scale = dictionary.localScale.x;
        plan.anchorMin = dictionary.anchorMin;
        plan.anchorMax = dictionary.anchorMax;
        plan.pivot = dictionary.pivot;
        plan.localScale = dictionary.localScale;
        plan.sizeDelta = new Vector2(ButtonWidth, dictionary.sizeDelta.y);
        plan.anchoredPosition = dictionary.anchoredPosition - new Vector2(((dictionary.sizeDelta.x + ButtonWidth) / 2 + ButtonGap) * scale, 0);

        planButton.interactable = !EscapeMenu.KeyboardCaptured;
        ColorBlock colors = planButton.colors;
        Color normal = planMode ? colors.highlightedColor : buttonRest;
        if (colors.normalColor != normal)
        {
            colors.normalColor = colors.selectedColor = normal;
            planButton.colors = colors;
        }
        FitNote(plan);
    }

    private bool MakePlanButton()
    {
        rack = FindFirstObjectByType<UITileRack>();
        if (rack == null || rack.DictionaryButton == null) return false;
        levelUi = FindFirstObjectByType<UILevelElements>();
        GameObject copy = Instantiate(rack.DictionaryButton.gameObject, rack.DictionaryButton.transform.parent);
        copy.name = "MetawordPlannerButton";
        planButton = copy.GetComponent<Button>();
        planButton.onClick = new Button.ButtonClickedEvent();
        planButton.onClick.AddListener(TogglePlanMode);
        buttonRest = planButton.colors.normalColor;
        TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "Plan";
        return true;
    }

    /// <summary>The game's note beside the rack buttons can reach as far as the plan button, so shrink it just enough to fit.</summary>
    private void FitNote(RectTransform plan)
    {
        GameObject note = levelUi == null ? null : levelUi.CanBeMovedFootnote;
        if (note == null || !note.activeInHierarchy) return;
        note.transform.localScale = Vector3.one;
        float left = note.transform.position.x, right = left;
        foreach (TMP_Text text in note.GetComponentsInChildren<TMP_Text>())
        {
            if (text.textInfo.characterCount > 0) right = Mathf.Max(right, text.transform.TransformPoint(text.textBounds.max).x);
        }
        float limit = plan.TransformPoint(new Vector3(plan.rect.xMin - ButtonGap, 0, 0)).x;
        if (right > limit && right > left) note.transform.localScale = Vector3.one * Mathf.Clamp((limit - left) / (right - left), 0.6f, 1f);
    }

    // ----- plan mode banner -----

    private static float Scale { get { return Mathf.Max(1f, Screen.height / 1080f); } }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !planMode || !InLevel) return;
        if (white == null) MakeStyles();
        GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
        const float width = 600f;
        Rect r = new Rect((Screen.width / Scale - width) / 2, 68, width, 66);   // just under the game's Start Wave button
        GUI.color = new Color(0.09f, 0.08f, 0.12f, 0.93f);
        GUI.DrawTexture(r, white);
        GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 16, r.y + 8, 110, 28), "PLAN MODE", titleStyle);
        bool caret = Time.unscaledTime % 1f < 0.5f;
        GUI.Label(new Rect(r.x + 126, r.y + 8, width - 142, 28), dragged != null ? dragged.Word : word.Length == 0 ? "Type a word" : word + (caret ? "|" : ""), wordStyle);
        string hint = dragged != null
            ? "Release: place    Tab: rotate    Right-click or Esc: put back"
            : word.Length == 0
            ? "Planned words:  Drag: move    Right-click: remove        Esc: done"
            : "Click: place    Tab: rotate    Right-click or Esc: clear";
        GUI.Label(new Rect(r.x + 16, r.y + 38, width - 32, 22), hint, hintStyle);
    }

    private void MakeStyles()
    {
        white = new Texture2D(1, 1);
        white.SetPixel(0, 0, Color.white);
        white.Apply();
        titleStyle = Style(16, new Color(0.95f, 0.76f, 0.35f), FontStyle.Bold);
        wordStyle = Style(18, Color.white, FontStyle.Bold);
        hintStyle = Style(14, new Color(0.80f, 0.77f, 0.87f), FontStyle.Normal);
    }

    private static GUIStyle Style(int size, Color color, FontStyle font)
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = size;
        style.fontStyle = font;
        style.alignment = TextAnchor.MiddleLeft;
        style.normal.textColor = color;
        style.hover.textColor = color;
        style.wordWrap = false;
        return style;
    }
}
