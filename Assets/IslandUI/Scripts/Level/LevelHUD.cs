using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// In-game HUD: crosshair, "[E]" prompt, toasts, note panel, pause and level-complete screens.
public class LevelHUD : MonoBehaviour
{
    public static LevelHUD Instance { get; private set; }
    public static int LastUnblockFrame { get; private set; } = -1;

    [Header("Always visible")]
    public GameObject crosshair;

    [Header("Prompt")]
    public GameObject promptRoot;
    public TMP_Text promptText;

    [Header("Toast")]
    public CanvasGroup toastGroup;
    public TMP_Text toastText;
    public float toastTime = 2.6f;

    [Header("Note")]
    public CanvasGroup notePanel;
    public TMP_Text noteTitle;
    public TMP_Text noteBody;

    [Header("Pause")]
    public CanvasGroup pausePanel;

    [Header("Level complete")]
    public CanvasGroup completePanel;
    public TMP_Text completeTitle;
    public TMP_Text completeBody;
    [Tooltip("Seconds between picking up the gem and the complete screen.")]
    public float completeDelay = 1.8f;

    [Header("Texts ({0} = gem name)")]
    public string gemFoundToast = "You found the {0}!";
    public string completeTitleText = "{0} Found!";
    [TextArea] public string completeBodyText = "Well done, explorer!";

    [Header("Tries counter")]
    public GameObject attemptsRoot;
    public TMP_Text attemptsText;
    public string attemptsFormat = "Tries: {0} / {1}";

    [Header("Level failed")]
    public CanvasGroup losePanel;
    public TMP_Text loseTitle;
    public TMP_Text loseBody;
    public string loseTitleText = "The Stones Fell Silent";
    [TextArea] public string loseBodyText = "You ran out of tries. Read the note carefully and try again!";
    public float loseDelay = 1.2f;
    public AudioClip loseSound;

    [Header("Sounds")]
    public AudioClip noteSound;
    public AudioClip victorySound;

    [Header("Scenes")]
    public string mainMenuScene = "MainMenu";

    int noteOpenedFrame = -1;
    Coroutine toastRoutine;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        AudioListener.volume = PlayerPrefs.GetFloat(MainMenu.VolumeKey, 0.8f);
        FirstPersonController.InputBlocked = false;
        Show(notePanel, false);
        Show(pausePanel, false);
        Show(completePanel, false);
        Show(losePanel, false);
        if (toastGroup) toastGroup.alpha = 0f;
        if (promptRoot) promptRoot.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        bool noteOpen = IsOpen(notePanel);

        if (noteOpen && Time.frameCount != noteOpenedFrame && (GameInput.Interact() || GameInput.Pause()))
        {
            CloseNote();
            return;
        }

        if (!noteOpen && !IsOpen(completePanel) && !IsOpen(losePanel) && !failing && GameInput.Pause())
        {
            if (IsOpen(pausePanel) || IslandPauseMenu.IsOpen)
            {
                if (!IslandPauseMenu.BackFromSubMenu()) Resume();   // Esc in Settings/Controls goes back first
            }
            else Pause();
        }
    }

    // ---------- static helpers so gameplay scripts don't need a reference ----------
    public static void SetPrompt(string text) => Instance?.SetPromptInternal(text);
    public static void Toast(string text) => Instance?.ShowToast(text);
    public static void SetAttempts(int left, int max) => Instance?.SetAttemptsInternal(left, max);

    void SetAttemptsInternal(int left, int max)
    {
        if (!attemptsRoot) return;
        bool show = left >= 0 && max > 0;
        attemptsRoot.SetActive(show);
        if (show && attemptsText) attemptsText.text = string.Format(attemptsFormat, left, max);
    }

    void SetPromptInternal(string text)
    {
        if (!promptRoot) return;
        bool show = !string.IsNullOrEmpty(text);
        if (promptRoot.activeSelf != show) promptRoot.SetActive(show);
        if (show && promptText) promptText.text = text;
    }

    void ShowToast(string text)
    {
        if (!toastGroup) return;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(text));
    }

    IEnumerator ToastRoutine(string text)
    {
        toastText.text = text;
        for (float t = 0; t < 0.2f; t += Time.unscaledDeltaTime) { toastGroup.alpha = t / 0.2f; yield return null; }
        toastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(toastTime);
        for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime) { toastGroup.alpha = 1f - t / 0.4f; yield return null; }
        toastGroup.alpha = 0f;
    }

    // ---------- Note ----------
    public void ShowNote(string title, string body)
    {
        noteTitle.text = title;
        noteBody.text = body;
        noteOpenedFrame = Time.frameCount;
        AudioFX.Play(noteSound);
        Show(notePanel, true);
        Block(true);
    }

    public void CloseNote()
    {
        Show(notePanel, false);
        Block(false);
    }

    // ---------- Pause ----------
    // Uses the same pause menu as Aisha's Level 1 (IslandPauseMenu); the old pausePanel stays hidden.
    public void Pause()
    {
        IslandPauseMenu.Get().Open();
        Time.timeScale = 0f;
        Block(true);
    }

    public void Resume()
    {
        IslandPauseMenu.CloseIfOpen();
        Show(pausePanel, false);
        Time.timeScale = 1f;
        Block(false);
    }

    // ---------- Level complete ----------
    public void OnGemCollected(string gemName)
    {
        ShowToast(string.Format(gemFoundToast, gemName));
        StartCoroutine(ShowCompleteLater(gemName, completeDelay));
    }

    IEnumerator ShowCompleteLater(string gemName, float delay)
    {
        yield return new WaitForSeconds(delay);
        AudioFX.Play(victorySound);
        if (completeTitle) completeTitle.text = string.Format(completeTitleText, gemName);
        if (completeBody) completeBody.text = completeBodyText;
        Show(completePanel, true);
        Block(true);
    }

    // ---------- Level failed ----------
    bool failing;

    public void OnLevelFailed()
    {
        if (failing) return;
        failing = true;
        StartCoroutine(ShowLoseLater());
    }

    IEnumerator ShowLoseLater()
    {
        Block(true);
        yield return new WaitForSeconds(loseDelay);
        AudioFX.Play(loseSound);
        if (loseTitle) loseTitle.text = loseTitleText;
        if (loseBody) loseBody.text = loseBodyText;
        if (attemptsRoot) attemptsRoot.SetActive(false);
        Show(losePanel, true);
    }

    public void TryAgain()
    {
        Time.timeScale = 1f;
        FirstPersonController.InputBlocked = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void KeepExploring()
    {
        Show(completePanel, false);
        Block(false);
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        FirstPersonController.InputBlocked = false;
        SceneManager.LoadScene(mainMenuScene);
    }

    // ---------- utils ----------
    void Block(bool block)
    {
        FirstPersonController.InputBlocked = block;
        if (!block) LastUnblockFrame = Time.frameCount;
        FirstPersonController.LockCursor(!block);
        if (crosshair) crosshair.SetActive(!block);
        if (block) SetPromptInternal(null);
    }

    static bool IsOpen(CanvasGroup g) => g && g.gameObject.activeSelf;

    static void Show(CanvasGroup g, bool show)
    {
        if (!g) return;
        g.alpha = show ? 1f : 0f;
        g.interactable = show;
        g.blocksRaycasts = show;
        g.gameObject.SetActive(show);
    }
}
