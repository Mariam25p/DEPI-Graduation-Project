using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Set Up Level 3 (Cave)
// Brings Mariam Moataz's cave (from the Origin-CaveLevel branch) into the game as Level 3:
//  1. moves her files into Assets/Cave/ (GUIDs kept, nothing breaks) and renames
//     CaveScene -> Level3, gradProject -> Level3_Puzzle, OpenPuzzelScene.cs -> OpenPuzzleScene.cs;
//  2. in Level3: swaps her capsule player for our FirstPersonController (so the team character,
//     E-interaction, HUD and pause work), and turns the puzzle box into "press E to solve";
//  3. the puzzle opens on top of the cave; winning gives key 3 (SaveSystem) and the complete panel;
//  4. adds Level3 (after ForestRest2) and Level3_Puzzle to Build Settings.
// Safe to run again.
public static class Level3Setup
{
    const string CaveFolder = "Assets/Cave";
    const string Level3Path = CaveFolder + "/Level3.unity";
    const string PuzzlePath = CaveFolder + "/Level3_Puzzle.unity";

    [MenuItem("Tools/Island UI/Set Up Level 3 (Cave)")]
    public static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        MoveFiles();
        AddTag("Box");

        if (!System.IO.File.Exists(Level3Path)) { EditorUtility.DisplayDialog("Level 3", "Level3.unity not found. Did the cave files come in?", "OK"); return; }
        var scene = EditorSceneManager.OpenScene(Level3Path, OpenSceneMode.Single);

        // --- player ---
        var fpc = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
        if (!fpc)
        {
            var old = Object.FindAnyObjectByType<PlayerMovementRigidbody>(FindObjectsInactive.Include);
            Vector3 start = old ? old.transform.position + Vector3.down * 1f : Vector3.zero; // capsule centre -> feet
            Vector3 dir = old ? Vector3.ProjectOnPlane(old.transform.forward, Vector3.up) : Vector3.forward;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;

            Camera cam = null;
            if (old && old.playerCamera) cam = old.playerCamera.GetComponent<Camera>();
            if (!cam) cam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (!cam) { var cg = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cam = cg.GetComponent<Camera>(); }
            cam.gameObject.SetActive(true);
            cam.tag = "MainCamera";

            fpc = LakeLevelBuilder.BuildPlayer(cam, start, dir.normalized);
            fpc.tag = "Player";
            if (old) old.gameObject.SetActive(false);

            // any other camera / listener in the scene is switched off
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c != cam) c.gameObject.SetActive(false);

            var steps = AssetDatabase.FindAssets("Footstep_Stone t:AudioClip", new[] { "Assets/Audio/Edited" })
                .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            if (steps.Length > 0) { fpc.stoneSteps = steps; fpc.grassSteps = steps; }
        }

        // --- HUD ---
        if (!Object.FindAnyObjectByType<LevelHUD>(FindObjectsInactive.Include)) LakeLevelBuilder.BuildHUD();

        // --- level manager ---
        var mgr = Object.FindAnyObjectByType<CaveLevelManager>(FindObjectsInactive.Include);
        if (!mgr) mgr = new GameObject("Cave Level Manager").AddComponent<CaveLevelManager>();
        mgr.player = fpc;
        EditorUtility.SetDirty(mgr);

        // --- puzzle box: OpenPuzzleScene (loads a scene on touch) -> press E station ---
        var box = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .FirstOrDefault(m => m && m.GetType().Name == "OpenPuzzleScene");
        GameObject boxGo = box ? box.gameObject : Object.FindAnyObjectByType<CavePuzzleStation>(FindObjectsInactive.Include)?.gameObject;
        if (!boxGo) // script not resolved yet (it was just renamed): find her box by name
            boxGo = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                          .Select(t => t.gameObject).FirstOrDefault(g => g.name.ToLower().Contains("wood_box"));
        if (box) Object.DestroyImmediate(box);
        if (boxGo) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(boxGo);
        if (boxGo)
        {
            var station = boxGo.GetComponent<CavePuzzleStation>() ?? boxGo.AddComponent<CavePuzzleStation>();
            station.prompt = "Solve the Cave Puzzle";
            station.manager = mgr;
            if (!boxGo.GetComponent<Collider>()) boxGo.AddComponent<BoxCollider>();
            EditorUtility.SetDirty(station);
        }
        else Debug.LogWarning("[Level3] Puzzle box not found. Add a CavePuzzleStation to any object and drag the Cave Level Manager into it.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuildSettings();
        Debug.Log("[Level3] Done: Assets/Cave/Level3.unity (player, HUD, puzzle box) + Build Settings.");
    }

    static void MoveFiles()
    {
        if (!AssetDatabase.IsValidFolder(CaveFolder)) AssetDatabase.CreateFolder("Assets", "Cave");
        foreach (var f in new[] { "Scripts", "Art" })
            if (!AssetDatabase.IsValidFolder($"{CaveFolder}/{f}")) AssetDatabase.CreateFolder(CaveFolder, f);

        var moves = new List<(string from, string to)>
        {
            ("Assets/CaveScene.unity", Level3Path),
            ("Assets/gradProject.unity", PuzzlePath),
            ("Assets/CardView.cs", CaveFolder + "/Scripts/CardView.cs"),
            ("Assets/MemoryGameManager.cs", CaveFolder + "/Scripts/MemoryGameManager.cs"),
            ("Assets/UIManager.cs", CaveFolder + "/Scripts/UIManager.cs"),
            ("Assets/PlayerMovementRigidbody.cs", CaveFolder + "/Scripts/PlayerMovementRigidbody.cs"),
            ("Assets/OpenPuzzelScene.cs", CaveFolder + "/Scripts/OpenPuzzleScene.cs"),
            ("Assets/Card.prefab", CaveFolder + "/Art/Card.prefab"),
            ("Assets/Gemini_Generated_Image_ms21u2ms21u2ms21.png", CaveFolder + "/Art/CardFaces.png"),
            ("Assets/Scenes/Materials", CaveFolder + "/Materials"),
            ("Assets/Scenes/textures", CaveFolder + "/Textures"),
        };
        foreach (var (from, to) in moves)
        {
            if (!System.IO.File.Exists(from) && !AssetDatabase.IsValidFolder(from)) continue;
            string err = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(err)) Debug.LogWarning($"[Level3] Move {from} -> {to}: {err}");
        }
        AssetDatabase.Refresh();
    }

    static void AddTag(string tag)
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tm.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        tm.ApplyModifiedPropertiesWithoutUndo();
    }

    static void AddToBuildSettings()
    {
        var list = EditorBuildSettings.scenes.Where(s => s.path != Level3Path && s.path != PuzzlePath).ToList();
        int after = list.FindIndex(s => s.path.EndsWith("/ForestRest2.unity"));
        int at = after >= 0 ? after + 1 : list.Count;
        list.Insert(at, new EditorBuildSettingsScene(Level3Path, true));
        list.Insert(at + 1, new EditorBuildSettingsScene(PuzzlePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
}
