using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static MainMenuBuilder;

// Tools > Island UI > Add Lose Condition (Level 2)
// Adds a "Tries" counter and a "Level Failed" panel to the Level HUD, and wires the puzzle's
// On Failed event to LevelHUD.OnLevelFailed. Safe to run more than once.
public static class LoseConditionSetup
{
    const string ScenePath = "Assets/Scenes/Level2.unity";
    const string Audio = "Assets/Audio/Edited/";

    [MenuItem("Tools/Island UI/Add Lose Condition (Level 2)")]
    public static void Run()
    {
        if (!TmpReady()) return;
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        var hud = Object.FindAnyObjectByType<LevelHUD>(FindObjectsInactive.Include);
        if (!hud) { Debug.LogError("[Lose] No LevelHUD in Level2."); return; }

        AddUI(hud);
        Wire(hud);

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Lose] Tries counter + Level Failed panel added. Puzzle 'On Failed' -> LevelHUD.OnLevelFailed.");
    }

    internal static void AddUI(LevelHUD hud)
    {
        InitSprites();
        Transform t = hud.transform;

        // Tries counter (top-left)
        if (!hud.attemptsRoot)
        {
            var box = Img("Tries Counter", t, new Color(0.10f, 0.07f, 0.04f, 0.75f), rounded);
            box.raycastTarget = false;
            Place(box.gameObject, new Vector2(0, 1), new Vector2(180, -70), new Vector2(300, 70));
            var outline = box.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
            outline.effectDistance = new Vector2(2, -2);
            var txt = Txt("Text", box.transform, "Tries: 3 / 3", 34, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            Stretch(txt.rectTransform);
            hud.attemptsRoot = box.gameObject;
            hud.attemptsText = txt;
        }

        // Level failed panel
        if (!hud.losePanel)
        {
            var lose = Window("Lose Panel", t, new Vector2(900, 540), hud.loseTitleText);
            var body = Txt("Body", lose.transform, hud.loseBodyText, 36, Cream, TextAlignmentOptions.Center);
            Place(body.gameObject, new Vector2(0.5f, 1), new Vector2(0, -240), new Vector2(780, 140));
            var again = MakeButton("Try Again", lose.transform, new Vector2(340, 80), hud.TryAgain, out _);
            Place(again.gameObject, new Vector2(0.5f, 0), new Vector2(-190, 90), new Vector2(340, 80));
            var menu = MakeButton("Main Menu", lose.transform, new Vector2(340, 80), hud.GoToMainMenu, out _);
            Place(menu.gameObject, new Vector2(0.5f, 0), new Vector2(190, 90), new Vector2(340, 80));

            var hover = AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + "UI_Hover.wav");
            var click = AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + "UI_Click.wav");
            foreach (var fx in lose.GetComponentsInChildren<UIButtonFX>(true)) { fx.hoverSound = hover; fx.clickSound = click; }

            hud.losePanel = lose;
            hud.loseTitle = lose.transform.Find("Title").GetComponent<TMP_Text>();
            hud.loseBody = body;
            lose.gameObject.SetActive(false);
        }

        if (!hud.loseSound) hud.loseSound = AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + "Level_Fail.wav");
        EditorUtility.SetDirty(hud);
    }

    internal static void Wire(LevelHUD hud)
    {
        var puzzle = Object.FindAnyObjectByType<SequencePuzzle>(FindObjectsInactive.Include);
        if (!puzzle) return;
        Undo.RecordObject(puzzle, "Wire puzzle fail");
        for (int i = puzzle.onFailed.GetPersistentEventCount() - 1; i >= 0; i--)
            UnityEventTools.RemovePersistentListener(puzzle.onFailed, i);
        UnityEventTools.AddPersistentListener(puzzle.onFailed, hud.OnLevelFailed);
        if (puzzle.maxAttempts <= 0) puzzle.maxAttempts = 3;
        if (!puzzle.wrongMessage.Contains("{0}")) puzzle.wrongMessage = "The stones go dark. {0} tries left.";
        EditorUtility.SetDirty(puzzle);
    }
}
