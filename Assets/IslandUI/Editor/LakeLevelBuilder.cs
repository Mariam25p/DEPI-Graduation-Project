using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TMPro;
using static MainMenuBuilder;

// Tools > Island UI > Build Lake Level (Level 2)
// Run it in a copy of the Holotna Demo scene. It carves a lake into the terrain in front of the camera,
// then adds: water, an island with the Lake Gem, three puzzle stones, stepping stones that rise when
// the puzzle is solved, a clue note, a broken bridge, a first-person player, water reset and the HUD.
public static class LakeLevelBuilder
{
    const string Folder = "Assets/Levels/Level2";
    const string Holotna = "Assets/Holotna/Mountain/Prefabs/";
    const string Gems = "Assets/PolyKebap/Stylized Gem Pack/Prefabs/";
    const string WaterSample = "Assets/Houidisoft technology/Simple water/Resources/water material sample.mat";

    const float LakeRadius = 18f;
    const float IslandRadius = 3.5f;
    const float LakeDistance = 14f;   // camera -> lake rim

    static Terrain[] terrains;

    [MenuItem("Tools/Island UI/Build Lake Level (Level 2)")]
    public static void Build()
    {
        if (!TmpReady())
        {
            EditorUtility.DisplayDialog("TextMeshPro", "Import TMP Essentials first:\nWindow > TextMeshPro > Import TMP Essential Resources", "OK");
            return;
        }
        if (GameObject.Find("Lake Level") != null)
        {
            EditorUtility.DisplayDialog("Lake Level", "This scene already has a 'Lake Level'. Delete it first if you want to rebuild.", "OK");
            return;
        }

        terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        if (terrains.Length == 0)
        {
            EditorUtility.DisplayDialog("Lake Level", "No Terrain found. Open a copy of the Holotna Demo scene first.", "OK");
            return;
        }
        var cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            EditorUtility.DisplayDialog("Lake Level", "No Camera found in the scene.", "OK");
            return;
        }

        InitSprites();
        EnsureFolder(Folder);

        // ---------- layout ----------
        Vector3 dir = cam.transform.forward; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        dir.Normalize();

        Vector3 start = cam.transform.position;
        start.y = GroundY(start);
        Vector3 center = start + dir * (LakeDistance + LakeRadius);
        center.y = GroundY(center);
        Vector3 toShore = -dir;
        Vector3 side = Vector3.Cross(Vector3.up, toShore).normalized;

        // ---------- terrain ----------
        CloneTerrainData(center, LakeRadius * 1.3f);
        ClearArea(center, LakeRadius * 1.15f);
        float waterY = RimMinHeight(center, LakeRadius) - 0.5f;
        Carve(center, waterY);

        var root = new GameObject("Lake Level");
        Undo.RegisterCreatedObjectUndo(root, "Build Lake Level");

        BuildWater(root.transform, center, waterY);
        BuildIsland(root.transform, center, waterY);

        FindPath(center, toShore, waterY, out float dIsland, out float dShore);
        var rising = BuildSteppingStones(root.transform, center, toShore, waterY, dIsland, dShore);
        Vector3 shore = center + toShore * (dShore + 1.5f);
        shore.y = GroundY(shore);

        BuildPuzzle(root.transform, center, toShore, rising);
        BuildNote(root.transform, shore + side * 2.8f, center);
        BuildBrokenBridge(root.transform, center, toShore, side, dShore, waterY);

        if (start.y < waterY + 0.3f) start = shore;
        var player = BuildPlayer(cam, start, dir);
        BuildHazard(root.transform, waterY, player, start, dir);

