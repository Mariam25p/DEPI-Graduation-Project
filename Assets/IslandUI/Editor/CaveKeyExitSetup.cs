using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Add Cave Key + Exit (Level 3)
// 1) Puts the Key of the Cave above the puzzle box (hidden until the card puzzle is won).
// 2) Builds the cave exit (a rock in front of bright daylight) where the Scene view is looking,
//    facing the Scene camera. Look at the far cave wall first, then run it.
// Run again: rebuilds both, keeping the exit where it was.
public static class CaveKeyExitSetup
{
    const string ScenePath = "Assets/Cave/Level3.unity";
    const string Holotna = "Assets/Holotna/Mountain/Prefabs/";
    const string Folder = "Assets/IslandUI/Level3Cave";
    const string KeyName = "Key of the Cave";
    const string ExitName = "Cave Exit (daylight)";

    [MenuItem("Tools/Island UI/Add Cave Key + Exit (Level 3)")]
    public static void Run()
    {
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        EnsureFolder(Folder);

        // ---------------- exit (placement first, so the key can point at it)
        Vector3 pos; Quaternion rot;
        var oldExit = GameObject.Find(ExitName);
        if (oldExit) { pos = oldExit.transform.position; rot = oldExit.transform.rotation; Undo.DestroyObjectImmediate(oldExit); }
        else
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) { EditorUtility.DisplayDialog("Cave Exit", "Open the Scene view, look at the cave wall where the exit should be, then run this again.", "OK"); return; }
            pos = Ground(sv.pivot);
            Vector3 toCam = sv.camera.transform.position - pos; toCam.y = 0f;
            rot = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam.normalized) : Quaternion.identity;
        }
        var exit = BuildExit();
        exit.transform.SetPositionAndRotation(pos, rot);

        // ---------------- key
        var oldKey = GameObject.Find(KeyName);
        if (oldKey) Undo.DestroyObjectImmediate(oldKey);
        var station = Object.FindAnyObjectByType<CavePuzzleStation>(FindObjectsInactive.Include);
        Vector3 keyPos = station ? TopOf(station.gameObject) + Vector3.up * 1.0f : pos + rot * Vector3.forward * 3f + Vector3.up * 1.2f;
        var key = BuildKey(keyPos);
        key.exit = exit;

        Selection.activeGameObject = exit.gameObject;
        SceneView.lastActiveSceneView?.FrameSelected();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Cave] Key + exit added to Level3. Move '" + ExitName + "' if you want the exit somewhere else (its front faces blue Z).");
    }

    static CaveExit BuildExit()
    {
        var root = new GameObject(ExitName);
        Undo.RegisterCreatedObjectUndo(root, "Cave Exit");

        var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = "Daylight (outside)";
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0f, 1.9f, -0.9f);
        glow.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        glow.transform.localScale = new Vector3(3.2f, 3.8f, 1f);
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.GetComponent<Renderer>().sharedMaterial = Mat("Daylight", "Universal Render Pipeline/Unlit", new Color(1f, 0.96f, 0.82f));

        var rock = Rock("Rock02", root.transform, "Fallen Rock", new Vector3(0f, 0f, -0.2f), new Vector3(3.8f, 3.9f, 2.4f), 15f);
        if (!rock.GetComponentInChildren<Collider>()) rock.AddComponent<MeshCollider>();
        Rock("Rock01", root.transform, "Rubble L", new Vector3(-2.3f, 0f, 0.2f), new Vector3(1.4f, 1.3f, 1.4f), 70f);
        Rock("Rock01", root.transform, "Rubble R", new Vector3(2.3f, 0f, 0.1f), new Vector3(1.2f, 1.0f, 1.2f), 200f);

        var lightGO = new GameObject("Daylight Light");
        lightGO.transform.SetParent(root.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 2f, 0.6f);
        var l = lightGO.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.93f, 0.75f); l.range = 14f; l.intensity = 0f;

        var enter = new GameObject("Enter Point");
        enter.transform.SetParent(root.transform, false);
        enter.transform.localPosition = new Vector3(0f, 0f, -0.3f);

        var exit = root.AddComponent<CaveExit>();
        exit.blockingRock = rock.transform;
        exit.daylight = l;
        exit.glow = glow;
        exit.enterPoint = enter.transform;
        exit.rumbleSound = Clip("Puzzle_StonesRise");
        return exit;
    }

    static CaveKey BuildKey(Vector3 at)
    {
        var root = new GameObject(KeyName);
        Undo.RegisterCreatedObjectUndo(root, "Cave Key");
        root.transform.position = at;
        var gold = Mat("KeyGold", "Universal Render Pipeline/Lit", new Color(1f, 0.78f, 0.25f), true);

        var model = new GameObject("Model");
        model.transform.SetParent(root.transform, false);
        model.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Part(PrimitiveType.Cylinder, model.transform, "Bow", new Vector3(0f, 0.32f, 0f), new Vector3(0.34f, 0.04f, 0.34f), Quaternion.Euler(90f, 0f, 0f), gold);
        Part(PrimitiveType.Cube, model.transform, "Shaft", new Vector3(0f, -0.05f, 0f), new Vector3(0.07f, 0.6f, 0.07f), Quaternion.identity, gold);
        Part(PrimitiveType.Cube, model.transform, "Tooth 1", new Vector3(0.08f, -0.3f, 0f), new Vector3(0.12f, 0.06f, 0.06f), Quaternion.identity, gold);
        Part(PrimitiveType.Cube, model.transform, "Tooth 2", new Vector3(0.07f, -0.2f, 0f), new Vector3(0.09f, 0.05f, 0.06f), Quaternion.identity, gold);
        Part(PrimitiveType.Sphere, model.transform, "Gem", new Vector3(0f, 0.32f, 0f), new Vector3(0.12f, 0.12f, 0.12f), Quaternion.identity,
             Mat("KeyGem", "Universal Render Pipeline/Lit", new Color(0.3f, 0.9f, 1f), true));

        var lightGO = new GameObject("Glow");
        lightGO.transform.SetParent(root.transform, false);
        var l = lightGO.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.85f, 0.4f); l.range = 4f; l.intensity = 2.5f;

        var col = root.AddComponent<SphereCollider>();
        col.isTrigger = true; col.radius = 0.5f;

        var key = root.AddComponent<CaveKey>();
        key.prompt = "Take the Key of the Cave";
        key.appearSound = Clip("Puzzle_StoneCorrect");
        key.takeSound = Clip("Gem_Collect");
        return key;
    }

    // ---------------------------------------------------------------- helpers
    static void Part(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    static Vector3 TopOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return go.transform.position;
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    static AudioClip Clip(string name)
    {
        var g = AssetDatabase.FindAssets(name + " t:AudioClip", new[] { "Assets/Audio/Edited" });
        return g.Length > 0 ? AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g[0])) : null;
    }

    static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
        return p;
    }

    static GameObject Rock(string prefab, Transform parent, string name, Vector3 bottom, Vector3 size, float yaw)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Holotna + prefab + ".prefab");
        GameObject go;
        if (src) go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
        else { go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.transform.SetParent(parent, false); }
        go.name = name;
        foreach (var tr in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 s = WorldBounds(go).size, k = go.transform.localScale;
        go.transform.localScale = new Vector3(k.x * size.x / Mathf.Max(s.x, 0.001f), k.y * size.y / Mathf.Max(s.y, 0.001f), k.z * size.z / Mathf.Max(s.z, 0.001f));
        Bounds b = WorldBounds(go);
        go.transform.position += new Vector3(bottom.x - b.center.x, bottom.y - 0.2f - b.min.y, bottom.z - b.center.z);
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Material Mat(string name, string shader, Color color, bool emissive = false)
    {
        string path = $"{Folder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find(shader) ?? Shader.Find("Universal Render Pipeline/Lit"));
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
        if (emissive && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 1.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.8f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.7f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int i = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, i));
        AssetDatabase.CreateFolder(path.Substring(0, i), path.Substring(i + 1));
    }
}
