using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using MysteryIsland.Puzzles.EightPuzzle;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

// The teammate's 8-Puzzle (EightPuzzleBoard = her logic, unchanged) drawn as a stone tablet.
// Works with Mariam's FirstPersonController + LevelHUD: while it is open the player can't move,
// the cursor is free, and Esc closes the tablet (not the pause menu).
// Use: CaveRockPuzzle.Show(() => { ...solved... });
public class CaveRockPuzzle : MonoBehaviour
{
    static CaveRockPuzzle instance;

    [Header("Look")]
    public Color tileColor = new Color(0.46f, 0.38f, 0.28f, 1f);
    public Color tileMovableColor = new Color(0.66f, 0.54f, 0.36f, 1f);
    public Color gapColor = new Color(0.04f, 0.03f, 0.02f, 0.85f);
    public Color solvedColor = new Color(0.36f, 0.62f, 0.34f, 1f);
    public Color gold = new Color(0.95f, 0.82f, 0.45f, 1f);

    [Header("Texts")]
    public string title = "THE SEALED CAVE";
    [TextArea] public string instructions = "Slide the carved stones into order 1 to 8, gap last.\nClick a stone next to the gap.";
    public string solvedText = "The rock trembles...";
    public float closeDelayAfterSolve = 1.3f;

    EightPuzzleBoard board;
    GameObject canvasGO, panel, banner;
    Button[] tiles = new Button[EightPuzzleBoard.TotalTiles];
    Text movesText;
    Action onSolved;
    bool isOpen, solvedOnce;
    bool hudWasEnabled;

    public static bool IsOpen => instance != null && instance.isOpen;

    public static void Show(Action solved)
    {
        if (instance == null) instance = new GameObject("CaveRockPuzzle").AddComponent<CaveRockPuzzle>();
        instance.Open(solved);
    }

    void Awake()
    {
        board = new EightPuzzleBoard(autoShuffle: true);
        board.OnBoardChanged += Refresh;
        board.OnPuzzleSolved += () => StartCoroutine(SolvedRoutine());
        BuildUI();
        panel.SetActive(false);
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Open(Action solved)
    {
        if (isOpen || solvedOnce) return;
        onSolved = solved;
        isOpen = true;
        EnsureEventSystem();
        banner.SetActive(false);
        panel.SetActive(true);
        Refresh();

        FirstPersonController.InputBlocked = true;
        FirstPersonController.LockCursor(false);
        LevelHUD.SetPrompt(null);
        var hud = LevelHUD.Instance;
        hudWasEnabled = hud && hud.enabled;
        if (hud) hud.enabled = false;           // so Esc doesn't open the pause menu under the tablet
    }

    public void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        panel.SetActive(false);
        StartCoroutine(RestoreNextFrame());
    }

    IEnumerator RestoreNextFrame()
    {
        yield return null;                       // the Esc/click that closed it must not reach the game
        var hud = LevelHUD.Instance;
        if (hud && hudWasEnabled) hud.enabled = true;
        FirstPersonController.InputBlocked = false;
        FirstPersonController.LockCursor(true);
    }

    void Update()
    {
        if (isOpen && !solvedOnce && GameInput.Pause()) Close();
    }

    void OnTile(int index)
    {
        if (!isOpen || solvedOnce) return;
        board.TryMove(index);                   // non-adjacent clicks are ignored by the board
    }

    public void Shuffle()
    {
        if (solvedOnce) return;
        board.Shuffle();
    }

    IEnumerator SolvedRoutine()
    {
        solvedOnce = true;
        banner.SetActive(true);
        Refresh();
        yield return new WaitForSecondsRealtime(closeDelayAfterSolve);
        Close();
        yield return null;
        yield return null;
        onSolved?.Invoke();
    }

    void Refresh()
    {
        if (board == null || tiles[0] == null) return;
        bool solved = board.IsSolved;
        for (int i = 0; i < tiles.Length; i++)
        {
            int v = board.GetTile(i);
            var img = tiles[i].GetComponent<Image>();
            var txt = tiles[i].GetComponentInChildren<Text>(true);
            if (v == EightPuzzleBoard.EmptyTile)
            {
                txt.text = "";
                img.color = gapColor;
                tiles[i].interactable = false;
            }
            else
            {
                txt.text = v.ToString();
                img.color = solved ? solvedColor : board.CanMove(i) ? tileMovableColor : tileColor;
                tiles[i].interactable = !solved;
            }
        }
        if (movesText) movesText.text = "Moves: " + board.MoveCount;
    }

    // ------------------------------------------------------------------ UI
    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    void BuildUI()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        canvasGO = new GameObject("CaveRockPuzzleCanvas");
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        canvasGO.AddComponent<GraphicRaycaster>();

