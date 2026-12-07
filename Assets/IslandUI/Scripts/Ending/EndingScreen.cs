using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Final screen after the treasure is opened: golden flash -> "Congratulations!" -> credits -> Main Menu / Quit.
// Built in code at runtime, so the texts and team names are edited right here in the Inspector.
public class EndingScreen : MonoBehaviour
{
    [System.Serializable]
    public class Credit
    {
        public string name;
        [TextArea] public string role;
        public Credit(string n, string r) { name = n; role = r; }
    }

    [Header("Texts")]
    public string title = "Congratulations!";
    [TextArea] public string subtitle = "You found the Lost Treasure of Mystery Island.";
    public string gameName = "Mystery Island - The Lost Treasure";
    public string creditsHeading = "Made by";
    public Credit[] credits =
    {
        new Credit("Mariam Shaban", ""),
        new Credit("Aisha", ""),
        new Credit("Ann", ""),
        new Credit("Mariam Moataz", ""),
    };
    public string thanks = "Thank you for playing!";

    [Header("Look")]
    public Color gold = new Color(1f, 0.82f, 0.38f);
    public Color background = new Color(0.07f, 0.05f, 0.03f, 0.94f);

    [Header("Buttons")]
    public string mainMenuScene = "MainMenu";

    [Header("Sound")]
    public AudioClip music;
    [Range(0f, 1f)] public float musicVolume = 0.8f;

    bool playing;
    TMP_FontAsset font;

    public void Play()
    {
        if (playing) return;
        playing = true;
        IslandAmbience.FadeOut();
        StartCoroutine(Routine());
    }

    IEnumerator Routine()
    {
        FirstPersonController.InputBlocked = true;
        if (LevelHUD.Instance)
        {
            if (LevelHUD.Instance.completeTitle) font = LevelHUD.Instance.completeTitle.font;
            LevelHUD.SetPrompt(null);
            LevelHUD.Instance.gameObject.SetActive(false);
        }
        IslandCompass.Hide();
        ForestEscape.SaveSystem.SetLevelReached(5);
        EnsureEventSystem();

        // ---- canvas
        var canvasGO = new GameObject("Ending Screen", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var rootRT = (RectTransform)canvasGO.transform;

        // ---- golden flash, then the dark warm background
        var flash = Img(rootRT, "Flash", new Color(1f, 0.93f, 0.7f, 0f));
        var bg = Img(rootRT, "Background", new Color(background.r, background.g, background.b, 0f));
        bg.transform.SetAsFirstSibling();
        yield return FadeGraphic(flash, 0f, 1f, 1.2f);
        AudioFX.Play(music, musicVolume);
        bg.color = background;
        yield return FadeGraphic(flash, 1f, 0f, 1.0f);

        // ---- titles
        var group = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
        var content = (RectTransform)group.transform;
        content.SetParent(rootRT, false);
        Stretch(content);
        var cg = group.GetComponent<CanvasGroup>();
        cg.alpha = 0f;

        MakeText(content, title, 96, gold, new Vector2(0, 330), FontStyles.Bold);
        MakeText(content, subtitle, 40, Color.white, new Vector2(0, 245), FontStyles.Normal);
        yield return FadeGroup(cg, 0f, 1f, 1.0f);
        yield return new WaitForSeconds(1.2f);

        // ---- credits
        var credGO = new GameObject("Credits", typeof(RectTransform), typeof(CanvasGroup));
        var cred = (RectTransform)credGO.transform;
        cred.SetParent(content, false);
        Stretch(cred);
        var credCG = credGO.GetComponent<CanvasGroup>();
        credCG.alpha = 0f;

        MakeText(cred, gameName, 46, gold, new Vector2(0, 150), FontStyles.Bold);
        MakeText(cred, creditsHeading, 30, new Color(1f, 1f, 1f, 0.7f), new Vector2(0, 95), FontStyles.Italic);
        float y = 40f;
        foreach (var c in credits)
        {
            if (c == null || string.IsNullOrEmpty(c.name)) continue;
            MakeText(cred, c.name, 38, Color.white, new Vector2(0, y), FontStyles.Bold);
            int lines = string.IsNullOrEmpty(c.role) ? 0 : c.role.Split('\n').Length;
            if (lines > 0) MakeText(cred, c.role, 26, new Color(1f, 0.9f, 0.7f, 0.85f), new Vector2(0, y - 26f - 16f * (lines - 1)), FontStyles.Normal);
            y -= lines > 0 ? 70f + 32f * lines : 58f;
        }
        MakeText(cred, thanks, 32, gold, new Vector2(0, y - 10f), FontStyles.Italic);
        yield return FadeGroup(credCG, 0f, 1f, 1.2f);
        yield return new WaitForSeconds(0.8f);

        // ---- buttons
        FirstPersonController.LockCursor(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        var btnGO = new GameObject("Buttons", typeof(RectTransform), typeof(CanvasGroup));
        var btns = (RectTransform)btnGO.transform;
        btns.SetParent(content, false);
        Stretch(btns);
        var btnCG = btnGO.GetComponent<CanvasGroup>();
        btnCG.alpha = 0f;
        float by = -430f;
        MakeButton(btns, "Main Menu", new Vector2(-170, by), GoToMenu);
        MakeButton(btns, "Quit", new Vector2(170, by), Quit);
        yield return FadeGroup(btnCG, 0f, 1f, 0.6f);
    }

    void GoToMenu()
    {
        Time.timeScale = 1f;
        FirstPersonController.InputBlocked = false;
        if (Application.CanStreamedLevelBeLoaded(mainMenuScene)) SceneFader.Load(mainMenuScene);
        else SceneManager.LoadScene(0);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------ small UI helpers
    static void EnsureEventSystem()
    {
        if (EventSystem.current || FindAnyObjectByType<EventSystem>()) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    static Image Img(RectTransform parent, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Stretch(rt);
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    TMP_Text MakeText(RectTransform parent, string s, float size, Color c, Vector2 pos, FontStyles style)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1600, size * 3f);
        rt.anchoredPosition = pos;
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.text = s;
        t.fontSize = size;
        t.color = c;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    void MakeButton(RectTransform parent, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(label + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(280, 74);
        rt.anchoredPosition = pos;
        var img = go.GetComponent<Image>();
        img.color = new Color(gold.r * 0.55f, gold.g * 0.4f, gold.b * 0.2f, 0.95f);
        var b = go.GetComponent<Button>();
        var colors = b.colors;
        colors.highlightedColor = new Color(1.35f, 1.3f, 1.2f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        b.colors = colors;
        b.onClick.AddListener(onClick);
        var t = MakeText(rt, label, 34, Color.white, Vector2.zero, FontStyles.Bold);
        ((RectTransform)t.transform).sizeDelta = rt.sizeDelta;
    }

    static IEnumerator FadeGraphic(Graphic g, float a, float b, float time)
    {
        Color c = g.color;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time) { c.a = Mathf.Lerp(a, b, t); g.color = c; yield return null; }
        c.a = b; g.color = c;
    }

    static IEnumerator FadeGroup(CanvasGroup g, float a, float b, float time)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time) { g.alpha = Mathf.Lerp(a, b, t); yield return null; }
        g.alpha = b;
    }
}
