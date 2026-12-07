using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Add Cave Entrance (Level 2)
// Builds a cave mouth sealed by a big rock (Holotna rocks + torches + a light inside) in Level2,
// at the point you are looking at in the Scene view, facing the Scene camera.
// Look at a spot by the lake edge first, then run it. Run again to rebuild in the same place.
public static class CaveEntranceSetup
{
    const string ScenePath = "Assets/Scenes/Level2.unity";
    const string Holotna = "Assets/Holotna/Mountain/Prefabs/";
    const string Folder = "Assets/IslandUI/Level2Cave";
    const string RootName = "Cave Entrance (to Level 3)";
    const float Scale = 1.4f;   // whole cave size

    [MenuItem("Tools/Island UI/Add Cave Entrance (Level 2)")]
    public static void Run()
    {
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // Where: the old one (if rebuilding), otherwise the Scene view's focus point.
        Vector3 pos;
        Quaternion rot;
        var old = GameObject.Find(RootName);
        if (old)
        {
            pos = old.transform.position;
            rot = old.transform.rotation;
            Undo.DestroyObjectImmediate(old);
        }
        else
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null)
            {
                EditorUtility.DisplayDialog("Cave Entrance", "Open the Scene view and look at the lake edge where the cave should be, then run this again.", "OK");
                return;
            }
            pos = Ground(sv.pivot);
            Vector3 toCam = sv.camera.transform.position - pos;
            toCam.y = 0f;
            rot = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam.normalized) : Quaternion.identity;
        }

        EnsureFolder(Folder);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Cave Entrance");

        BuildMouth(root.transform);

        // The rock that seals it
        var seal = Rock("Rock02", root.transform, "Sealing Rock", new Vector3(0f, 0f, 0.1f), new Vector3(4.2f, 3.9f, 2.6f), 30f);
        if (!seal.GetComponentInChildren<Collider>()) seal.AddComponent<MeshCollider>();

        // Light inside (off until the rock moves)
        var lightGO = new GameObject("Cave Light");
        lightGO.transform.SetParent(root.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 1.6f, -1.2f);
        var caveLight = lightGO.AddComponent<Light>();
        caveLight.type = LightType.Point;
        caveLight.color = new Color(1f, 0.72f, 0.38f);
        caveLight.range = 10f;
        caveLight.intensity = 0f;

        // Beacon above (shows after the key so she notices the cave)
        var beacon = new GameObject("Beacon (after key)");
        beacon.transform.SetParent(root.transform, false);
        beacon.transform.localPosition = new Vector3(0f, 6.5f, 0.5f);
        var bl = beacon.AddComponent<Light>();
        bl.type = LightType.Point;
        bl.color = new Color(1f, 0.85f, 0.45f);
        bl.range = 14f;
        bl.intensity = 4f;
        beacon.AddComponent<TorchFlicker>().baseIntensity = 4f;

        var enter = new GameObject("Enter Point");
        enter.transform.SetParent(root.transform, false);
        enter.transform.localPosition = new Vector3(0f, 0f, -2.8f);   // a few steps INTO the tunnel

        var cave = root.AddComponent<CaveEntrance>();
        cave.blockingRock = seal.transform;
        cave.caveLight = caveLight;
        cave.beacon = beacon;
        cave.enterPoint = enter.transform;
        var rs = Object.FindAnyObjectByType<RisingStones>(FindObjectsInactive.Include);
        if (rs) cave.rumbleSound = rs.riseSound;

        // Into place
        root.transform.SetPositionAndRotation(pos, rot);
        root.transform.localScale = Vector3.one * Scale;
        Selection.activeGameObject = root;
        SceneView.lastActiveSceneView?.FrameSelected();

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Cave] Cave entrance added to Level2. Move/rotate '" + RootName + "' if you want it somewhere else (its front faces blue Z).");
    }

    // The cave mouth itself (cliffs, a real tunnel going into the hill, bushes/pebbles, torches),
    // built facing +Z at the root's origin. Also used for the way out in IslandOutside.
    internal static void BuildMouth(Transform rootT)
    {
        EnsureFolder(Folder);
        var root = rootT.gameObject;
        // Built facing +Z at the origin, then moved/turned into place.
        // Cliff around the mouth
        Rock("Rock01", root.transform, "Cliff Left", new Vector3(-2.7f, 0f, -0.6f), new Vector3(2.6f, 5.2f, 3.4f), 0f);
        Rock("Rock01", root.transform, "Cliff Right", new Vector3(2.7f, 0f, -0.6f), new Vector3(2.6f, 5.0f, 3.4f), 140f);
        var top = Rock("Rock02", root.transform, "Cliff Top", new Vector3(0f, 0f, -1.2f), new Vector3(8.6f, 3.6f, 5.0f), 60f);
        top.transform.position += Vector3.up * 3.0f;   // rests on the side cliffs (no gap)
        Rock("Rock02", root.transform, "Cliff Back", new Vector3(0f, 0f, -8.8f), new Vector3(9.5f, 7f, 4f), 200f);
        Rock("Rock01", root.transform, "Side Rock L", new Vector3(-4.6f, 0f, 0.4f), new Vector3(1.6f, 2.4f, 1.8f), 75f);
        Rock("Rock01", root.transform, "Side Rock R", new Vector3(4.5f, 0f, 0.6f), new Vector3(1.4f, 2.0f, 1.6f), 300f);

        BuildTunnel(root.transform);

        // Blend into the ground: bushes, pebbles and grass around the mouth
        Prop("Bush01", root.transform, new Vector3(-3.9f, 0f, 1.6f), 1.4f, 20f);
        Prop("Bush01", root.transform, new Vector3(4.1f, 0f, 1.3f), 1.2f, 160f);
        Prop("Bush01", root.transform, new Vector3(-5.2f, 0f, -0.6f), 1.6f, 260f);
        Prop("Pebbles01", root.transform, new Vector3(1.6f, 0f, 2.3f), 0.35f, 40f);
        Prop("Pebbles01", root.transform, new Vector3(-1.3f, 0f, 2.8f), 0.3f, 200f);
        Prop("Pebbles01", root.transform, new Vector3(3.2f, 0f, -0.2f), 0.35f, 110f);
        Prop("Grass01A", root.transform, new Vector3(-2.9f, 0f, 2.2f), 0.6f, 0f);
        Prop("Grass01B", root.transform, new Vector3(2.8f, 0f, 2.4f), 0.6f, 90f);
        Prop("Grass01C", root.transform, new Vector3(0.6f, 0f, 3.1f), 0.5f, 45f);
        Prop("Flowers01A", root.transform, new Vector3(-2.2f, 0f, 3.0f), 0.5f, 0f);
        Prop("Flowers01B", root.transform, new Vector3(2.0f, 0f, 3.3f), 0.5f, 0f);

        // Torches
        Torch(root.transform, new Vector3(-2.1f, 0f, 1.3f));
        Torch(root.transform, new Vector3(2.1f, 0f, 1.3f));

    }

    // Instead of a flat black sheet: rock walls + ceiling going 7 m into the hill, a dark floor,
    // and layers of darkness that get thicker the deeper you look.
    static void BuildTunnel(Transform root)
    {
        var tunnel = new GameObject("Tunnel");
        tunnel.transform.SetParent(root, false);
        Rock("Rock01", tunnel.transform, "Tunnel Wall L", new Vector3(-2.0f, 0f, -4.0f), new Vector3(1.6f, 4.4f, 6.5f), 90f);
        Rock("Rock01", tunnel.transform, "Tunnel Wall R", new Vector3(2.0f, 0f, -4.0f), new Vector3(1.6f, 4.2f, 6.5f), 270f);
        var roof = Rock("Rock02", tunnel.transform, "Tunnel Roof", new Vector3(0f, 0f, -4.2f), new Vector3(5.6f, 2.4f, 7.2f), 0f);
        roof.transform.position += Vector3.up * 3.0f;
        // the tunnel bends away at the back: a rock closes it, so there is no flat "black sheet" anywhere
        Rock("Rock02", tunnel.transform, "Tunnel Back", new Vector3(0.4f, 0f, -7.4f), new Vector3(4.6f, 4.4f, 2.2f), 35f);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
        floor.name = "Tunnel Floor";
        floor.transform.SetParent(tunnel.transform, false);
        floor.transform.localPosition = new Vector3(0f, 0.03f, -4.0f);
        floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        floor.transform.localScale = new Vector3(3.4f, 7f, 1f);
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        floor.GetComponent<Renderer>().sharedMaterial = Mat("CaveFloor", "Universal Render Pipeline/Lit", new Color(0.16f, 0.13f, 0.1f));

        // inside rock is dark and rough (sunlight doesn't reach it); the torch-coloured Cave Light lights it up
        var inside = Mat("CaveInsideRock", "Universal Render Pipeline/Lit", new Color(0.17f, 0.14f, 0.11f));
        if (inside.HasProperty("_Smoothness")) { inside.SetFloat("_Smoothness", 0.05f); EditorUtility.SetDirty(inside); }
        foreach (var r in tunnel.GetComponentsInChildren<Renderer>())
            if (r.gameObject != floor)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = inside;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            }


    }

    static void Shade(Transform parent, string name, float z, float alpha)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        q.transform.SetParent(parent, false);
        q.transform.localPosition = new Vector3(0f, 1.65f, z);
        q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        q.transform.localScale = new Vector3(3.0f, 3.3f, 1f);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.GetComponent<Renderer>().sharedMaterial = alpha >= 1f
            ? Mat("CaveDarkness", "Universal Render Pipeline/Unlit", new Color(0.02f, 0.015f, 0.01f))
            : FadeMat("CaveShade" + Mathf.RoundToInt(alpha * 100), new Color(0.02f, 0.015f, 0.01f, alpha));
    }

    static Material FadeMat(string name, Color color)
    {
        string path = $"{Folder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetFloat("_Surface", 1f);   // transparent
        m.SetFloat("_Blend", 0f);     // alpha
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ---------------------------------------------------------------- helpers
    internal static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 200f, Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point;
        var t = Terrain.activeTerrain;
        if (t) p.y = t.SampleHeight(p) + t.transform.position.y;
        return p;
    }

    internal static GameObject Rock(string prefab, Transform parent, string name, Vector3 bottom, Vector3 size, float yaw)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Holotna + prefab + ".prefab");
        GameObject go;
        if (src) go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = Mat("CaveRockFallback", "Universal Render Pipeline/Lit", new Color(0.35f, 0.32f, 0.28f));
        }
        go.name = name;
        foreach (var tr in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Fit(go, size);
        Bounds b = WorldBounds(go);
        go.transform.position += new Vector3(bottom.x - b.center.x, bottom.y - 0.35f - b.min.y, bottom.z - b.center.z);
        return go;
    }

    static void Prop(string prefab, Transform parent, Vector3 bottom, float height, float yaw)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(Holotna + prefab + ".prefab");
        if (!src) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        float h = WorldBounds(go).size.y;
        go.transform.localScale *= height / Mathf.Max(h, 0.001f);
        Bounds b = WorldBounds(go);
        go.transform.position += new Vector3(bottom.x - b.center.x, bottom.y - 0.05f - b.min.y, bottom.z - b.center.z);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
    }

    static void Torch(Transform parent, Vector3 at)
    {
        var torch = new GameObject("Torch");
        torch.transform.SetParent(parent, false);
        torch.transform.localPosition = at;

        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "Pole";
        pole.transform.SetParent(torch.transform, false);
        pole.transform.localPosition = new Vector3(0f, 0.8f, 0f);
        pole.transform.localScale = new Vector3(0.12f, 0.8f, 0.12f);
        pole.GetComponent<Renderer>().sharedMaterial = Mat("TorchWood", "Universal Render Pipeline/Lit", new Color(0.3f, 0.18f, 0.09f));

        var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flame.name = "Flame";
        flame.transform.SetParent(torch.transform, false);
        flame.transform.localPosition = new Vector3(0f, 1.72f, 0f);
        flame.transform.localScale = new Vector3(0.26f, 0.38f, 0.26f);
        Object.DestroyImmediate(flame.GetComponent<Collider>());
        flame.GetComponent<Renderer>().sharedMaterial = Mat("TorchFlame", "Universal Render Pipeline/Unlit", new Color(1f, 0.62f, 0.18f));

        var lightGO = new GameObject("Fire Light");
        lightGO.transform.SetParent(torch.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, 1.9f, 0.2f);
        var l = lightGO.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.6f, 0.25f);
        l.range = 7f;
        l.intensity = 3f;
        lightGO.AddComponent<TorchFlicker>();
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void Fit(GameObject go, Vector3 target)
    {
        Vector3 s = WorldBounds(go).size;
        Vector3 k = go.transform.localScale;
        go.transform.localScale = new Vector3(
            k.x * target.x / Mathf.Max(s.x, 0.001f),
            k.y * target.y / Mathf.Max(s.y, 0.001f),
            k.z * target.z / Mathf.Max(s.z, 0.001f));
    }

    internal static Material Mat(string name, string shader, Color color)
    {
        string path = $"{Folder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        var sh = Shader.Find(shader) ?? Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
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
