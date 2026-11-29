using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

// Tools > Island UI > Build Main Menu
// Builds the whole main menu (Canvas, panels, buttons, settings) in the open scene.
public static class MainMenuBuilder
{
    // Stylized fantasy palette: dark wood + warm gold + cream
    internal static readonly Color StripColor    = new Color(0.10f, 0.07f, 0.04f, 0.60f);
    internal static readonly Color WindowColor   = new Color(0.16f, 0.11f, 0.07f, 0.92f);
    internal static readonly Color ButtonNormal  = new Color(0.30f, 0.20f, 0.11f, 0.92f);
    internal static readonly Color ButtonHover   = new Color(0.47f, 0.32f, 0.16f, 1f);
    internal static readonly Color ButtonPressed = new Color(0.21f, 0.13f, 0.06f, 1f);
    internal static readonly Color Gold          = new Color(0.95f, 0.78f, 0.42f, 1f);
    internal static readonly Color Cream         = new Color(1f, 0.95f, 0.84f, 1f);
    internal static readonly Color SliderBack    = new Color(0.08f, 0.05f, 0.03f, 0.9f);
    internal static readonly Color SceneShade    = new Color(0.04f, 0.06f, 0.08f, 0.25f);

    internal static Sprite rounded, background, knob;

    internal static void InitSprites()
    {
        rounded    = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        knob       = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
    }

