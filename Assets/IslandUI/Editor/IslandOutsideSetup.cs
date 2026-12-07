using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Build Island Outside (after the cave)
// Makes the scene the player walks out into after Level 3: a copy of the island from the main menu,
// with the player standing in front of a cave mouth (the way she came out), the HUD, and a welcome message.
// Then sets Level3's Cave Exit to load it.
// FIRST TIME: the copy opens; look in the Scene view at the spot where she should come out, run it again.
public static class IslandOutsideSetup
{
    const string MenuPath = "Assets/Scenes/MainMenu.unity";
    const string OutsidePath = "Assets/Scenes/IslandOutside.unity";
    const string OutsideName = "IslandOutside";
    const string Level3Path = "Assets/Cave/Level3.unity";
    const string MouthName = "Cave Mouth (way out)";

    [MenuItem("Tools/Island UI/Build Island Outside (after the cave)")]
    public static void Run()
    {
        bool fresh = false;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(OutsidePath) == null)
        {
            if (!AssetDatabase.CopyAsset(MenuPath, OutsidePath)) { Debug.LogError("[Outside] Could not copy MainMenu.unity"); return; }
            fresh = true;
        }
        if (EditorSceneManager.GetActiveScene().path != OutsidePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(OutsidePath, OpenSceneMode.Single);
            StripMenu();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            if (fresh || !Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include))
            {
                EditorUtility.DisplayDialog("Island Outside",
                    "The island copy is open.\n\nIn the Scene view, look at the spot where she should come out of the cave " +
                    "(the Scene camera = the direction she walks), then run this menu again.", "OK");
                return;
            }
        }

        StripMenu();

        var sv = SceneView.lastActiveSceneView;
        Vector3 pos; Quaternion rot;
        var oldMouth = GameObject.Find(MouthName);
        if (oldMouth) { pos = oldMouth.transform.position; rot = oldMouth.transform.rotation; Undo.DestroyObjectImmediate(oldMouth); }
        else
        {
            if (sv == null) { EditorUtility.DisplayDialog("Island Outside", "Open the Scene view first.", "OK"); return; }
            pos = CaveEntranceSetup.Ground(sv.pivot);
            Vector3 toCam = sv.camera.transform.position - pos; toCam.y = 0f;
            rot = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam.normalized) : Quaternion.identity;
        }

        // The cave mouth she walks out of (open, lit a little inside).
        var mouth = new GameObject(MouthName);
        Undo.RegisterCreatedObjectUndo(mouth, "Cave Mouth");
        CaveEntranceSetup.BuildMouth(mouth.transform);
        var glow = new GameObject("Cave Glow");
        glow.transform.SetParent(mouth.transform, false);
        glow.transform.localPosition = new Vector3(0f, 1.6f, -1.6f);
        var gl = glow.AddComponent<Light>();
        gl.type = LightType.Point; gl.color = new Color(1f, 0.72f, 0.38f); gl.range = 8f; gl.intensity = 2.5f;
        mouth.transform.SetPositionAndRotation(pos, rot);
        mouth.transform.localScale = Vector3.one * 1.4f;

        // Player: just outside the mouth, walking away from it.
        Vector3 forward = rot * Vector3.forward;
        Vector3 start = CaveEntranceSetup.Ground(pos + forward * 4.5f + Vector3.up * 2f);
        var fpc = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
        if (fpc)
        {
            fpc.transform.SetPositionAndRotation(start + Vector3.up * 0.05f, Quaternion.LookRotation(forward));
        }
        else
        {
            var cam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (!cam) { var cg = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cam = cg.GetComponent<Camera>(); }
            cam.gameObject.SetActive(true);
            cam.tag = "MainCamera";
            fpc = LakeLevelBuilder.BuildPlayer(cam, start, forward);
            fpc.tag = "Player";
        }
        var settings = Resources.Load<CharacterSkinSettings>("CharacterSkinSettings");
        if (settings) { fpc.grassSteps = settings.grassSteps; fpc.stoneSteps = settings.stoneSteps; }
        EditorUtility.SetDirty(fpc);

        if (!Object.FindAnyObjectByType<LevelHUD>(FindObjectsInactive.Include)) LakeLevelBuilder.BuildHUD();
        if (!Object.FindAnyObjectByType<SceneIntroToast>(FindObjectsInactive.Include))
        {
            var intro = new GameObject("Welcome Message").AddComponent<SceneIntroToast>();
            intro.second = "The treasure must be somewhere on this island...";
        }

        Selection.activeGameObject = fpc.gameObject;
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        AddToBuildSettings();
        LinkFromLevel3();
        EditorSceneManager.OpenScene(OutsidePath, OpenSceneMode.Single);
        Debug.Log("[Outside] IslandOutside ready. Level3's cave exit now leads here.");
    }

    // Removes the main-menu-only parts from the copied island.
    static void StripMenu()
    {
        foreach (var m in Object.FindObjectsByType<MainMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var canvas = m.GetComponentInParent<Canvas>(true);
            Undo.DestroyObjectImmediate(canvas ? canvas.rootCanvas.gameObject : m.gameObject);
        }
        foreach (var o in Object.FindObjectsByType<MenuCameraOrbit>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(o);
    }

    static void AddToBuildSettings()
    {
        var list = EditorBuildSettings.scenes.Where(s => s.path != OutsidePath).ToList();
        int after = list.FindIndex(s => s.path.EndsWith("/Level3_Puzzle.unity"));
        if (after < 0) after = list.FindIndex(s => s.path == Level3Path);
        list.Insert(after >= 0 ? after + 1 : list.Count, new EditorBuildSettingsScene(OutsidePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    static void LinkFromLevel3()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Level3Path) == null) return;
        var s = EditorSceneManager.OpenScene(Level3Path, OpenSceneMode.Single);
        var exit = Object.FindAnyObjectByType<CaveExit>(FindObjectsInactive.Include);
        if (exit)
        {
            exit.nextScene = OutsideName;
            EditorUtility.SetDirty(exit);
            EditorSceneManager.MarkSceneDirty(s);
            EditorSceneManager.SaveScene(s);
        }
        else Debug.LogWarning("[Outside] No Cave Exit in Level3 yet (Tools > Island UI > Add Cave Key + Exit).");
    }
}
