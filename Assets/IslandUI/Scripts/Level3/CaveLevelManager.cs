using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// Level 3 (the cave): opens the teammate's card puzzle scene ON TOP of the cave (additively),
// and when it is won gives the third key (shared SaveSystem) and shows the level-complete panel.
public class CaveLevelManager : MonoBehaviour
{
    [Tooltip("Scene with the card-matching puzzle (must be in Build Settings).")]
    public string puzzleScene = "Level3_Puzzle";
    public FirstPersonController player;

    [Header("Texts")]
    public string keyName = "Key of the Cave";
    public string openedToast = "Match the pairs before the time runs out!";
    public string lostToast = "Time's up! Press E on the box to try again.";
    public float closeDelayAfterLose = 2.5f;
    public float closeDelayAfterWin = 1.5f;

    public bool Solved { get; private set; }
    public bool PuzzleOpen { get; private set; }

    Camera playerCam;
    AudioListener playerListener;
    Scene puzzle;
    MemoryGameManager game;

    void Start()
    {
        // Compass: first lead her to the puzzle box.
        var station = FindAnyObjectByType<CavePuzzleStation>();
        if (station) IslandCompass.Show(station.transform, "Cave Puzzle");
    }

    void Awake()
    {
        if (!player) player = FindAnyObjectByType<FirstPersonController>();
        if (player)
        {
            playerCam = player.GetComponentInChildren<Camera>(true);
            playerListener = player.GetComponentInChildren<AudioListener>(true);
        }
    }

    public void OpenPuzzle()
    {
        if (Solved || PuzzleOpen) return;
        if (!Application.CanStreamedLevelBeLoaded(puzzleScene))
        {
            LevelHUD.Toast($"'{puzzleScene}' is not in Build Settings.");
            return;
        }
        StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        PuzzleOpen = true;
        FirstPersonController.InputBlocked = true;
        FirstPersonController.LockCursor(false);

        // Turn ours off BEFORE the puzzle scene loads, so there is only ever one
        // camera listener and one EventSystem (the puzzle scene brings its own).
        if (playerListener) playerListener.enabled = false;
        ourEventSystems.Clear();
        foreach (var es in FindObjectsByType<EventSystem>(FindObjectsSortMode.None))
        {
            ourEventSystems.Add(es.gameObject);
            es.gameObject.SetActive(false);
        }
        if (LevelHUD.Instance) LevelHUD.Instance.gameObject.SetActive(false);

        var op = SceneManager.LoadSceneAsync(puzzleScene, LoadSceneMode.Additive);
        while (!op.isDone) yield return null;
        puzzle = SceneManager.GetSceneByName(puzzleScene);
        if (playerCam) playerCam.enabled = false;

        // If the puzzle scene has no EventSystem, give ours back.
        if (FindAnyObjectByType<EventSystem>() == null)
            foreach (var go in ourEventSystems) if (go) go.SetActive(true);

        game = FindInScene<MemoryGameManager>(puzzle);
        if (game)
        {
            game.OnGameWin += OnWin;
            game.OnGameLose += OnLose;
        }
    }

    readonly System.Collections.Generic.List<GameObject> ourEventSystems = new System.Collections.Generic.List<GameObject>();

    void OnLose()
    {
        if (Solved || closing) return;
        StartCoroutine(CloseAfterLose());
    }

    bool closing;

    // Lost: show "Time's up" for a moment, then go back to the cave. Press E on the box to play again.
    IEnumerator CloseAfterLose()
    {
        closing = true;
        yield return new WaitForSecondsRealtime(closeDelayAfterLose);
        if (game) { game.OnGameWin -= OnWin; game.OnGameLose -= OnLose; }
        var op = SceneManager.UnloadSceneAsync(puzzle);
        while (op != null && !op.isDone) yield return null;
        RestoreCave();
        FirstPersonController.InputBlocked = false;
        FirstPersonController.LockCursor(true);
        LevelHUD.Toast(lostToast);
        closing = false;
    }

    void RestoreCave()
    {
        if (playerCam) playerCam.enabled = true;
        if (playerListener) playerListener.enabled = true;
        foreach (var go in ourEventSystems) if (go) go.SetActive(true);
        if (LevelHUD.Instance) LevelHUD.Instance.gameObject.SetActive(true);
        PuzzleOpen = false;
    }

    void OnWin()
    {
        if (Solved) return;
        Solved = true;
        StartCoroutine(CloseAfterWin());
    }

    IEnumerator CloseAfterWin()
    {
        yield return new WaitForSecondsRealtime(closeDelayAfterWin);
        if (game) { game.OnGameWin -= OnWin; game.OnGameLose -= OnLose; }
        var op = SceneManager.UnloadSceneAsync(puzzle);
        while (op != null && !op.isDone) yield return null;

        RestoreCave();

        // The key rises out of the box; taking it saves the third key and opens the way out (CaveKey -> CaveExit).
        var key = FindAnyObjectByType<CaveKey>(FindObjectsInactive.Include);
        if (key)
        {
            FirstPersonController.InputBlocked = false;
            FirstPersonController.LockCursor(true);
            key.Appear();
            yield break;
        }

        // No key in the scene: old behaviour (save the key + level-complete panel).
        ForestEscape.SaveSystem.SetKey(3);
        ForestEscape.SaveSystem.SetLevelReached(4);
        if (LevelHUD.Instance) LevelHUD.Instance.OnGemCollected(keyName);
        else { FirstPersonController.InputBlocked = false; FirstPersonController.LockCursor(true); }
    }

    static T FindInScene<T>(Scene s) where T : Component
    {
        foreach (var root in s.GetRootGameObjects())
        {
            var c = root.GetComponentInChildren<T>(true);
            if (c) return c;
        }
        return null;
    }
}