    [MenuItem("Tools/Island UI/Build Main Menu")]
    public static void Build()
    {
        if (!TmpReady())
        {
            EditorUtility.DisplayDialog("TextMeshPro",
                "Import TMP Essentials first:\nWindow > TextMeshPro > Import TMP Essential Resources\nThen run this again.", "OK");
            return;
        }

        InitSprites();
        EnsureEventSystem();

        // ---------- Canvas ----------
        var canvasGO = new GameObject("MainMenu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGO, "Build Main Menu");
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var menu = canvasGO.AddComponent<MainMenu>();

        var shade = Img("Scene Shade", canvasGO.transform, SceneShade, null);
        shade.raycastTarget = false;
        Stretch(shade.rectTransform);

        // ---------- Main panel (left strip) ----------
        var main = PanelGroup("Main Panel", canvasGO.transform, StripColor, null);
        var mainRT = (RectTransform)main.transform;
        mainRT.anchorMin = new Vector2(0, 0);
        mainRT.anchorMax = new Vector2(0, 1);
        mainRT.pivot = new Vector2(0, 0.5f);
        mainRT.anchoredPosition = Vector2.zero;
        mainRT.sizeDelta = new Vector2(640, 0);

        var title = Txt("Title", main.transform, "Mystery Island", 72, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        title.enableAutoSizing = true;
        title.fontSizeMin = 40;
        title.fontSizeMax = 72;
        Place(title.gameObject, new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(620, 130));

        var subtitle = Txt("Subtitle", main.transform, "The Lost Treasure", 38, Cream, TextAlignmentOptions.Center, FontStyles.Italic);
        Place(subtitle.gameObject, new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(620, 60));

        var list = new GameObject("Buttons", typeof(RectTransform), typeof(VerticalLayoutGroup));
        list.transform.SetParent(main.transform, false);
        Place(list, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(440, 460));
        var vlg = list.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 24;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = vlg.childForceExpandHeight = false;

        var big = new Vector2(420, 86);
        MakeButton("Start",       list.transform, big, menu.Play,          out _);
        MakeButton("How to Play", list.transform, big, menu.OpenHowToPlay, out _);
        MakeButton("Settings",    list.transform, big, menu.OpenSettings,  out _);
        MakeButton("Exit",        list.transform, big, menu.Quit,          out _);

        // ---------- Settings panel ----------
        var settings = Window("Settings Panel", canvasGO.transform, new Vector2(900, 700), "Settings");

        menu.volumeSlider = SliderRow("Volume", settings.transform, -190, 0f, 1f, menu.OnVolumeChanged, out menu.volumeValue);
        menu.sensitivitySlider = SliderRow("Mouse Sensitivity", settings.transform, -285, 0.5f, 5f, menu.OnSensitivityChanged, out menu.sensitivityValue);

        var fs = MakeButton("Fullscreen: On", settings.transform, new Vector2(460, 76), menu.ToggleFullscreen, out var fsText);
        Place(fs.gameObject, new Vector2(0.5f, 1), new Vector2(0, -395), new Vector2(460, 76));
        menu.fullscreenLabel = fsText;

        var ql = MakeButton("Quality: High", settings.transform, new Vector2(460, 76), menu.NextQuality, out var qText);
        Place(ql.gameObject, new Vector2(0.5f, 1), new Vector2(0, -490), new Vector2(460, 76));
        menu.qualityLabel = qText;

        var back1 = MakeButton("Back", settings.transform, new Vector2(300, 76), menu.Back, out _);
        Place(back1.gameObject, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(300, 76));

        // ---------- How to Play panel ----------
        var how = Window("How To Play Panel", canvasGO.transform, new Vector2(1000, 720), "How to Play");

        string k = "<color=#F2C76B><b>";
        string e = "</b></color>";
        var body = Txt("Body", how.transform,
            $"{k}W A S D{e}   Move\n" +
            $"{k}Mouse{e}   Look around\n" +
            $"{k}E{e}   Interact / pick up\n" +
            $"{k}Esc{e}   Pause\n\n" +
            $"{k}Your goal{e}\n" +
            "Explore the island, read the clues you find, solve the puzzles " +
            "and collect the keys to open the treasure room.",
            34, Cream, TextAlignmentOptions.TopLeft);
        body.lineSpacing = 12;
        Place(body.gameObject, new Vector2(0.5f, 1), new Vector2(0, -360), new Vector2(820, 420));

        var back2 = MakeButton("Back", how.transform, new Vector2(300, 76), menu.Back, out _);
        Place(back2.gameObject, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(300, 76));

        // ---------- Wire up ----------
        menu.mainPanel = main;
        menu.settingsPanel = settings;
        menu.howToPlayPanel = how;
        settings.gameObject.SetActive(false);
        how.gameObject.SetActive(false);

        EditorUtility.SetDirty(menu);
        EditorSceneManager.MarkSceneDirty(canvasGO.scene);
        Selection.activeGameObject = canvasGO;
        Debug.Log("[Island UI] Main menu built. Set 'Game Scene Name' on the MainMenu component.");
    }

    // ================= helpers =================
    internal static bool TmpReady()
    {
        try { return TMP_Settings.defaultFontAsset != null; }
        catch { return false; }
    }

    internal static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
        Undo.RegisterCreatedObjectUndo(es, "EventSystem");
    }

    internal static Image Img(string name, Transform parent, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        if (sprite) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        return img;
    }

    internal static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    internal static RectTransform Place(GameObject go, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    internal static TextMeshProUGUI Txt(string name, Transform parent, string text, float size, Color color,
                               TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        return t;
    }

    internal static CanvasGroup PanelGroup(string name, Transform parent, Color color, Sprite sprite)
    {
        var img = Img(name, parent, color, sprite);
        return img.gameObject.AddComponent<CanvasGroup>();
    }

    internal static CanvasGroup Window(string name, Transform parent, Vector2 size, string titleText)
    {
        var win = PanelGroup(name, parent, WindowColor, background);
        Place(win.gameObject, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        var outline = win.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.7f);
        outline.effectDistance = new Vector2(3, -3);

        var title = Txt("Title", win.transform, titleText, 64, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        Place(title.gameObject, new Vector2(0.5f, 1), new Vector2(0, -75), new Vector2(size.x - 80, 90));
        return win;
    }

    internal static Button MakeButton(string label, Transform parent, Vector2 size, UnityAction action, out TextMeshProUGUI text)
    {
        var img = Img(label + " Button", parent, Color.white, rounded);
        ((RectTransform)img.transform).sizeDelta = size;

        var button = img.gameObject.AddComponent<Button>();
        var colors = button.colors;
        colors.normalColor = ButtonNormal;
        colors.highlightedColor = ButtonHover;
        colors.selectedColor = ButtonNormal;
        colors.pressedColor = ButtonPressed;
        colors.fadeDuration = 0.1f;
        button.colors = colors;

        var le = img.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size.x;
        le.preferredHeight = size.y;

        var outline = img.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
        outline.effectDistance = new Vector2(2, -2);

        text = Txt("Label", img.transform, label, 40, Cream, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(text.rectTransform);

        img.gameObject.AddComponent<UIButtonFX>();
        UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }

    internal static Slider SliderRow(string label, Transform parent, float y, float min, float max,
                            UnityAction<float> onChange, out TMP_Text valueText)
    {
        var row = new GameObject(label + " Row", typeof(RectTransform));
        row.transform.SetParent(parent, false);
        Place(row, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(760, 70));

        var l = Txt("Label", row.transform, label, 34, Cream, TextAlignmentOptions.MidlineLeft);
        Place(l.gameObject, new Vector2(0, 0.5f), new Vector2(150, 0), new Vector2(300, 70));

        var res = new DefaultControls.Resources { standard = rounded, background = background, knob = knob };
        var sGO = DefaultControls.CreateSlider(res);
        sGO.name = "Slider";
        sGO.transform.SetParent(row.transform, false);
        Place(sGO, new Vector2(0, 0.5f), new Vector2(480, 0), new Vector2(320, 26));

        var bg = sGO.transform.Find("Background")?.GetComponent<Image>();
        if (bg) bg.color = SliderBack;
        var fill = sGO.transform.Find("Fill Area/Fill")?.GetComponent<Image>();
        if (fill) fill.color = Gold;
        var handle = sGO.transform.Find("Handle Slide Area/Handle")?.GetComponent<Image>();
        if (handle) handle.color = Cream;

        var slider = sGO.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;
        UnityEventTools.AddPersistentListener(slider.onValueChanged, onChange);

        var v = Txt("Value", row.transform, "", 32, Gold, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        Place(v.gameObject, new Vector2(0, 0.5f), new Vector2(700, 0), new Vector2(120, 70));
        valueText = v;
        return slider;
    }
}
