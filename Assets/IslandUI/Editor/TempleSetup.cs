using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Place Temple (Island Outside)
// Takes the temple model you put in Assets/Temple, places it in IslandOutside where the Scene view is looking,
// sits it on the ground, gives it colliders, and makes the compass lead to it.
// Run again to swap/rebuild it in the same place.
public static class TempleSetup
{
    const string OutsidePath = "Assets/Scenes/IslandOutside.unity";
    const string TempleFolder = "Assets/Temple";
    const string RootName = "Ancient Temple";
    const float TargetWidth = 26f;   // metres across (incl. ruins and plants around it)
    const string Kit = "Assets/Cartoon Temple Building Kit/Prefabs/";

    [MenuItem("Tools/Island UI/Place Temple (Island Outside)")]
    public static void Run()
    {
        bool kit = AssetDatabase.IsValidFolder("Assets/Cartoon Temple Building Kit");
        var model = kit ? null : FindModel();
        if (!kit && !model)
        {
            EditorUtility.DisplayDialog("Temple",
                "Put the temple files (FBX/OBJ/prefab + textures) in a folder called Assets/Temple first, then run this again.", "OK");
            return;
        }
        if (EditorSceneManager.GetActiveScene().path != OutsidePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(OutsidePath, OpenSceneMode.Single);
        }

        Vector3 pos; Quaternion rot; float keepScale = -1f;
        var old = GameObject.Find(RootName);
        if (old)
        {
            pos = old.transform.position; rot = old.transform.rotation;
            var oldModel = old.transform.childCount > 0 ? old.transform.GetChild(0) : null;
            if (oldModel) keepScale = oldModel.localScale.x;
            Undo.DestroyObjectImmediate(old);
            pos = ClearSpotNear(pos);   // nudge it off any tree, then sit it on the terrain
        }
        else if (!AutoSpot(out pos, out rot))
        {
            var sv = SceneView.lastActiveSceneView;
            if (sv == null) { EditorUtility.DisplayDialog("Temple", "Open the Scene view and look at where the temple should stand.", "OK"); return; }
            pos = CaveEntranceSetup.Ground(sv.pivot);
            Vector3 toCam = sv.camera.transform.position - pos; toCam.y = 0f;
            rot = toCam.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCam.normalized) : Quaternion.identity;
        }

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Temple");
        root.transform.SetPositionAndRotation(pos, rot);

        GameObject inst;
        if (kit) inst = BuildFromKit(root.transform);
        else
        {
            inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
        }

        // sensible size
        var b = Bounds(inst);
        float width = Mathf.Max(b.size.x, b.size.z);
        if (keepScale > 0f && !kit) inst.transform.localScale = Vector3.one * keepScale;
        else if (kit || (width > 0.01f && (width < 6f || width > 60f))) inst.transform.localScale *= TargetWidth / width;