        panel = Ui("Overlay", canvasGO.transform);
        Stretch(panel);
        panel.AddComponent<Image>().color = new Color(0, 0, 0, 0.6f);

        var window = Ui("Tablet", panel.transform);
        Center(window, new Vector2(540, 720));
        window.AddComponent<Image>().color = new Color(0.17f, 0.13f, 0.09f, 0.97f);
        var ol = window.AddComponent<Outline>();
        ol.effectColor = new Color(gold.r, gold.g, gold.b, 0.7f);
        ol.effectDistance = new Vector2(3, -3);

        Label(window.transform, font, title, 36, FontStyle.Bold, gold, 24, 48);
        Label(window.transform, font, instructions, 18, FontStyle.Normal, new Color(0.9f, 0.85f, 0.75f), 78, 52);

        const float cell = 116f, gap = 8f, pad = 10f;
        float size = cell * 3 + gap * 2 + pad * 2;
        var grid = Ui("Grid", window.transform);
        Top(grid, 142, new Vector2(size, size));
        grid.AddComponent<Image>().color = new Color(0.07f, 0.05f, 0.03f, 1f);
        var gl = grid.AddComponent<GridLayoutGroup>();
        gl.padding = new RectOffset((int)pad, (int)pad, (int)pad, (int)pad);
        gl.cellSize = new Vector2(cell, cell);
        gl.spacing = new Vector2(gap, gap);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gl.constraintCount = EightPuzzleBoard.GridSize;

        for (int i = 0; i < tiles.Length; i++)
        {
            var t = Ui("Stone_" + i, grid.transform);
            var img = t.AddComponent<Image>();
            var b = t.AddComponent<Button>();
            b.targetGraphic = img;
            var c = b.colors;
            c.normalColor = Color.white; c.selectedColor = Color.white; c.disabledColor = Color.white;
            c.highlightedColor = new Color(1.15f, 1.15f, 1.15f); c.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            c.fadeDuration = 0.05f;
            b.colors = c;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var sh = t.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.6f);
            sh.effectDistance = new Vector2(3, -3);
            var num = Ui("Number", t.transform).AddComponent<Text>();
            Stretch(num.gameObject);
            num.font = font; num.fontSize = 52; num.fontStyle = FontStyle.Bold;
            num.alignment = TextAnchor.MiddleCenter; num.color = new Color(1f, 0.93f, 0.78f);
            num.raycastTarget = false;
            int index = i;
            b.onClick.AddListener(() => OnTile(index));
            tiles[i] = b;
        }

        movesText = Label(window.transform, font, "Moves: 0", 18, FontStyle.Normal, new Color(0.85f, 0.8f, 0.7f), 142 + size + 8, 26);

        banner = Ui("Solved", window.transform);
        Top(banner, 142 + size + 38, new Vector2(460, 56));
        banner.AddComponent<Image>().color = new Color(0.2f, 0.42f, 0.2f, 0.95f);
        var bt = Ui("Text", banner.transform).AddComponent<Text>();
        Stretch(bt.gameObject);
        bt.font = font; bt.fontSize = 26; bt.fontStyle = FontStyle.Bold; bt.alignment = TextAnchor.MiddleCenter;
        bt.color = Color.white; bt.text = solvedText;

        Btn(window.transform, font, "Shuffle", new Color(0.42f, 0.33f, 0.18f), new Vector2(-120, 26), Shuffle);
        Btn(window.transform, font, "Leave (Esc)", new Color(0.5f, 0.22f, 0.18f), new Vector2(120, 26), Close);
    }

    static GameObject Ui(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    static void Stretch(GameObject go)
    {
        var r = (RectTransform)go.transform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static void Center(GameObject go, Vector2 size)
    {
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
    }

    static void Top(GameObject go, float top, Vector2 size)
    {
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 1f);
        r.anchoredPosition = new Vector2(0, -top);
        r.sizeDelta = size;
    }

    static Text Label(Transform parent, Font font, string s, int size, FontStyle style, Color color, float top, float height)
    {
        var go = Ui("Text", parent);
        Top(go, top, new Vector2(500, height));
        var t = go.AddComponent<Text>();
        t.font = font; t.text = s; t.fontSize = size; t.fontStyle = style; t.color = color;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Btn(Transform parent, Font font, string label, Color color, Vector2 pos, UnityEngine.Events.UnityAction action)
    {
        var go = Ui(label, parent);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0f);
        r.anchoredPosition = pos;
        r.sizeDelta = new Vector2(200, 52);
        var img = go.AddComponent<Image>();
        img.color = color;
        var b = go.AddComponent<Button>();
        b.targetGraphic = img;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(action);
        var t = Ui("Label", go.transform).AddComponent<Text>();
        Stretch(t.gameObject);
        t.font = font; t.text = label; t.fontSize = 20; t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter; t.color = Color.white; t.raycastTarget = false;
    }
}
