using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Import Team Character (MechanicGirl)
// Copies ONLY the files the teammate's character actually uses (mesh, materials, the textures those
// materials use, shaders, animations, controller, her 2 scripts) from her extracted project into
// Assets/Characters/MechanicGirl, keeping the original GUIDs so every reference stays connected.
//
// Tools > Island UI > Make Character Test Scene
// Copies Level2 into Assets/Scenes/CharacterTest.unity and swaps the first-person player for the
// character + her third-person camera, so you can try it without touching Level2.
public static class TeamCharacterImport
{
    const string SourceAssets = @"C:\Users\Mariam Shaaban\OneDrive\Desktop\Mystery Island\Mystery Island\Assets";
    const string DestRoot = "Assets/Characters/MechanicGirl";
    const string PrefabPath = DestRoot + "/MechanicGirl_Player.prefab";
    static readonly string[] TextExt = { ".mat", ".controller", ".anim", ".prefab", ".asset", ".shadergraph", ".shadersubgraph", ".overrideController", ".mask", ".unity" };
    static readonly Regex GuidRx = new Regex(@"guid: ([0-9a-f]{32})");

    [MenuItem("Tools/Island UI/Import Team Character (MechanicGirl)")]
    public static void Import()
    {
        if (!Directory.Exists(SourceAssets))
        {
            EditorUtility.DisplayDialog("Import Team Character", "Can't find the teammate's project at:\n" + SourceAssets, "OK");
            return;
        }
        if (!File.Exists(PrefabPath))
        {
            EditorUtility.DisplayDialog("Import Team Character", "Missing " + PrefabPath, "OK");
            return;
        }

        // guid -> source file (from every .meta under her IdaFaber folder and her Scripts folder)
        var map = new Dictionary<string, string>();
        foreach (var dir in new[] { Path.Combine(SourceAssets, "Art", "IdaFaber"), Path.Combine(SourceAssets, "Scripts") })
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var meta in Directory.GetFiles(dir, "*.meta", SearchOption.AllDirectories))
            {
                var asset = meta.Substring(0, meta.Length - 5);
                if (!File.Exists(asset)) continue; // folder meta
                var m = GuidRx.Match(File.ReadAllText(meta));
                if (m.Success) map[m.Groups[1].Value] = asset;
            }
        }

        // Walk dependencies starting from the character prefab + her two scripts
        var todo = new Queue<string>(GuidRx.Matches(File.ReadAllText(PrefabPath)).Cast<Match>().Select(x => x.Groups[1].Value));
        foreach (var kv in map)
            if (kv.Value.EndsWith("CharacterMovement3D.cs") || kv.Value.EndsWith("FreeLookCamera.cs")) todo.Enqueue(kv.Key);

        var needed = new HashSet<string>();
        while (todo.Count > 0)
        {
            var g = todo.Dequeue();
            if (!map.TryGetValue(g, out var src) || !needed.Add(src)) continue;
            if (TextExt.Contains(Path.GetExtension(src).ToLowerInvariant()))
                foreach (Match m in GuidRx.Matches(File.ReadAllText(src))) todo.Enqueue(m.Groups[1].Value);
        }

        // Copy (file + .meta) keeping the folder layout under IdaFaber
        long bytes = 0; int count = 0;
        string ida = Path.Combine(SourceAssets, "Art", "IdaFaber") + Path.DirectorySeparatorChar;
        string scripts = Path.Combine(SourceAssets, "Scripts") + Path.DirectorySeparatorChar;
        foreach (var src in needed)
        {
            string rel = src.StartsWith(ida) ? src.Substring(ida.Length)
                       : src.StartsWith(scripts) ? Path.Combine("Scripts", src.Substring(scripts.Length))
                       : Path.GetFileName(src);
            string dst = Path.Combine(DestRoot, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Copy(src, dst, true);
            File.Copy(src + ".meta", dst + ".meta", true);
            bytes += new FileInfo(src).Length; count++;
        }

        AssetDatabase.Refresh();
        AssetDatabase.ImportAsset(PrefabPath, ImportAssetOptions.ForceUpdate);
        Debug.Log($"[TeamCharacter] Copied {count} files ({bytes / 1048576f:0.0} MB) into {DestRoot}.");
        EditorUtility.DisplayDialog("Import Team Character",
            $"Done: {count} files ({bytes / 1048576f:0.0} MB) copied into\n{DestRoot}\n\nNext: Tools > Island UI > Make Character Test Scene", "OK");
    }

    [MenuItem("Tools/Island UI/Make Character Test Scene")]
    public static void MakeTestScene()
    {
        const string level2 = "Assets/Scenes/Level2.unity";
        const string test = "Assets/Scenes/CharacterTest.unity";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab) { EditorUtility.DisplayDialog("Character Test", "Run 'Import Team Character' first.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        AssetDatabase.CopyAsset(level2, test);
        var scene = EditorSceneManager.OpenScene(test, OpenSceneMode.Single);

        // Hide the first-person player (and its camera)
        var fps = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
        Vector3 spawn = fps ? fps.transform.position : Vector3.zero;
        Quaternion rot = fps ? fps.transform.rotation : Quaternion.identity;
        if (fps) fps.gameObject.SetActive(false);

        // Character
        var ch = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        ch.name = "Character";
        ch.transform.SetPositionAndRotation(spawn, rot);

        // Third-person camera with her FreeLookCamera
        var camGo = new GameObject("Third Person Camera");
        camGo.tag = "MainCamera";
        camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();
        var urpData = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (urpData != null) camGo.AddComponent(urpData);
        camGo.transform.SetPositionAndRotation(spawn + rot * new Vector3(0, 2.5f, -5f), rot);
        var freeLook = AddByName(camGo, "FreeLookCamera");
        if (freeLook) SetRef(freeLook, "target", ch.transform);

        var move = ch.GetComponents<MonoBehaviour>().FirstOrDefault(c => c && c.GetType().Name == "CharacterMovement3D");
        if (move) SetRef(move, "cameraTransform", camGo.transform);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = ch;
        Debug.Log("[TeamCharacter] CharacterTest scene ready (Level2 untouched).");
    }

    static Component AddByName(GameObject go, string typeName)
    {
        var t = System.AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => { try { return a.GetTypes(); } catch { return new System.Type[0]; } })
            .FirstOrDefault(x => x.Name == typeName && typeof(MonoBehaviour).IsAssignableFrom(x));
        return t != null ? go.AddComponent(t) : null;
    }

    static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p != null) { p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