        // sit on the ground, centred on the root
        b = Bounds(inst);
        inst.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y - 0.15f, pos.z - b.center.z);
        if (kit) GroundKit(root.transform, inst.transform);

        // walls you can't walk through
        foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            if (!mf.GetComponent<Collider>() && mf.sharedMesh) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;

        // the compass leads here
        var target = root.AddComponent<CompassTarget>();
        target.label = "Ancient Temple";
        target.arriveRadius = Mathf.Max(8f, Bounds(inst).extents.magnitude * 0.8f);
        target.arriveToast = "You found the ancient temple! The three keys glow in your bag...";

        var intro = Object.FindAnyObjectByType<SceneIntroToast>(FindObjectsInactive.Include);
        if (intro) { intro.second = "Follow the compass to the ancient temple."; EditorUtility.SetDirty(intro); }

        Selection.activeGameObject = root;
        SceneView.lastActiveSceneView?.FrameSelected();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Temple] Placed '{(model ? model.name : "temple from the Cartoon Temple kit")}' in IslandOutside. Move/rotate '{RootName}' if you like (blue Z = its front).");
    }


    // ------------------------------------------------------------------ temple from the kit pieces
    // A small square temple: stone floor, a step all round, walls on three sides, pillars,
    // the big gate at the front (+Z), an altar in the middle and plants outside.
    // Everything is laid out in the kit's own units and the whole thing is scaled to TargetWidth afterwards.
    static GameObject BuildFromKit(Transform parent)
    {
        var t = new GameObject("Temple (kit)");
        t.transform.SetParent(parent, false);

        var tileP = P("Ground X Prefabs/Ground X Mix Flat Prefabs/Ground X Mix Flat 8x8");   // 16 x 0 x 16 (flat)
        var wallP = P("Wall Prefabs/Wall Tile 4x4");                                         // 32 x 32 flat panel
        var gateP = P("Doors Gates Hallways Prefabs/Gate 4");                                 // 18 x 20 x 6.4
        var pillarP = P("Round Prefabs/Round Pineapple 4");                                   // 8 x 16 x 8
        var blockP = P("Blocks Prefabs/Block 2x2x2");                                         // 4 x 4 x 4
        var ruinP = P("Decorative Prefabs/FloorBlocks Corners Walls Prefabs/Block Ruin Wall 2");
        var plantP = P("Decorative Prefabs/Vegetation Prefabs/Plant 6");

        float T = Mathf.Max(Size(tileP).x, Size(tileP).z);   // floor tile (16)
        float half = T * 1.5f;                                // 3 x 3 tiles -> 48 across
        float floorY = 0.6f;                                  // a little above the grass

        // ---- floor
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                Put(tileP, t, new Vector3(x * T, 0f, z * T), 0f, floorY);

        // ---- walls: flat panels, so each wall is two panels back to back (visible from both sides)
        Vector3 ws = Size(wallP);
        float panelW = Mathf.Max(ws.x, ws.z), panelH = ws.y;
        Vector3 ps = Size(pillarP);
        float wallH = ps.y;                                   // as high as the pillars
        float sy = wallH / panelH;
        // back, left, right: 3 panels each
        for (int side = 1; side < 4; side++)                  // 1 = right, 2 = back, 3 = left
        {
            Quaternion q = Quaternion.Euler(0, side * 90f, 0);
            float sx = (2f * half / 3f) / panelW;
            for (int i = 0; i < 3; i++)
            {
                float along = -half + (2f * half / 3f) * (i + 0.5f);
                Vector3 at = q * new Vector3(along, 0f, half);
                WallPanel(wallP, t, at, side * 90f, floorY, sx, sy, ws.x >= ws.z);
            }
        }

        // ---- front: the gate in the middle, a wall piece each side
        Vector3 gs = Size(gateP);
        float gateW = Mathf.Max(gs.x, gs.z), gateD = Mathf.Min(gs.x, gs.z);
        var gate = Put(gateP, t, new Vector3(0f, 0f, half - gateD * 0.5f), gs.x >= gs.z ? 0f : 90f, floorY);
        gate.name = "Temple Gate";
        float sideLen = half - gateW * 0.5f;
        foreach (float sgn in new[] { -1f, 1f })
            WallPanel(wallP, t, new Vector3(sgn * (gateW * 0.5f + sideLen * 0.5f), 0f, half), 0f, floorY, sideLen / panelW, sy, ws.x >= ws.z);

        // ---- pillars: the four corners and both sides of the gate
        float pr = Mathf.Max(ps.x, ps.z) * 0.5f;
        foreach (var c in new[] { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1) })
            Put(pillarP, t, new Vector3(c.x * half, 0f, c.y * half), 0f, floorY);
        Put(pillarP, t, new Vector3(-(gateW * 0.5f + pr), 0f, half), 0f, floorY);
        Put(pillarP, t, new Vector3(gateW * 0.5f + pr, 0f, half), 0f, floorY);

        // ---- altar in the middle (where the three keys go), with a warm glow
        Vector3 bs = Size(blockP);
        var altar = Put(blockP, t, new Vector3(0f, 0f, -T * 0.4f), 0f, floorY);
        altar.name = "Altar";
        Put(blockP, t, new Vector3(-bs.x, 0f, -T * 0.4f), 0f, floorY).name = "Altar Side L";
        Put(blockP, t, new Vector3(bs.x, 0f, -T * 0.4f), 0f, floorY).name = "Altar Side R";
        var lightGO = new GameObject("Altar Glow");
        lightGO.transform.SetParent(t.transform, false);
        lightGO.transform.localPosition = new Vector3(0f, floorY + bs.y * 1.6f, -T * 0.4f);
        var l = lightGO.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.82f, 0.45f);
        l.range = T * 1.2f; l.intensity = 3f;
        lightGO.AddComponent<TorchFlicker>().baseIntensity = 3f;

        // ---- ruins and plants outside, so it looks old and part of the island
        Vector3[] ruins = { new Vector3(-half - T * 0.5f, 0, half * 0.3f), new Vector3(half + T * 0.6f, 0, -half * 0.5f), new Vector3(half * 0.4f, 0, -half - T * 0.5f) };
        float[] ruinYaw = { 80f, 250f, 10f };
        for (int i = 0; i < ruins.Length; i++) Put(ruinP, t, ruins[i], ruinYaw[i], 0f);
        Vector3[] plants = { new Vector3(-half - T * 0.25f, 0, half + T * 0.3f), new Vector3(half + T * 0.3f, 0, half + T * 0.25f),
                             new Vector3(half + T * 0.3f, 0, -half - T * 0.25f), new Vector3(-half - T * 0.3f, 0, -half - T * 0.3f),
                             new Vector3(-gateW * 0.5f - T * 0.15f, 0, half + T * 0.45f), new Vector3(gateW * 0.5f + T * 0.15f, 0, half + T * 0.45f) };
        foreach (var pl in plants) Put(plantP, t, pl, Random.Range(0f, 360f), 0f);

        return t;
    }

    // a flat wall panel centred on 'at', facing along yaw; doubled so it shows from inside and outside
    static void WallPanel(GameObject prefab, GameObject parent, Vector3 at, float yaw, float y, float sx, float sy, bool alongX)
    {
        float baseYaw = alongX ? yaw : yaw + 90f;
        foreach (float flip in new[] { 0f, 180f })
        {
            var g = Put(prefab, parent, at, baseYaw + flip, y);
            g.name = "Wall Panel";
            var s = g.transform.localScale;
            g.transform.localScale = new Vector3(s.x * sx, s.y * sy, s.z * sx);
            // re-sit after scaling
            var b = Bounds(g);
            Vector3 off = parent.transform.InverseTransformVector(new Vector3(b.center.x, b.min.y, b.center.z) - parent.transform.position);
            g.transform.localPosition += new Vector3(at.x, y, at.z) - off;
        }
    }

    static GameObject P(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(Kit + path + ".prefab");

    static Vector3 Size(GameObject prefab)
    {
        if (!prefab) return Vector3.one;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        g.transform.position = Vector3.zero; g.transform.rotation = Quaternion.identity;
        var s = Bounds(g).size;
        Object.DestroyImmediate(g);
        Debug.Log($"[Temple] piece {prefab.name}: {s.x:0.00} x {s.y:0.00} x {s.z:0.00}");
        return s;
    }

    // places a piece with its bounds centred on (x,z) and its bottom at y
    static GameObject Put(GameObject prefab, GameObject parent, Vector3 at, float yaw, float y)
    {
        if (!prefab) return new GameObject("(missing piece)");
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
        g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        g.transform.localPosition = Vector3.zero;
        var b = Bounds(g);
        Vector3 offset = parent.transform.InverseTransformVector(new Vector3(b.center.x, b.min.y, b.center.z) - parent.transform.position);
        g.transform.localPosition = new Vector3(at.x, y, at.z) - offset;
        return g;
    }


    // Finds a flat, open, dry spot 35-110 m from the cave she comes out of, with no trees or rocks,
    // and turns the temple's gate (+Z) towards the cave so she walks straight up to it.
    static bool AutoSpot(out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        var mouth = GameObject.Find("Cave Mouth (way out)");
        var fpc = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
        Vector3 from = mouth ? mouth.transform.position : fpc ? fpc.transform.position : Vector3.zero;
        if (Terrain.activeTerrains.Length == 0) return false;

        float waterY = float.MinValue;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            string n = r.name.ToLower();
            if (n.Contains("water") || n.Contains("lake")) waterY = Mathf.Max(waterY, r.bounds.max.y);
        }

        // everything big that isn't the ground: rocks, cliffs, trees, buildings (many have no colliders)
        var blockers = new System.Collections.Generic.List<Bounds>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer || r.GetComponentInParent<Terrain>()) continue;
            string n = r.name.ToLower();
            if (n.Contains("water") || n.Contains("lake") || n.Contains("sky")) continue;
            if (r.GetComponentInParent<Canvas>()) continue;
            var b = r.bounds;
            if (Mathf.Max(b.size.x, b.size.z) < 1.5f && b.size.y < 2f) continue;   // grass, flowers, pebbles
            if (Mathf.Max(b.size.x, b.size.z) > 60f) continue;                      // mountains / backdrops (the ground there is still checked by the raycasts)
            blockers.Add(b);
        }

        float best = float.MaxValue; Vector3 bestPos = Vector3.zero;
        const float R = 12f;   // half footprint incl. steps & plants
        for (float d = 35f; d <= 110f; d += 5f)
            for (float a = 0f; a < 360f; a += 10f)
            {
                Vector3 c = from + Quaternion.Euler(0, a, 0) * Vector3.forward * d;
                float min = float.MaxValue, max = float.MinValue; bool ok = true;
                for (int i = -2; i <= 2 && ok; i++)
                    for (int j = -2; j <= 2 && ok; j++)
                    {
                        Vector3 p = c + new Vector3(i * R / 2f, 0, j * R / 2f);
                        if (!Physics.Raycast(p + Vector3.up * 300f, Vector3.down, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore)) { ok = false; break; }
                        if (!(hit.collider is TerrainCollider)) { ok = false; break; }   // rocks, buildings...
                        if (hit.point.y < waterY + 0.6f) { ok = false; break; }         // lake / sea
                        min = Mathf.Min(min, hit.point.y); max = Mathf.Max(max, hit.point.y);
                    }
                if (!ok) continue;
                if (Mathf.Abs(min - from.y) > 8f) continue;   // same level as the cave: no climbing up mountains
                var box = new Bounds(new Vector3(c.x, (min + max) * 0.5f + 3f, c.z), new Vector3(R * 2f, (max - min) + 8f, R * 2f));
                foreach (var bl in blockers) if (bl.Intersects(box)) { ok = false; break; }
                if (!ok) continue;
                int trees = TreesNear(c, R + 2f);
                float score = (max - min) * 4f + trees * 3f + Mathf.Abs(d - 60f) * 0.05f;
                if (score < best) { best = score; bestPos = new Vector3(c.x, min, c.z); }
            }
        if (best == float.MaxValue) { Debug.LogWarning("[Temple] No flat open spot found automatically; using the Scene view instead."); return false; }

        pos = bestPos;
        Vector3 toCave = from - pos; toCave.y = 0f;
        rot = toCave.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCave.normalized) : Quaternion.identity;
        Debug.Log($"[Temple] Picked a flat open spot {Vector3.Distance(from, pos):0} m from the cave (score {best:0.0}).");
        return true;
    }


    // Walls half-size in metres (temple only, without the plants/ruins around it).
    const float Footprint = 11f;

    // Looks around 'p' (up to 20 m away) for the nearest spot with no terrain trees inside the temple,
    // then puts it at the LOWEST terrain height under it, so no corner ever floats.
    static Vector3 ClearSpotNear(Vector3 p)
    {
        // trees placed as objects (not painted on the terrain) count too
        var treeObjs = new System.Collections.Generic.List<Vector3>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.name.ToLower().Contains("tree") && !r.GetComponentInParent<CompassTarget>()) treeObjs.Add(r.bounds.center);

        // pick the FLATTEST tree-free spot within 25 m (closer spots win ties)
        Vector3 best = p; bool found = false; float bestScore = float.MaxValue; float bestLow = p.y;
        for (float r = 0f; r <= 25f; r += 2.5f)
            for (float a = 0f; a < 360f; a += (r == 0f ? 360f : 15f))
            {
                Vector3 c = p + Quaternion.Euler(0, a, 0) * Vector3.forward * r;
                bool objTree = false;
                foreach (var tp in treeObjs)
                    if (new Vector2(tp.x - c.x, tp.z - c.z).sqrMagnitude < (Footprint + 1f) * (Footprint + 1f)) { objTree = true; break; }
                if (objTree || TreesNear(c, Footprint + 1f) > 0) continue;
                float lo = float.MaxValue, hi = float.MinValue; bool ok = true;
                for (int i = -2; i <= 2 && ok; i++)
                    for (int j = -2; j <= 2; j++)
                    {
                        float h = TerrainHeight(c + new Vector3(i * Footprint / 2f, 0, j * Footprint / 2f));
                        if (float.IsNaN(h)) { ok = false; break; }
                        lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
                    }
                if (!ok) continue;
                float score = (hi - lo) + r * 0.04f;
                if (score < bestScore) { bestScore = score; best = c; bestLow = lo; found = true; }
            }
        if (!found) Debug.LogWarning("[Temple] Couldn't find a tree-free spot nearby; left it where it was.");
        else Debug.Log($"[Temple] Spot: {Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(best.x, 0, best.z)):0} m from where it was, ground slope {bestScore:0.0} m.");
        // sit on the low side, raised by a third of the slope so the high side isn't buried
        if (found) best.y = bestLow + Mathf.Max(0f, bestScore) * 0.35f;
        return best;
    }

    static float TerrainHeight(Vector3 p)
    {
        foreach (var t in Terrain.activeTerrains)
        {
            Vector3 o = t.transform.position, sz = t.terrainData.size;
            if (p.x >= o.x && p.x <= o.x + sz.x && p.z >= o.z && p.z <= o.z + sz.z)
                return t.SampleHeight(p) + o.y;
        }
        return float.NaN;
    }

    static int TreesNear(Vector3 c, float radius)
    {
        int n = 0;
        foreach (var t in Terrain.activeTerrains)
        {
            var td = t.terrainData; Vector3 o = t.transform.position;
            foreach (var tree in td.treeInstances)
            {
                Vector3 w = o + Vector3.Scale(tree.position, td.size);
                if (new Vector2(w.x - c.x, w.z - c.z).sqrMagnitude < radius * radius) n++;
            }
        }
        return n;
    }

    static GameObject FindModel()
    {
        if (!AssetDatabase.IsValidFolder(TempleFolder)) return null;
        GameObject Pick(string filter)
        {
            var paths = AssetDatabase.FindAssets(filter, new[] { TempleFolder })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            var best = paths.OrderByDescending(p => System.IO.Path.GetFileName(p).ToLower().Contains("temple"))
                            .ThenByDescending(p => new System.IO.FileInfo(p).Exists ? new System.IO.FileInfo(p).Length : 0)
                            .FirstOrDefault();
            return best != null ? AssetDatabase.LoadAssetAtPath<GameObject>(best) : null;
        }
        return Pick("t:Prefab") ?? Pick("t:Model");
    }

    static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ------------------------------------------------------------------ sit the kit temple on uneven ground
    // The floor goes just above the highest bit of terrain under it (so no grass/hill pokes through),
    // a stone foundation fills the gap down to the lowest bit, terrain grass under the floor is cleared,
    // and the ruins/plants outside are put back on the ground one by one.
    const float KitHalf = 24f, KitFloorY = 0.6f;
    static void GroundKit(Transform root, Transform inst)
    {
        float s = inst.lossyScale.x;
        float hi = float.NegativeInfinity, lo = float.PositiveInfinity;
        for (int i = 0; i <= 8; i++)
            for (int j = 0; j <= 8; j++)
            {
                Vector3 w = inst.TransformPoint(new Vector3(-KitHalf + KitHalf * 2f * i / 8f, 0f, -KitHalf + KitHalf * 2f * j / 8f));
                float h = TerrainHeight(w);
                if (float.IsNaN(h)) continue;
                hi = Mathf.Max(hi, h); lo = Mathf.Min(lo, h);
            }
        if (float.IsInfinity(hi)) return;

        float floorWorld = inst.TransformPoint(new Vector3(0f, KitFloorY, 0f)).y;
        inst.position += Vector3.up * (hi + 0.12f - floorWorld);
        floorWorld = hi + 0.12f;

        // foundation
        var found = GameObject.CreatePrimitive(PrimitiveType.Cube);
        found.name = "Temple Foundation";
        found.transform.SetParent(root, false);
        float bottom = lo - 0.5f, top = floorWorld - 0.03f;
        Vector3 c = inst.TransformPoint(Vector3.zero); c.y = (top + bottom) * 0.5f;
        found.transform.SetPositionAndRotation(c, inst.rotation);
        float width = KitHalf * 2f * s + 0.5f;
        found.transform.localScale = new Vector3(width, top - bottom, width);
        found.GetComponent<Renderer>().sharedMaterial = FoundationMat();

        // ruins and plants outside: back on the grass
        foreach (Transform ch in inst.GetComponentsInChildren<Transform>(true))
        {
            if (ch.parent != inst) continue;
            string n = ch.name;
            if (n.Contains("Ruin") || n.Contains("Plant"))
            {
                float h = TerrainHeight(ch.position);
                if (!float.IsNaN(h)) ch.position = new Vector3(ch.position.x, h - 0.05f, ch.position.z);
            }
        }

        // terrain grass under the floor
        foreach (var terr in Terrain.activeTerrains)
        {
            var td = terr.terrainData;
            int res = td.detailResolution;
            if (res <= 0 || td.detailPrototypes.Length == 0) continue;
            Undo.RegisterCompleteObjectUndo(td, "Temple grass");
            Vector3 tp = terr.transform.position, size = td.size;
            float r = KitHalf * s * 1.5f + 1f;
            Vector3 mid = inst.position;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((mid.x - r - tp.x) / size.x * res), 0, res - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((mid.x + r - tp.x) / size.x * res), 0, res - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((mid.z - r - tp.z) / size.z * res), 0, res - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((mid.z + r - tp.z) / size.z * res), 0, res - 1);
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            if (w <= 1 || h <= 1) continue;
            float lim = KitHalf + 0.6f / s;
            for (int layer = 0; layer < td.detailPrototypes.Length; layer++)
            {
                int[,] map = td.GetDetailLayer(x0, y0, w, h, layer);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Vector3 wp = tp + new Vector3((x0 + x + 0.5f) / res * size.x, 0f, (y0 + y + 0.5f) / res * size.z);
                        Vector3 l = inst.InverseTransformPoint(new Vector3(wp.x, inst.position.y, wp.z));
                        if (Mathf.Abs(l.x) <= lim && Mathf.Abs(l.z) <= lim) map[y, x] = 0;
                    }
                td.SetDetailLayer(x0, y0, layer, map);
            }
            EditorUtility.SetDirty(td);
        }
        Debug.Log($"[Temple] Floor set at {floorWorld:0.00} (ground under it goes {lo:0.00}..{hi:0.00}).");
    }

    static Material FoundationMat()
    {
        const string path = "Assets/Temple/Temple_Foundation.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Temple")) AssetDatabase.CreateFolder("Assets", "Temple");
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.78f, 0.62f, 0.38f));
            m.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }
}