        BuildHUD();
        var builtHud = Object.FindAnyObjectByType<LevelHUD>(FindObjectsInactive.Include);
        if (builtHud) { LoseConditionSetup.AddUI(builtHud); LoseConditionSetup.Wire(builtHud); }
        EnableDepthTexture();
        AddToBuildSettings();

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[Island UI] Lake level built. Water level {waterY:0.0}. Save the scene (Ctrl+S).");
    }

    // ================= terrain =================
    static Terrain TerrainAt(Vector3 p)
    {
        foreach (var t in terrains)
        {
            Vector3 pos = t.GetPosition();
            Vector3 size = t.terrainData.size;
            if (p.x >= pos.x && p.x <= pos.x + size.x && p.z >= pos.z && p.z <= pos.z + size.z) return t;
        }
        return null;
    }

    static float GroundY(Vector3 p)
    {
        var t = TerrainAt(p);
        if (t) return t.SampleHeight(p) + t.GetPosition().y;
        if (Physics.Raycast(new Vector3(p.x, 1000f, p.z), Vector3.down, out var hit, 2000f)) return hit.point.y;
        return p.y;
    }

    static bool Overlaps(Terrain t, Vector3 c, float r)
    {
        Vector3 pos = t.GetPosition();
        Vector3 size = t.terrainData.size;
        float cx = Mathf.Clamp(c.x, pos.x, pos.x + size.x);
        float cz = Mathf.Clamp(c.z, pos.z, pos.z + size.z);
        return new Vector2(c.x - cx, c.z - cz).magnitude <= r;
    }

    // Work on copies of the TerrainData so the Demo and MainMenu scenes stay untouched.
    static void CloneTerrainData(Vector3 c, float r)
    {
        foreach (var t in terrains)
        {
            if (!Overlaps(t, c, r)) continue;
            var td = t.terrainData;
            string path = AssetDatabase.GetAssetPath(td);
            if (string.IsNullOrEmpty(path) || path.StartsWith(Folder)) continue;

            string newPath = $"{Folder}/{td.name}_Level2.asset";
            if (AssetDatabase.LoadAssetAtPath<TerrainData>(newPath) == null)
                AssetDatabase.CopyAsset(path, newPath);
            var copy = AssetDatabase.LoadAssetAtPath<TerrainData>(newPath);

            Undo.RecordObject(t, "Use Level2 terrain");
            t.terrainData = copy;
            var col = t.GetComponent<TerrainCollider>();
            if (col)
            {
                Undo.RecordObject(col, "Use Level2 terrain");
                col.terrainData = copy;
            }
            EditorUtility.SetDirty(t);
        }
    }

    static void ClearArea(Vector3 c, float r)
    {
        // Scene objects (grass, rocks, trees placed as GameObjects)
        var doomed = new HashSet<GameObject>();
        foreach (var rend in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (rend.GetComponentInParent<Terrain>() || rend.GetComponentInParent<Camera>()) continue;
            Bounds b = rend.bounds;
            if (b.extents.x > 12f || b.extents.z > 12f) continue;           // keep mountains
            if (new Vector2(b.center.x - c.x, b.center.z - c.z).magnitude > r) continue;

            GameObject go = PrefabUtility.GetOutermostPrefabInstanceRoot(rend.gameObject);
            if (go != null && go.GetComponentsInChildren<Renderer>().Length > 30) go = null;
            if (go == null)
            {
                var lod = rend.GetComponentInParent<LODGroup>();
                go = lod ? lod.gameObject : rend.gameObject;
            }
            doomed.Add(go);
        }
        foreach (var go in doomed)
            if (go) Undo.DestroyObjectImmediate(go);

        // Terrain trees and grass details
        foreach (var t in terrains)
        {
            if (!Overlaps(t, c, r)) continue;
            var td = t.terrainData;
            Vector3 pos = t.GetPosition();
            Vector3 size = td.size;

            var keep = new List<TreeInstance>();
            foreach (var tree in td.treeInstances)
            {
                Vector3 w = Vector3.Scale(tree.position, size) + pos;
                if (new Vector2(w.x - c.x, w.z - c.z).magnitude > r) keep.Add(tree);
            }
            td.treeInstances = keep.ToArray();

            int res = td.detailResolution;
            for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
            {
                int[,] map = td.GetDetailLayer(0, 0, res, res, layer);
                for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float wx = pos.x + (x + 0.5f) / res * size.x;
                    float wz = pos.z + (y + 0.5f) / res * size.z;
                    if (new Vector2(wx - c.x, wz - c.z).magnitude < r) map[y, x] = 0;
                }
                td.SetDetailLayer(0, 0, layer, map);
            }
            EditorUtility.SetDirty(td);
        }
    }

    static float RimMinHeight(Vector3 c, float r)
    {
        float min = float.MaxValue;
        for (int i = 0; i < 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            min = Mathf.Min(min, GroundY(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r));
        }
        return min;
    }

    static float LakeHeight(float d, float original, float waterY)
    {
        if (d >= LakeRadius) return original;
        float bottom = waterY - 3f;

        float bank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, d / LakeRadius));
        float h = Mathf.Min(Mathf.Lerp(bottom, original, bank), original);

        float it = d / IslandRadius;
        if (it < 1.8f)
        {
            float island = Mathf.Lerp(waterY + 0.9f, bottom, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1.8f, it)));
            h = Mathf.Max(h, island);
        }
        return h;
    }

    static void Carve(Vector3 c, float waterY)
    {
        foreach (var t in terrains)
        {
            if (!Overlaps(t, c, LakeRadius)) continue;
            var td = t.terrainData;
            Vector3 pos = t.GetPosition();
            Vector3 size = td.size;
            int res = td.heightmapResolution;

            int x0 = Mathf.Clamp(Mathf.FloorToInt((c.x - LakeRadius - pos.x) / size.x * (res - 1)), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((c.x + LakeRadius - pos.x) / size.x * (res - 1)), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((c.z - LakeRadius - pos.z) / size.z * (res - 1)), 0, res - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt((c.z + LakeRadius - pos.z) / size.z * (res - 1)), 0, res - 1);
            int w = x1 - x0 + 1, h = z1 - z0 + 1;
            if (w <= 0 || h <= 0) continue;

            float[,] heights = td.GetHeights(x0, z0, w, h);
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float wx = pos.x + (x0 + i) / (float)(res - 1) * size.x;
                float wz = pos.z + (z0 + j) / (float)(res - 1) * size.z;
                float d = new Vector2(wx - c.x, wz - c.z).magnitude;
                float original = pos.y + heights[j, i] * size.y;
                float target = LakeHeight(d, original, waterY);
                heights[j, i] = Mathf.Clamp01((target - pos.y) / size.y);
            }
            td.SetHeights(x0, z0, heights);
            EditorUtility.SetDirty(td);
        }
    }

    static void FindPath(Vector3 c, Vector3 toShore, float waterY, out float dIsland, out float dShore)
    {
        dIsland = IslandRadius;
        dShore = LakeRadius * 0.9f;
        float d = 0f;
        while (d < LakeRadius && GroundY(c + toShore * d) > waterY + 0.05f) d += 0.25f;
        dIsland = d;
        while (d < LakeRadius * 1.3f && GroundY(c + toShore * d) < waterY + 0.05f) d += 0.25f;
        dShore = d;
    }

    // ================= props =================
    static GameObject Spawn(string path, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("[Island UI] Missing prefab: " + path);
            return new GameObject(System.IO.Path.GetFileNameWithoutExtension(path) + " (missing)");
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        foreach (var tr in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);   // these objects move at runtime
        return go;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void FitSize(GameObject go, Vector3 target)
    {
        Vector3 s = WorldBounds(go).size;
        Vector3 k = go.transform.localScale;
        go.transform.localScale = new Vector3(
            k.x * target.x / Mathf.Max(s.x, 0.001f),
            k.y * target.y / Mathf.Max(s.y, 0.001f),
            k.z * target.z / Mathf.Max(s.z, 0.001f));
    }

    static void FitHeight(GameObject go, float height)
    {
        float s = WorldBounds(go).size.y;
        go.transform.localScale *= height / Mathf.Max(s, 0.001f);
    }

    static void PlaceBottom(GameObject go, Vector3 p)
    {
        Bounds b = WorldBounds(go);
        go.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z);
    }

    static Material SaveMaterial(string name, Material m)
    {
        string path = $"{Folder}/{name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void BuildWater(Transform root, Vector3 c, float waterY)
    {
        string meshPath = $"{Folder}/LakeDisc.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null)
        {
            mesh = DiscMesh(LakeRadius, 72);
            AssetDatabase.CreateAsset(mesh, meshPath);
        }

        var water = new GameObject("Lake Water", typeof(MeshFilter), typeof(MeshRenderer));
        water.transform.SetParent(root, false);
        water.transform.position = new Vector3(c.x, waterY, c.z);
        water.GetComponent<MeshFilter>().sharedMesh = mesh;

        var src = AssetDatabase.LoadAssetAtPath<Material>(WaterSample);
        Material mat = src ? new Material(src) : new Material(Shader.Find("Custom/SimpleWaterURP"));
        var mr = water.GetComponent<MeshRenderer>();
        mr.sharedMaterial = SaveMaterial("LakeWater", mat);
        mr.shadowCastingMode = ShadowCastingMode.Off;
        TuneWater(mr.sharedMaterial);
    }

    // The Holotna terrain sits close to its base height, so the lake is shallow.
    // These values make shallow water still read as a clear blue-green lake.
    static void TuneWater(Material m)
    {
        if (m == null) return;
        void F(string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }
        void C(string p, Color v) { if (m.HasProperty(p)) m.SetColor(p, v); }
        F("_WaterDepth", 0.6f);
        F("_FoamDistance", 0.06f);
        F("_WaveStrength", 0.05f);
        F("_NormalStrength", 0.4f);
        F("_ReflectionStrength", 0.45f);
        C("_ShallowColor", new Color(0.20f, 0.62f, 0.66f, 0.70f));
        C("_DeepColor", new Color(0.04f, 0.27f, 0.42f, 0.95f));
        C("_FoamColor", new Color(1f, 1f, 1f, 0.6f));
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Island UI/Retune Lake Water")]
    static void RetuneLakeWater() => TuneWater(AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/LakeWater.mat"));

    static Mesh DiscMesh(float radius, int segments)
    {
        var verts = new Vector3[segments + 1];
        var uvs = new Vector2[segments + 1];
        var tris = new int[segments * 3];
        verts[0] = Vector3.zero;
        uvs[0] = Vector2.zero;
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            verts[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            uvs[i + 1] = new Vector2(verts[i + 1].x, verts[i + 1].z) / 4f;
            tris[i * 3] = 0;
            tris[i * 3 + 1] = (i + 1) % segments + 1;
            tris[i * 3 + 2] = i + 1;
        }
        var m = new Mesh { name = "LakeDisc", vertices = verts, uv = uvs, triangles = tris };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static void BuildIsland(Transform root, Vector3 c, float waterY)
    {
        var island = new GameObject("Island");
        island.transform.SetParent(root, false);
        float top = GroundY(c);

        var pedestal = Spawn(Holotna + "Rock02.prefab", island.transform);
        pedestal.name = "Gem Pedestal";
        FitSize(pedestal, new Vector3(1.2f, 1.0f, 1.2f));
        PlaceBottom(pedestal, new Vector3(c.x, top - 0.25f, c.z));
        float pedestalTop = WorldBounds(pedestal).max.y;

        var gem = Spawn(Gems + "Gemstone_Emerald.prefab", island.transform);
        gem.name = "Lake Gem";
        FitHeight(gem, 0.7f);
        PlaceBottom(gem, new Vector3(c.x, pedestalTop + 0.45f, c.z));
        foreach (var l in gem.GetComponentsInChildren<Light>(true))
        {
            l.enabled = true;
            l.range = 7f;
            l.intensity = Mathf.Max(l.intensity, 3f);
        }
        var trigger = gem.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.9f / Mathf.Max(gem.transform.lossyScale.x, 0.001f);
        var pickup = gem.AddComponent<GemPickup>();
        pickup.prompt = "Take the Lake Gem";
        pickup.gemId = "lake";
        pickup.gemName = "Lake Gem";

        for (int i = 0; i < 5; i++)
        {
            float a = i / 5f * Mathf.PI * 2f + 0.4f;
            Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.9f;
            var f = Spawn(Holotna + (i % 2 == 0 ? "Flowers01A.prefab" : "Flowers01B.prefab"), island.transform);
            PlaceBottom(f, new Vector3(p.x, GroundY(p) - 0.05f, p.z));
        }
    }

    static RisingStones BuildSteppingStones(Transform root, Vector3 c, Vector3 toShore, float waterY, float dIsland, float dShore)
    {
        var group = new GameObject("Stepping Stones");
        group.transform.SetParent(root, false);

        float from = Mathf.Max(dIsland - 0.4f, 0f);
        float to = dShore + 0.4f;
        int count = Mathf.Max(2, Mathf.CeilToInt((to - from) / 1.9f));
        float step = (to - from) / count;

        var list = new List<Transform>();
        for (int i = 0; i < count; i++)
        {
            float d = from + step * (i + 0.5f);
            Vector3 p = c + toShore * d;
            var stone = Spawn(Holotna + "Rock02.prefab", group.transform);
            stone.name = $"Stone {i + 1}";
            stone.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            FitSize(stone, new Vector3(1.8f, 1.2f, 1.8f));
            PlaceBottom(stone, new Vector3(p.x, waterY + 0.25f - 1.2f, p.z));

            // Flat box collider on top so walking feels smooth.
            foreach (var mc in stone.GetComponentsInChildren<MeshCollider>()) Object.DestroyImmediate(mc);
            Bounds b = WorldBounds(stone);
            var box = stone.AddComponent<BoxCollider>();
            box.center = stone.transform.InverseTransformPoint(b.center);
            Vector3 ls = stone.transform.lossyScale;
            box.size = new Vector3(1.6f / ls.x, b.size.y / ls.y, 1.6f / ls.z);

            list.Add(stone.transform);
        }

        var rising = group.AddComponent<RisingStones>();
        rising.stones = list.ToArray();
        return rising;
    }

    static void BuildPuzzle(Transform root, Vector3 c, Vector3 toShore, RisingStones rising)
    {
        var group = new GameObject("Puzzle Stones");
        group.transform.SetParent(root, false);
        var puzzle = group.AddComponent<SequencePuzzle>();

        // Order in the note: purple, blue, red. Placed out of order around the lake.
        var purple = PuzzleStoneAt(group.transform, puzzle, c, toShore, 62f, "Purple", "Gemstone_Amethyst.prefab");
        var blue   = PuzzleStoneAt(group.transform, puzzle, c, toShore, -60f, "Blue", "Gemstone_Sapphire.prefab");
        var red    = PuzzleStoneAt(group.transform, puzzle, c, toShore, -115f, "Red", "Gemstone_Ruby.prefab");
        puzzle.order = new[] { purple, blue, red };

        UnityEventTools.AddPersistentListener(puzzle.onSolved, rising.Rise);
    }

    static PuzzleStone PuzzleStoneAt(Transform parent, SequencePuzzle puzzle, Vector3 c, Vector3 toShore,
                                     float angle, string color, string gemPrefab)
    {
        Vector3 dir = Quaternion.Euler(0f, angle, 0f) * toShore;
        Vector3 p = c + dir * (LakeRadius * 1.12f);
        p.y = GroundY(p);

        var holder = new GameObject($"Puzzle Stone ({color})");
        holder.transform.SetParent(parent, false);
        holder.transform.position = p;

        var rock = Spawn(Holotna + "Rock01.prefab", holder.transform);
        rock.name = "Stone";
        FitSize(rock, new Vector3(1.3f, 2.6f, 1.3f));
        PlaceBottom(rock, p - Vector3.up * 0.3f);
        float top = WorldBounds(rock).max.y;

        var gem = Spawn(Gems + gemPrefab, holder.transform);
        gem.name = color + " Gem";
        FitHeight(gem, 0.5f);
        PlaceBottom(gem, new Vector3(p.x, top + 0.1f, p.z));

        Light glow = gem.GetComponentInChildren<Light>(true);
        if (glow)
        {
            glow.range = 5f;
            glow.intensity = Mathf.Max(glow.intensity, 3f);
        }

        var stone = holder.AddComponent<PuzzleStone>();
        stone.puzzle = puzzle;
        stone.glow = glow;
        stone.gem = gem.transform;
        stone.prompt = $"Touch the {color.ToLower()} stone";
        return stone;
    }

    static void BuildNote(Transform root, Vector3 pos, Vector3 lakeCenter)
    {
        pos.y = GroundY(pos);
        var note = new GameObject("Explorer's Note");
        note.transform.SetParent(root, false);
        note.transform.position = pos;

        var table = Spawn(Holotna + "Rock02.prefab", note.transform);
        table.name = "Rock";
        FitSize(table, new Vector3(0.9f, 0.7f, 0.9f));
        PlaceBottom(table, pos - Vector3.up * 0.1f);
        float top = WorldBounds(table).max.y;

        var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
        paper.name = "Paper";
        paper.transform.SetParent(note.transform, false);
        paper.transform.localScale = new Vector3(0.42f, 0.02f, 0.3f);
        paper.transform.position = new Vector3(pos.x, top + 0.01f, pos.z);
        paper.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
        Object.DestroyImmediate(paper.GetComponent<Collider>());
        var paperMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        paperMat.SetColor("_BaseColor", new Color(0.93f, 0.86f, 0.68f));
        paper.GetComponent<MeshRenderer>().sharedMaterial = SaveMaterial("Paper", paperMat);

        var trigger = note.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, top - pos.y, 0f);
        trigger.radius = 0.6f;

        var n = note.AddComponent<NoteInteractable>();
        n.prompt = "Read the note";
        n.title = "Explorer's Note";
        n.body =
            "The gem sleeps on the island in the middle of the lake.\n\n" +
            "The old stones still remember the way:\n" +
            "first the <color=#7B3FA0><b>PURPLE</b></color> that wakes the water,\n" +
            "then the <color=#1F5FA8><b>BLUE</b></color> that calls it,\n" +
            "and last the <color=#A82828><b>RED</b></color> that opens the path.\n\n" +
            "Touch them in that order... and walk on the water.";
    }

    static void BuildBrokenBridge(Transform root, Vector3 c, Vector3 toShore, Vector3 side, float dShore, float waterY)
    {
        var bridge = Spawn(Holotna + "Bridge01.prefab", root);
        bridge.name = "Broken Bridge";
        Vector3 toIsland = -toShore;

        Bounds b = WorldBounds(bridge);
        bool alongX = b.size.x > b.size.z;
        bridge.transform.rotation = Quaternion.LookRotation(toIsland) * (alongX ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.identity);
        float length = Mathf.Max(b.size.x, b.size.z);
        bridge.transform.localScale *= 7f / Mathf.Max(length, 0.001f);

        Vector3 p = c + toShore * (dShore - 1.5f) - side * 3.2f;
        PlaceBottom(bridge, new Vector3(p.x, waterY - 0.35f, p.z));
    }

    internal static FirstPersonController BuildPlayer(Camera cam, Vector3 start, Vector3 dir)
    {
        var player = new GameObject("Player");
        Undo.RegisterCreatedObjectUndo(player, "Player");
        player.transform.SetPositionAndRotation(start + Vector3.up * 0.05f, Quaternion.LookRotation(dir));

        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.45f;
        cc.slopeLimit = 50f;

        var pivot = new GameObject("Camera Pivot");
        pivot.transform.SetParent(player.transform, false);
        pivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);

        Undo.SetTransformParent(cam.transform, pivot.transform, "Player camera");
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        cam.nearClipPlane = 0.05f;
        var orbit = cam.GetComponent<MenuCameraOrbit>();
        if (orbit) Object.DestroyImmediate(orbit);
        if (!cam.GetComponent<Interactor>()) cam.gameObject.AddComponent<Interactor>();

        var fpc = player.AddComponent<FirstPersonController>();
        fpc.cameraPivot = pivot.transform;
        return fpc;
    }

    static void BuildHazard(Transform root, float waterY, FirstPersonController player, Vector3 start, Vector3 dir)
    {
        var respawn = new GameObject("Respawn Point");
        respawn.transform.SetParent(root, false);
        respawn.transform.SetPositionAndRotation(start + Vector3.up * 0.1f, Quaternion.LookRotation(dir));

        var hazard = root.gameObject.AddComponent<WaterHazard>();
        hazard.waterLevel = waterY;
        hazard.player = player;
        hazard.respawnPoint = respawn.transform;
    }

    // ================= HUD =================
    static readonly Color Parchment = new Color(0.93f, 0.86f, 0.68f, 0.98f);
    static readonly Color Ink = new Color(0.30f, 0.18f, 0.08f, 1f);
    static readonly Color DarkGlass = new Color(0.10f, 0.07f, 0.04f, 0.75f);

    internal static void BuildHUD()
    {
        EnsureEventSystem();

        var canvasGO = new GameObject("Level HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGO, "Level HUD");
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var hud = canvasGO.AddComponent<LevelHUD>();
        Transform t = canvasGO.transform;

        // Crosshair
        var cross = Img("Crosshair", t, new Color(Cream.r, Cream.g, Cream.b, 0.85f), knob);
        cross.raycastTarget = false;
        Place(cross.gameObject, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        hud.crosshair = cross.gameObject;

        // Prompt (bottom center)
        var prompt = Img("Prompt", t, new Color(0f, 0f, 0f, 0.55f), rounded);
        prompt.raycastTarget = false;
        Place(prompt.gameObject, new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(620, 66));
        var promptText = Txt("Text", prompt.transform, "[E]  Interact", 32, Cream, TextAlignmentOptions.Center);
        Stretch(promptText.rectTransform);
        hud.promptRoot = prompt.gameObject;
        hud.promptText = promptText;

        // Toast (top center)
        var toast = Img("Toast", t, DarkGlass, rounded);
        toast.raycastTarget = false;
        Place(toast.gameObject, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(1100, 84));
        var toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        var toastText = Txt("Text", toast.transform, "", 36, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        Stretch(toastText.rectTransform);
        hud.toastGroup = toastGroup;
        hud.toastText = toastText;

        // Note (parchment)
        var note = PanelGroup("Note Panel", t, Parchment, background);
        Place(note.gameObject, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920, 680));
        var noteOutline = note.gameObject.AddComponent<Outline>();
        noteOutline.effectColor = new Color(Ink.r, Ink.g, Ink.b, 0.8f);
        noteOutline.effectDistance = new Vector2(3, -3);
        var noteTitle = Txt("Title", note.transform, "Explorer's Note", 54, Ink, TextAlignmentOptions.Center, FontStyles.Bold);
        Place(noteTitle.gameObject, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(840, 80));
        var noteBody = Txt("Body", note.transform, "", 32, Ink, TextAlignmentOptions.TopLeft);
        noteBody.lineSpacing = 8;
        Place(noteBody.gameObject, new Vector2(0.5f, 1), new Vector2(0, -340), new Vector2(800, 430));
        var closeNote = MakeButton("Close  (E)", note.transform, new Vector2(300, 70), hud.CloseNote, out _);
        Place(closeNote.gameObject, new Vector2(0.5f, 0), new Vector2(0, 60), new Vector2(300, 70));
        hud.notePanel = note;
        hud.noteTitle = noteTitle;
        hud.noteBody = noteBody;

        // Pause
        var pause = Window("Pause Panel", t, new Vector2(640, 480), "Paused");
        var resume = MakeButton("Resume", pause.transform, new Vector2(380, 80), hud.Resume, out _);
        Place(resume.gameObject, new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(380, 80));
        var menu1 = MakeButton("Main Menu", pause.transform, new Vector2(380, 80), hud.GoToMainMenu, out _);
        Place(menu1.gameObject, new Vector2(0.5f, 1), new Vector2(0, -315), new Vector2(380, 80));
        hud.pausePanel = pause;

        // Level complete
        var done = Window("Complete Panel", t, new Vector2(880, 520), "Lake Gem Found!");
        var doneBody = Txt("Body", done.transform, "Well done, explorer!", 40, Cream, TextAlignmentOptions.Center);
        Place(doneBody.gameObject, new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(800, 80));
        var keep = MakeButton("Keep Exploring", done.transform, new Vector2(340, 80), hud.KeepExploring, out _);
        Place(keep.gameObject, new Vector2(0.5f, 0), new Vector2(-190, 90), new Vector2(340, 80));
        var menu2 = MakeButton("Main Menu", done.transform, new Vector2(340, 80), hud.GoToMainMenu, out _);
        Place(menu2.gameObject, new Vector2(0.5f, 0), new Vector2(190, 90), new Vector2(340, 80));
        hud.completePanel = done;
        hud.completeTitle = done.transform.Find("Title").GetComponent<TMP_Text>();
        hud.completeBody = doneBody;

        note.gameObject.SetActive(false);
        pause.gameObject.SetActive(false);
        done.gameObject.SetActive(false);
        prompt.gameObject.SetActive(false);
        toastGroup.alpha = 0f;
        EditorUtility.SetDirty(hud);
    }

    // ================= project settings =================
    static void EnableDepthTexture()
    {
        var assets = new HashSet<UniversalRenderPipelineAsset>();
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset d) assets.Add(d);
        for (int i = 0; i < QualitySettings.names.Length; i++)
            if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset q) assets.Add(q);

        foreach (var a in assets)
        {
            if (a.supportsCameraDepthTexture) continue;
            a.supportsCameraDepthTexture = true;
            EditorUtility.SetDirty(a);
        }
        AssetDatabase.SaveAssets();
    }

    static void AddToBuildSettings()
    {
        string path = EditorSceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogWarning("[Island UI] Save the scene, then add it to Build Profiles > Scene List.");
            return;
        }
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        list.RemoveAll(s => s.path == path);
        int menu = list.FindIndex(s => s.path.EndsWith("/MainMenu.unity"));
        list.Insert(menu >= 0 ? menu + 1 : 0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
