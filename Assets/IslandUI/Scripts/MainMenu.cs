using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Main menu controller: Start / How to Play / Settings / Exit.
// Settings are saved in PlayerPrefs so the rest of the team can read them:
//   PlayerPrefs.GetFloat(MainMenu.SensitivityKey, 2f)  -> mouse sensitivity
//   PlayerPrefs.GetFloat(MainMenu.VolumeKey, 0.8f)     -> master volume
public class MainMenu : MonoBehaviour
{
    public const string VolumeKey = "MasterVolume";
    public const string SensitivityKey = "MouseSensitivity";
    public const string QualityKey = "QualityLevel";

    [Header("Scene to load when pressing Start")]
    public string gameSceneName = "Level1";
    [Tooltip("Play the intro cutscene (journal + plane crash) here on the menu island before loading the game scene.")]
    public bool playIntro = true;

    [Header("Panels")]
    public CanvasGroup mainPanel;
    public CanvasGroup settingsPanel;
    public CanvasGroup howToPlayPanel;
    public float fadeTime = 0.25f;

    [Header("Settings UI")]
    public Slider volumeSlider;
    public Slider sensitivitySlider;
    public TMP_Text volumeValue;
    public TMP_Text sensitivityValue;
    public TMP_Text fullscreenLabel;
    public TMP_Text qualityLabel;

    CanvasGroup current;
    bool isFullscreen;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        LoadSettings();

        SetPanel(settingsPanel, false);
        SetPanel(howToPlayPanel, false);
        SetPanel(mainPanel, true);
        current = mainPanel;
    }

    void Update()
    {
        bool esc;
#if ENABLE_INPUT_SYSTEM
        esc = UnityEngine.InputSystem.Keyboard.current != null &&
              UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        esc = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (esc && current != mainPanel) Back();
    }

    // ---------- Buttons ----------
    public void Play()
    {
        PlayerPrefs.Save();
        if (playIntro && !string.IsNullOrEmpty(gameSceneName) && gameSceneName != "Intro" && Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            // the cutscene plays right here on the menu island, then loads the game scene
            foreach (var orbit in FindObjectsByType<MenuCameraOrbit>(FindObjectsSortMode.None)) orbit.enabled = false;
            var canvas = GetComponentInParent<Canvas>();
            IntroCutscene.Begin(gameSceneName);
            if (canvas) canvas.rootCanvas.gameObject.SetActive(false);
            else gameObject.SetActive(false);
            return;
        }
        if (!string.IsNullOrEmpty(gameSceneName) && Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            SceneFader.Load(gameSceneName);   // black loading screen hides the first heavy frames
            return;
        }

        // Fallback: load the next scene in the build list.
        int next = SceneManager.GetActiveScene().buildIndex + 1;
        if (next > 0 && next < SceneManager.sceneCountInBuildSettings)
            SceneManager.LoadScene(next);
        else
            Debug.LogWarning($"[MainMenu] Scene '{gameSceneName}' is not in File > Build Settings.");
    }

    public void OpenSettings()  => Show(settingsPanel);
    public void OpenHowToPlay() => Show(howToPlayPanel);

    public void Back()
    {
        PlayerPrefs.Save();
        Show(mainPanel);
    }

    public void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------- Settings ----------
    public void OnVolumeChanged(float v)
    {
        AudioListener.volume = v;
        PlayerPrefs.SetFloat(VolumeKey, v);
        if (volumeValue) volumeValue.text = Mathf.RoundToInt(v * 100) + "%";
    }

    public void OnSensitivityChanged(float v)
    {
        PlayerPrefs.SetFloat(SensitivityKey, v);
        if (sensitivityValue) sensitivityValue.text = v.ToString("0.0");
    }

    public void ToggleFullscreen()
    {
        isFullscreen = !isFullscreen;
        Screen.fullScreen = isFullscreen;
        UpdateLabels();
    }

    public void NextQuality()
    {
        int q = (QualitySettings.GetQualityLevel() + 1) % QualitySettings.names.Length;
        QualitySettings.SetQualityLevel(q, true);
        PlayerPrefs.SetInt(QualityKey, q);
        UpdateLabels();
    }

    void LoadSettings()
    {
        float vol  = PlayerPrefs.GetFloat(VolumeKey, 0.8f);
        float sens = PlayerPrefs.GetFloat(SensitivityKey, 2f);
        int q = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel()),
                            0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(q, true);
        isFullscreen = Screen.fullScreen;

        if (volumeSlider) volumeSlider.SetValueWithoutNotify(vol);
        if (sensitivitySlider) sensitivitySlider.SetValueWithoutNotify(sens);
        OnVolumeChanged(vol);
        OnSensitivityChanged(sens);
        UpdateLabels();
    }

    void UpdateLabels()
    {
        if (fullscreenLabel) fullscreenLabel.text = "Fullscreen: " + (isFullscreen ? "On" : "Off");
        if (qualityLabel) qualityLabel.text = "Quality: " + QualitySettings.names[QualitySettings.GetQualityLevel()];
    }

    // ---------- Panels ----------
    void Show(CanvasGroup target)
    {
        if (target == null || target == current) return;
        StopAllCoroutines();

        foreach (var p in new[] { mainPanel, settingsPanel, howToPlayPanel })
            if (p && p != target && p != current) SetPanel(p, false);

        if (current) StartCoroutine(Fade(current, false));
        StartCoroutine(Fade(target, true));
        current = target;
    }

    static void SetPanel(CanvasGroup g, bool show)
    {
        if (!g) return;
        g.alpha = show ? 1 : 0;
        g.interactable = show;
        g.blocksRaycasts = show;
        g.gameObject.SetActive(show);
    }

    IEnumerator Fade(CanvasGroup g, bool show)
    {
        if (show) g.gameObject.SetActive(true);
        g.interactable = show;
        g.blocksRaycasts = show;

        float from = g.alpha, to = show ? 1f : 0f;
        for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            g.alpha = Mathf.Lerp(from, to, t / fadeTime);
            yield return null;
        }
        g.alpha = to;
        if (!show) g.gameObject.SetActive(false);
    }
}
