using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ForestEscape;

// The pause menu for Mariam's scenes (Level 2, Level 3, IslandOutside) — the SAME look and buttons as
// Aisha's Level 1 pause (GameUI.Menus): "Paused", the current objective, Resume / Settings / Controls /
// Restart Level / Main Menu / Quit Game, built with her UIKit + UIRes.
// LevelHUD opens and closes it on Esc (LevelHUD.Pause / Resume), nothing has to be placed in the scene.
public class IslandPauseMenu : MonoBehaviour
{
    /// <summary>Optional objective line shown under "Paused" (Level 2 sets it; otherwise the compass target is used).</summary>
    public static string Objective = "";

    static IslandPauseMenu instance;
    public static bool IsOpen => instance && instance._pause && instance._pause.gameObject.activeSelf && instance._pause.alpha > 0.01f;

    RectTransform _menuLayer;
    CanvasGroup _pause, _settings, _controls, _subMenu;
    Text _pauseObjective;

    public static IslandPauseMenu Get()
    {
        if (instance) return instance;
        instance = new GameObject("Island Pause Menu").AddComponent<IslandPauseMenu>();
        instance.Build();
        return instance;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }
    void OnSceneLoaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) Objective = ""; }

    public void Open()
    {
        string o = Objective;
        if (string.IsNullOrEmpty(o))
        {
            string t = IslandCompass.CurrentTarget;
            if (!string.IsNullOrEmpty(t)) o = "Follow the compass to the " + t;
        }
        _pauseObjective.text = string.IsNullOrEmpty(o) ? "" : "◆  " + o.TrimStart('◆', ' ');
        _pause.transform.SetAsLastSibling();
        _pause.Show(true);
        EnsureEventSystem();
    }

    public static void CloseIfOpen()
    {
        if (!instance) return;
        instance.CloseSub();
        if (instance._pause) { instance._pause.Show(false); instance._pause.gameObject.SetActive(false); }
    }

    /// <summary>Closes Settings/Controls if open. Returns true when something was closed.</summary>
    public static bool BackFromSubMenu()
    {
        if (!instance || instance._subMenu == null) return false;
        instance.CloseSub();
        AudioManager.I?.PlaySfx("click", 0.5f);
        return true;
    }

    // ------------------------------------------------------------------ build (copied from GameUI.Menus)
    void Build()
    {
        SettingsData.Load();
        var go = new GameObject("PauseMenu_Canvas");
        go.layer = 5;
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 650;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        _menuLayer = UIKit.Rect("Menus", go.transform).Stretch();

        BuildPause();
        BuildSettings();
        BuildControls();
    }

    void BuildPause()
    {
        var root = UIKit.Rect("Pause", _menuLayer).Stretch();
        _pause = root.Group(0f, false);
        var dim = UIKit.Img(root, "Dim", "white", new Color(0.03f, 0.02f, 0.01f, 0.62f), true);
        dim.preserveAspect = false;
        dim.rectTransform.Stretch();
        var panel = UIKit.Panel(root, "Panel");
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 760));
        var t = UIKit.Txt(panel.transform, "Title", "Paused", UIRes.Title, 58, UIRes.GoldBright, TextAnchor.MiddleCenter);
        t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(460, 70));
        t.Shadowed(new Color(0, 0, 0, 0.8f), 3f);
        var div = UIKit.Img(panel.transform, "Div", "divider", Color.white);
        div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -116), new Vector2(380, 24));
        _pauseObjective = UIKit.Txt(panel.transform, "Objective", "", UIRes.Italic, 21, UIRes.Ivory, TextAnchor.MiddleCenter);
        _pauseObjective.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(440, 56));

        var buttons = UIKit.Rect("Buttons", panel.transform);
        buttons.Place(new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(380, 520));
        var v = UIKit.VList(buttons, 12, null, TextAnchor.UpperCenter);
        v.childForceExpandWidth = false; v.childControlWidth = false;
        UIKit.Btn(buttons, "Resume", () => { if (LevelHUD.Instance) LevelHUD.Instance.Resume(); else CloseIfOpen(); }, 380, 62);
        UIKit.Btn(buttons, "Settings", () => OpenSub(_settings), 380, 62);
        UIKit.Btn(buttons, "Controls", () => OpenSub(_controls), 380, 62);
        UIKit.Btn(buttons, "Restart Level", RestartLevel, 380, 62);
        UIKit.Btn(buttons, "Main Menu", MainMenuScene, 380, 62);
        UIKit.Btn(buttons, "Quit Game", QuitGame, 380, 62);
        root.gameObject.SetActive(false);
    }

    void BuildSettings()
    {
        var root = UIKit.Rect("Settings", _menuLayer).Stretch();
        _settings = root.Group(0f, false);
        var dim = UIKit.Img(root, "Dim", "white", new Color(0.03f, 0.02f, 0.01f, 0.5f), true);
        dim.preserveAspect = false; dim.rectTransform.Stretch();
        var panel = UIKit.Panel(root, "Panel");
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 800));
        var t = UIKit.Txt(panel.transform, "Title", "Settings", UIRes.Title, 54, UIRes.GoldBright, TextAnchor.MiddleCenter);
        t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(700, 70));
        t.Shadowed(new Color(0, 0, 0, 0.8f), 3f);
        var div = UIKit.Img(panel.transform, "Div", "divider", Color.white);
        div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(420, 24));

        var list = UIKit.Rect("List", panel.transform);
        list.Place(new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(640, 520));
        UIKit.VList(list, 10);

        UIKit.Txt(list, "Audio", "AUDIO", UIRes.Title, 18, UIRes.Gold).Layout(-1, 26);
        UIKit.Slider(list, "Master Volume", 0, 1, SettingsData.Master, v => { SettingsData.Master = v; SettingsData.Apply(); SettingsData.Save(); }, 640);
        UIKit.Slider(list, "Music Volume", 0, 1, SettingsData.Music, v => { SettingsData.Music = v; AudioManager.I?.RefreshVolumes(); SettingsData.Save(); }, 640);
        UIKit.Slider(list, "Sound Effects", 0, 1, SettingsData.Sfx, v => { SettingsData.Sfx = v; AudioManager.I?.RefreshVolumes(); SettingsData.Save(); }, 640);
        UIKit.Txt(list, "Gameplay", "GAMEPLAY & GRAPHICS", UIRes.Title, 18, UIRes.Gold).Layout(-1, 34);
        UIKit.Slider(list, "Mouse Sensitivity", 0.2f, 3f, SettingsData.Sensitivity, v => { SettingsData.Sensitivity = v; SettingsData.Save(); RefreshPlayer(); }, 640);
        UIKit.Select(list, "Graphics Quality", QualitySettings.names, Mathf.Max(0, SettingsData.Quality < 0 ? QualitySettings.GetQualityLevel() : SettingsData.Quality),
            i => { SettingsData.Quality = i; SettingsData.Apply(); SettingsData.Save(); }, 640);
        UIKit.Select(list, "Fullscreen", new[] { "Off", "On" }, SettingsData.Fullscreen ? 1 : 0,
            i => { SettingsData.Fullscreen = i == 1; SettingsData.Apply(); SettingsData.Save(); }, 640);
        var res = SettingsData.Resolutions;
        var names = new string[res.Count];
        for (int i = 0; i < res.Count; i++) names[i] = $"{res[i].x} × {res[i].y}";
        UIKit.Select(list, "Resolution", names, SettingsData.CurrentResolutionIndex(),
            i => { SettingsData.ResolutionIndex = i; SettingsData.Apply(); SettingsData.Save(); }, 640);

        var back = UIKit.Btn(panel.transform, "Back", () => BackFromSubMenu(), 300, 60);
        back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(300, 60));
        root.gameObject.SetActive(false);
    }

    void BuildControls()
    {
        var root = UIKit.Rect("Controls", _menuLayer).Stretch();
        _controls = root.Group(0f, false);
        var dim = UIKit.Img(root, "Dim", "white", new Color(0.03f, 0.02f, 0.01f, 0.5f), true);
        dim.preserveAspect = false; dim.rectTransform.Stretch();
        var panel = UIKit.Panel(root, "Panel");
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 640));
        var t = UIKit.Txt(panel.transform, "Title", "Controls", UIRes.Title, 54, UIRes.GoldBright, TextAnchor.MiddleCenter);
        t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(640, 70));
        t.Shadowed(new Color(0, 0, 0, 0.8f), 3f);
        var div = UIKit.Img(panel.transform, "Div", "divider", Color.white);
        div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(420, 24));
        var list = UIKit.Rect("List", panel.transform);
        list.Place(new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(560, 380));
        UIKit.VList(list, 6);
        (string key, string action)[] rows =
        {
            ("W A S D", "Move"), ("Mouse", "Look around"), ("Space", "Jump"), ("Shift", "Run"),
            ("E", "Interact"), ("Esc", "Pause"),
        };
        foreach (var (key, action) in rows)
        {
            var row = UIKit.Rect("Row", list);
            row.Layout(-1, 46);
            var cap = UIKit.Img(row, "Cap", "slot", Color.white);
            cap.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(150, 44));
            var kt = UIKit.Txt(cap.transform, "K", key, UIRes.Title, 22, UIRes.GoldBright, TextAnchor.MiddleCenter);
            kt.rectTransform.Stretch();
            var at = UIKit.Txt(row, "A", action, UIRes.Body, 24, UIRes.Ivory, TextAnchor.MiddleLeft);
            at.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(180, 0), new Vector2(380, 44));
        }
        var back = UIKit.Btn(panel.transform, "Back", () => BackFromSubMenu(), 300, 60);
        back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(300, 60));
        root.gameObject.SetActive(false);
    }

    void OpenSub(CanvasGroup g)
    {
        CloseSub();
        _subMenu = g;
        g.transform.SetAsLastSibling();
        g.gameObject.SetActive(true);
        g.alpha = 0f;
        StartCoroutine(UIKit.FadeGroup(g, 1f, 0.15f));
    }

    void CloseSub()
    {
        if (_subMenu == null) return;
        _subMenu.Show(false);
        _subMenu.gameObject.SetActive(false);
        _subMenu = null;
    }

    // ------------------------------------------------------------------ buttons
    static void Unfreeze()
    {
        Time.timeScale = 1f;
        FirstPersonController.InputBlocked = false;
        CloseIfOpen();
    }

    static void RestartLevel()
    {
        Unfreeze();
        SceneFader.Load(SceneManager.GetActiveScene().name);
    }

    static void MainMenuScene()
    {
        Unfreeze();
        string menu = LevelHUD.Instance ? LevelHUD.Instance.mainMenuScene : "MainMenu";
        SceneFader.Load(menu);
    }

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    static void RefreshPlayer()
    {
        var p = FindAnyObjectByType<FirstPersonController>();
        if (p) p.RefreshSensitivity();
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current || FindAnyObjectByType<EventSystem>()) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();
    }
}
