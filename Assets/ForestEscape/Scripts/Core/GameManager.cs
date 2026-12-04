using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ForestEscape
{
    public enum GameState { MainMenu, Intro, Playing, Paused, Overlay, Completed, GameOver }

    /// <summary>
    /// Central game flow: wake-up intro -> gameplay -> level complete.
    /// The title screen is Mariam's "MainMenu" scene, which loads this level.
    /// Owns cursor lock, time scale and the switch between the menu camera and the player.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }
        /// <summary>Set before reloading the scene for a quick intro (Restart Level).</summary>
        public static bool SkipMenuOnLoad;

        public const string GameTitle = "Whispers of the Wildwood";
        public const string LevelName = "Level 1 — The Guardians' Glade";

        [Header("Scene references (filled by the Level 1 builder)")]
        public FirstPersonController player;
        public Transform playerSpawn;
        public Camera menuCamera;
        public string nextLevelScene = TrailScene;
        [Tooltip("Level 1 opens with the wake-up scene; the forest trail just fades in.")]
        public bool wakeUpIntro = true;
        [Tooltip("Big title shown when this scene starts (empty = none).")]
        public string chapterTitle = "";
        public string chapterSubtitle = "";

        /// <summary>The walk from Level 1 to Mariam's lake level.</summary>
        public const string TrailScene = "ForestTrail";
        public const string LakeScene = "Level2";
        /// <summary>The forest rest after Level 2, leading to Level 3.</summary>
        public const string Rest2Scene = "ForestRest2";
        public const string Level3Scene = "Level3";

        public GameState State { get; private set; } = GameState.MainMenu;
        public event Action<GameState> OnStateChanged;
        public float LevelTime { get; private set; }

        GameState _stateBeforePause;

        // Level 1 was tuned with its own URP settings (MSAA x4, 90 m shadows). They are applied only while
        // this level is loaded, so the shared project settings — and Level 2's look — stay untouched.
        const string LevelPipelineResource = "Level1_RPAsset";
        RenderPipelineAsset _previousPipeline;
        bool _pipelineSwapped;
        AnisotropicFiltering _previousAniso;

        void Awake()
        {
            I = this;
            _previousAniso = QualitySettings.anisotropicFiltering;
            SettingsData.Load();
            ApplyLevelPipeline();
        }

        /// <summary>Uses Level 1's render settings. Called again after the quality level changes.</summary>
        public void ApplyLevelPipeline()
        {
            var rp = Resources.Load<RenderPipelineAsset>(LevelPipelineResource);
            if (rp == null || QualitySettings.renderPipeline == rp) return;
            _previousPipeline = QualitySettings.renderPipeline;
            QualitySettings.renderPipeline = rp;
            _pipelineSwapped = true;
        }

        /// <summary>Puts the project's own render settings back (before a quality change or when leaving).</summary>
        public void RestoreProjectPipeline()
        {
            if (!_pipelineSwapped) return;
            QualitySettings.renderPipeline = _previousPipeline;
            _pipelineSwapped = false;
        }

        void OnDestroy()
        {
            // leave the shared settings exactly as they were, so the next scene (Level 2 / menu) looks as designed
            RestoreProjectPipeline();
            QualitySettings.anisotropicFiltering = _previousAniso;
            if (I == this) I = null;
        }

        /// <summary>Name of the title-screen scene (Mariam's menu). "Main Menu" buttons load it.</summary>
        public const string MenuScene = "MainMenu";

        void Start()
        {
            SettingsData.Apply();
            if (player == null) player = FindFirstObjectByType<FirstPersonController>();
            // The title screen is its own scene now, so the level always opens with the wake-up intro.
            bool quick = SkipMenuOnLoad;
            SkipMenuOnLoad = false;
            if (!quick && wakeUpIntro) SaveSystem.StartNewGame(); // coming from the title screen = a fresh run
            GameUI.I?.SetFade(1f);
            StartCoroutine(IntroRoutine(quick));
        }

        void SetCameras(bool menu)
        {
            if (menuCamera != null) menuCamera.gameObject.SetActive(menu);
            if (player != null) player.SetCameraActive(!menu);
        }

        public void SetState(GameState s)
        {
            State = s;
            bool frozen = s == GameState.Paused || s == GameState.GameOver;
            Time.timeScale = frozen ? 0f : 1f;
            bool lockCursor = s == GameState.Playing;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
            OnStateChanged?.Invoke(s);
        }

        void Update()
        {
            if (State == GameState.Playing) LevelTime += Time.deltaTime;

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Playing) Pause();
                else if (State == GameState.Paused) { if (!GameUI.I || !GameUI.I.BackFromSubMenu()) Resume(); }
                else if (State == GameState.Overlay) GameUI.I?.CloseAllWindows();
            }
        }

        // ---------------- menu actions
        public void StartNewGame()
        {
            SaveSystem.StartNewGame();
            StartCoroutine(IntroRoutine(false));
        }

        IEnumerator IntroRoutine(bool quick)
        {
            SetState(GameState.Intro);
            var ui = GameUI.I;
            ui?.SetFade(1f);
            ui?.HideMainMenu();
            SetCameras(menu: false);
            if (player != null && playerSpawn != null) player.Teleport(playerSpawn.position, playerSpawn.eulerAngles.y);
            AudioManager.I?.PlayAmbience();

            if (!wakeUpIntro)
            {
                // later chapters: no wake-up, just open the eyes on the new place
                if (ui != null) yield return ui.FadeTo(0f, 1.2f);
                LevelTime = 0f;
                SetState(GameState.Playing);
                QuestManager.I?.Begin();
                if (!string.IsNullOrEmpty(chapterTitle)) ui?.AnnounceArea(chapterTitle, chapterSubtitle);
                yield break;
            }

            // wake-up: lying on the ground looking at the canopy, eyes blink open, then sit up
            if (player != null) player.BeginWakeUp();
            if (ui != null)
            {
                ui.SetEyelids(1f);
                ui.SetFade(0f);
                yield return ui.Blink(0.35f, 0.7f);
                yield return ui.Blink(0.6f, 0.5f);
                yield return ui.Blink(1f, 0.6f);
            }
            if (player != null) yield return player.WakeUpRoutine(quick ? 0.6f : 2.2f);
            ui?.SetEyelids(0f);

            LevelTime = 0f;
            SetState(GameState.Playing);
            QuestManager.I?.Begin();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            _stateBeforePause = State;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            SetState(GameState.Playing);
        }

        public void OpenOverlay()
        {
            if (State == GameState.Playing) SetState(GameState.Overlay);
        }

        public void CloseOverlay()
        {
            if (State == GameState.Overlay) SetState(GameState.Playing);
        }

        public void RestartLevel()
        {
            Time.timeScale = 1f;
            SkipMenuOnLoad = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitToMainMenu()
        {
            Time.timeScale = 1f;
            SkipMenuOnLoad = false;
            if (Application.CanStreamedLevelBeLoaded(MenuScene)) SceneManager.LoadScene(MenuScene);
            else SceneManager.LoadScene(0); // first scene in Build Settings
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void TriggerGameOver()
        {
            if (State == GameState.GameOver || State == GameState.Completed) return;
            StartCoroutine(GameOverRoutine());
        }

        IEnumerator GameOverRoutine()
        {
            SetState(GameState.Intro); // freeze input while the screen fades
            AudioManager.I?.PlaySfx("wrong", 0.8f, 0.6f);
            if (GameUI.I != null) yield return GameUI.I.FadeTo(0.6f, 1.2f);
            SetState(GameState.GameOver);
        }

        public void CompleteLevel()
        {
            if (State == GameState.Completed) return;
            SaveSystem.SetKey(1);
            SaveSystem.SetLevelReached(2);
            AudioManager.I?.PlaySfx("success");
            SetState(GameState.Completed);
        }

        public void CompleteLevelAfter(float seconds) { StartCoroutine(CompleteAfter(seconds)); }

        IEnumerator CompleteAfter(float s)
        {
            yield return new WaitForSeconds(s);
            CompleteLevel();
        }

        public void ContinueToNextLevel()
        {
            Time.timeScale = 1f;
            if (!string.IsNullOrEmpty(nextLevelScene) && Application.CanStreamedLevelBeLoaded(nextLevelScene))
                SceneManager.LoadScene(nextLevelScene);
            else
            {
                QuitToMainMenu();
            }
        }
    }
}
