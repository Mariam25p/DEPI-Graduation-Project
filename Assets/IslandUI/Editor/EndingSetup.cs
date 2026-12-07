using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using UnityEngine;

// Tools > Island UI > Add Temple Ending (Island Outside)
// Puts three keyholes on the front of the temple altar, a treasure chest hidden under the floor in front
// of it and the ending screen (credits). Run again at any time to rebuild it in the same place.
public static class EndingSetup
{
    const string OutsidePath = "Assets/Scenes/IslandOutside.unity";
    const string MatFolder = "Assets/IslandUI/Ending";
    const string RootName = "Temple Ending";

    [MenuItem("Tools/Island UI/Add Temple Ending (Island Outside)")]
    public static void Run()
    {
        if (EditorSceneManager.GetActiveScene().path != OutsidePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(OutsidePath, OpenSceneMode.Single);
        }
        var temple = GameObject.Find("Ancient Temple");
        if (!temple) { EditorUtility.DisplayDialog("Ending", "Place the temple first (Tools > Island UI > Place Temple).", "OK"); return; }
        Transform altar = FindDeep(temple.transform, "Altar");
        if (!altar) { EditorUtility.DisplayDialog("Ending", "No 'Altar' inside the temple. Rebuild the temple first.", "OK"); return; }

        // remove an older build (keep the team's edited credits if there were any)
        EndingScreen.Credit[] oldCredits = null;
        var old = FindDeep(temple.transform, RootName);
        if (old)
        {
            var oldEnd = old.GetComponent<EndingScreen>();
            if (oldEnd) oldCredits = oldEnd.credits;
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        Transform fwdRef = altar.parent ? altar.parent : temple.transform;   // the kit root: +Z = the gate
        Vector3 fwd = fwdRef.forward, right = fwdRef.right;

        // ---- materials
        var gold = Mat("Ending_Gold", new Color(1f, 0.78f, 0.28f), 0.85f, 0.75f, new Color(0.35f, 0.24f, 0.04f));
        var wood = Mat("Ending_Wood", new Color(0.42f, 0.24f, 0.11f), 0f, 0.25f, Color.black);
        var darkStone = Mat("Ending_Keyhole", new Color(0.12f, 0.1f, 0.09f), 0f, 0.2f, Color.black);
        var inside = Mat("Ending_GoldInside", new Color(1f, 0.82f, 0.3f), 0.9f, 0.8f, new Color(0.9f, 0.6f, 0.1f));

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Temple Ending");
        root.transform.SetParent(temple.transform, false);

        // ---- altar blocks (left, middle, right) in world space
        Transform[] blocks = { FindDeep(temple.transform, "Altar Side L"), altar, FindDeep(temple.transform, "Altar Side R") };
        LocalBox(altar, out Vector3 aCenter, out Vector3 aHalf);
        float floorY = aCenter.y - aHalf.y;
        float slotY = Mathf.Min(floorY + 1.25f, aCenter.y + aHalf.y - 0.3f);

        var slots = new Transform[3];
        var lights = new Light[3];
        for (int i = 0; i < 3; i++)
        {
            Vector3 c, h;
            if (blocks[i]) LocalBox(blocks[i], out c, out h);
            else { c = aCenter + right * (i - 1) * aHalf.x * 2f; h = aHalf; }
            Vector3 front = new Vector3(c.x, slotY, c.z) + fwd * (h.z + 0.015f);

            var slot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(slot.GetComponent<Collider>());
            slot.name = "Keyhole " + (i + 1);
            slot.transform.SetParent(root.transform, true);
            slot.transform.SetPositionAndRotation(front, Quaternion.LookRotation(fwd, Vector3.up));
            slot.transform.localScale = new Vector3(0.42f, 0.5f, 0.04f);
            slot.GetComponent<Renderer>().sharedMaterial = darkStone;
            // gold frame
            foreach (var f in new[] { new Vector4(0, 0.27f, 0.5f, 0.05f), new Vector4(0, -0.27f, 0.5f, 0.05f), new Vector4(0.23f, 0, 0.05f, 0.58f), new Vector4(-0.23f, 0, 0.05f, 0.58f) })
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(b.GetComponent<Collider>());
                b.name = "Frame";
                b.transform.SetParent(root.transform, false);
                b.transform.SetPositionAndRotation(front + right * f.x + Vector3.up * f.y + fwd * 0.01f, slot.transform.rotation);
                b.transform.localScale = new Vector3(f.z, f.w, 0.05f);
                b.GetComponent<Renderer>().sharedMaterial = gold;
                b.transform.SetParent(slot.transform, true);
            }
            // empty point to push the key into (its +Z points out of the altar)
            var hole = new GameObject("Key Point").transform;
            hole.SetParent(root.transform, false);
            hole.SetPositionAndRotation(front, Quaternion.LookRotation(fwd, Vector3.up));
            slots[i] = hole;

            var lg = new GameObject("Keyhole Light " + (i + 1));
            lg.transform.SetParent(root.transform, false);
            lg.transform.position = front + fwd * 0.35f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point; l.range = 2.2f; l.intensity = 0f; l.enabled = false;
            lights[i] = l;
        }

        // ---- the press-E area covering the three altar blocks
        var interactGO = new GameObject("Altar (press E)");
        interactGO.transform.SetParent(root.transform, false);
        interactGO.transform.SetPositionAndRotation(aCenter + fwd * 0.1f, Quaternion.LookRotation(fwd, Vector3.up));
        var box = interactGO.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(aHalf.x * 6.2f, aHalf.y * 2f, aHalf.z * 2f + 0.3f);

        // ---- the chest, in front of the altar facing the gate
        Vector3 chestPos = aCenter + fwd * (aHalf.z + 2.3f);
        chestPos.y = FloorAt(chestPos, floorY);
        // the real chest model (Assets/treasure-chest) if it's there, otherwise one made of simple shapes
        var chest = BuildChestFromModel(root.transform, chestPos, Quaternion.LookRotation(fwd, Vector3.up), out Transform lid, out Light innerLight)
                    ?? BuildChest(root.transform, chestPos, Quaternion.LookRotation(fwd, Vector3.up), wood, gold, inside, out lid, out innerLight);
        // a bigger invisible press-E area, so it's easy to aim at from the third-person camera
        var reach = chest.AddComponent<BoxCollider>();
        reach.isTrigger = true;
        reach.center = new Vector3(0f, 1.1f, 0.15f);
        reach.size = new Vector3(2.0f, 2.2f, 1.6f);
        var tc = chest.AddComponent<TreasureChest>();
        tc.prompt = "Open the treasure chest";
        tc.lid = lid;
        tc.innerLight = innerLight;
        tc.openSound = Clip("Gem_Collect");
        tc.sparkles = Particles(chest.transform, "Sparkles", new Color(1f, 0.85f, 0.35f), 0.04f, 0.1f, 0.6f, 1.6f, 0.35f, false);
        tc.dust = Particles(chest.transform, "Dust", new Color(0.6f, 0.52f, 0.4f, 0.6f), 0.15f, 0.4f, 0.4f, 1.2f, 0.8f, true);

        // ---- ending screen + credits
        var end = root.AddComponent<EndingScreen>();
        // credits come from EndingScreen defaults (names only)
        end.music = Clip("Victory_Jingle");
        tc.ending = end;

        var altarComp = interactGO.AddComponent<TempleAltar>();
        altarComp.prompt = "Place the three keys";
        altarComp.keySlots = slots;
        altarComp.slotLights = lights;
        altarComp.keyMaterial = gold;
        altarComp.chest = tc;
        var glow = FindDeep(temple.transform, "Altar Glow");
        altarComp.altarGlow = glow ? glow.GetComponent<Light>() : null;
        altarComp.keySound = Clip("Puzzle_StoneCorrect");
        altarComp.rumbleSound = Clip("Puzzle_StonesRise");

        // the compass message when you arrive
        var target = temple.GetComponent<CompassTarget>();
        if (target) { target.arriveToast = "You found the ancient temple! Place the three keys on the altar."; EditorUtility.SetDirty(target); }

        Selection.activeGameObject = interactGO;
        SceneView.lastActiveSceneView?.FrameSelected();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Ending] Keyholes, treasure chest and ending screen added. Edit the team names on 'Temple Ending' > Ending Screen.");
    }


    [MenuItem("Tools/Island UI/Test Ending (start at the temple)")]
    public static void TestEnding()
    {
        if (EditorApplication.isPlaying) return;
        if (EditorSceneManager.GetActiveScene().path != OutsidePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(OutsidePath, OpenSceneMode.Single);
        }
        SessionState.SetBool("Ending.TestStart", true);
        EditorApplication.isPlaying = true;
    }

    // ------------------------------------------------------------------ chest made of simple shapes
    static GameObject BuildChest(Transform parent, Vector3 pos, Quaternion rot, Material wood, Material gold, Material inside, out Transform lid, out Light innerLight)
    {
        const float W = 1.3f, H = 0.7f, D = 0.85f, LidH = 0.3f;
        var chest = new GameObject("Treasure Chest");
        chest.transform.SetParent(parent, false);
        chest.transform.SetPositionAndRotation(pos, rot);

        Box(chest.transform, "Body", new Vector3(0, H * 0.5f, 0), new Vector3(W, H, D), wood, true);
        Box(chest.transform, "Gold", new Vector3(0, H - 0.08f, 0), new Vector3(W - 0.1f, 0.06f, D - 0.1f), inside, false);
        for (int i = 0; i < 9; i++)
            Box(chest.transform, "Coin", new Vector3(Random.Range(-0.45f, 0.45f), H - 0.03f + Random.Range(0f, 0.06f), Random.Range(-0.25f, 0.25f)),
                new Vector3(0.12f, 0.02f, 0.12f), inside, false, PrimitiveType.Cylinder, Quaternion.Euler(Random.Range(-25f, 25f), 0, Random.Range(-25f, 25f)));
        Box(chest.transform, "Band L", new Vector3(-W * 0.32f, H * 0.5f, 0), new Vector3(0.08f, H + 0.01f, D + 0.02f), gold, false);
        Box(chest.transform, "Band R", new Vector3(W * 0.32f, H * 0.5f, 0), new Vector3(0.08f, H + 0.01f, D + 0.02f), gold, false);
        Box(chest.transform, "Base Trim", new Vector3(0, 0.04f, 0), new Vector3(W + 0.04f, 0.08f, D + 0.04f), gold, false);

        // lid hinged at the back top edge
        lid = new GameObject("Lid").transform;
        lid.SetParent(chest.transform, false);
        lid.localPosition = new Vector3(0, H, -D * 0.5f);
        Box(lid, "Lid Top", new Vector3(0, LidH * 0.5f, D * 0.5f), new Vector3(W + 0.02f, LidH, D + 0.02f), wood, true);
        Box(lid, "Lid Band L", new Vector3(-W * 0.32f, LidH * 0.5f, D * 0.5f), new Vector3(0.08f, LidH + 0.02f, D + 0.04f), gold, false);
        Box(lid, "Lid Band R", new Vector3(W * 0.32f, LidH * 0.5f, D * 0.5f), new Vector3(0.08f, LidH + 0.02f, D + 0.04f), gold, false);
        Box(lid, "Lock", new Vector3(0, -0.02f, D + 0.02f), new Vector3(0.18f, 0.22f, 0.05f), gold, false);

        var lg = new GameObject("Treasure Light");
        lg.transform.SetParent(chest.transform, false);
        lg.transform.localPosition = new Vector3(0, H + 0.5f, 0);
        innerLight = lg.AddComponent<Light>();
        innerLight.type = LightType.Point; innerLight.color = new Color(1f, 0.8f, 0.35f);
        innerLight.range = 6f; innerLight.intensity = 0f;
        return chest;
    }

    static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool collider,
                    PrimitiveType type = PrimitiveType.Cube, Quaternion? rot = null)
    {
        var g = GameObject.CreatePrimitive(type);
        g.name = name;
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot ?? Quaternion.identity;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

    static ParticleSystem Particles(Transform parent, string name, Color c, float sizeMin, float sizeMax, float speedMin, float speedMax, float radius, bool burstLike)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0, burstLike ? 0.05f : 0.75f, 0);
        go.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = burstLike ? 1.4f : 1.8f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = c;
        main.gravityModifier = burstLike ? -0.05f : -0.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        var em = ps.emission; em.rateOverTime = burstLike ? 40f : 0f;
        var sh = ps.shape; sh.shapeType = burstLike ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Cone;
        sh.radius = radius; sh.angle = 20f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(c.a, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = go.GetComponent<ParticleSystemRenderer>();
        var pm = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
        if (pm) r.sharedMaterial = pm;
        return ps;
    }

    // ------------------------------------------------------------------ helpers
    static void LocalBox(Transform t, out Vector3 worldCenter, out Vector3 half)
    {
        var mf = t.GetComponentInChildren<MeshFilter>();
        if (mf && mf.sharedMesh)
        {
            var b = mf.sharedMesh.bounds;
            worldCenter = mf.transform.TransformPoint(b.center);
            Vector3 s = mf.transform.lossyScale;
            half = new Vector3(Mathf.Abs(b.extents.x * s.x), Mathf.Abs(b.extents.y * s.y), Mathf.Abs(b.extents.z * s.z));
        }
        else
        {
            var r = t.GetComponentInChildren<Renderer>();
            worldCenter = r ? r.bounds.center : t.position;
            half = r ? r.bounds.extents : Vector3.one * 0.5f;
        }
    }

    static float FloorAt(Vector3 p, float fallback)
    {
        Physics.SyncTransforms();
        var hits = Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        foreach (var h in hits) if (h.point.y > best && h.point.y < p.y + 1.5f) best = h.point.y;
        return float.IsNegativeInfinity(best) ? fallback : best;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var r = FindDeep(c, name); if (r) return r; }
        return null;
    }

    static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Edited/" + name + ".wav");

    static Material Mat(string name, Color c, float metallic, float smooth, Color emission)
    {
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/IslandUI", "Ending");
        string path = MatFolder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        else m.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ chest from the downloaded model
    const string ChestModel = "Assets/treasure-chest/source/treasurechest.fbx";
    const string ChestTextures = "Assets/treasure-chest/textures";

    static GameObject BuildChestFromModel(Transform parent, Vector3 pos, Quaternion rot, out Transform lid, out Light innerLight)
    {
        lid = null; innerLight = null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChestModel);
        if (!prefab) return null;

        var chest = new GameObject("Treasure Chest");
        chest.transform.SetParent(parent, false);
        chest.transform.SetPositionAndRotation(pos, rot);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.name = "Chest Model";
        model.transform.SetParent(chest.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        ApplyChestMaterials(model);

        Transform space = chest.transform;
        // turn it so the lock faces the gate (+Z)
        var lockT = FindDeep(model.transform, "lock");
        if (lockT)
        {
            Vector3 f = LocalBounds(space, lockT.gameObject).center - LocalBounds(space, model).center;
            f.y = 0f;
            if (f.sqrMagnitude > 1e-8f) model.transform.localRotation = Quaternion.FromToRotation(f.normalized, Vector3.forward) * model.transform.localRotation;
        }
        // 1.3 m wide, standing on the floor, centred
        var lb = LocalBounds(space, model);
        float w = Mathf.Max(lb.size.x, lb.size.z);
        if (w > 1e-4f) model.transform.localScale *= 1.3f / w;
        lb = LocalBounds(space, model);
        model.transform.localPosition += new Vector3(-lb.center.x, -lb.min.y, -lb.center.z);
        lb = LocalBounds(space, model);

        // the lid opens on a hinge at its back-bottom edge; whatever sits on the lid moves with it
        var lidT = FindDeep(model.transform, "Lid");
        if (lidT)
        {
            var lidB = LocalBounds(space, lidT.gameObject);
            var pivot = new GameObject("Lid Hinge").transform;
            pivot.SetParent(space, false);
            pivot.localPosition = new Vector3(lidB.center.x, lidB.min.y, lidB.min.z);
            pivot.localRotation = Quaternion.identity;
            var parts = model.GetComponentsInChildren<Renderer>(true).Select(r => r.transform).ToList();
            foreach (var p in parts)
            {
                if (p == lidT || p.IsChildOf(lidT) || lidT.IsChildOf(p)) continue;
                if (p.name.ToLower().Contains("gold")) continue;
                var b = LocalBounds(space, p.gameObject);
                if (b.center.y > lidB.min.y + 0.01f) p.SetParent(lidT, true);
            }
            lidT.SetParent(pivot, true);
            lid = pivot;
        }

        // solid body to bump into
        var body = chest.AddComponent<BoxCollider>();
        body.center = lb.center; body.size = lb.size;

        var lg = new GameObject("Treasure Light");
        lg.transform.SetParent(space, false);
        lg.transform.localPosition = new Vector3(0f, lb.max.y + 0.2f, 0f);
        innerLight = lg.AddComponent<Light>();
        innerLight.type = LightType.Point; innerLight.color = new Color(1f, 0.8f, 0.35f);
        innerLight.range = 6f; innerLight.intensity = 0f;
        return chest;
    }

    static Bounds LocalBounds(Transform space, GameObject go)
    {
        bool any = false; var b = new Bounds();
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh) continue;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = space.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var wb = smr.bounds;
            var p = space.InverseTransformPoint(wb.center);
            if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
        }
        return b;
    }

    static void ApplyChestMaterials(GameObject model)
    {
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i] ? mats[i].name.Replace(" (Instance)", "") : "";
                var m = ChestMat(n);
                if (m) mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    static Material ChestMat(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var baseTex = ChestTex(name, "BaseColor");
        if (!baseTex) return null;
        string path = "Assets/treasure-chest/URP_" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", baseTex);
        m.SetColor("_BaseColor", Color.white);
        var normal = ChestTex(name, "Normal");
        if (normal)
        {
            var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal)) as TextureImporter;
            if (ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); normal = ChestTex(name, "Normal"); }
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
        }
        string n = name.ToLower();
        bool metal = n.Contains("metal") || n.Contains("lock") || n.Contains("screw") || n.Contains("gold");
        m.SetFloat("_Metallic", n.Contains("gold") ? 1f : metal ? 0.8f : 0f);
        m.SetFloat("_Smoothness", n.Contains("gold") ? 0.75f : metal ? 0.5f : 0.3f);
        if (n.Contains("gold")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.25f, 0.17f, 0.03f)); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D ChestTex(string mat, string kind)
    {
        if (!AssetDatabase.IsValidFolder(ChestTextures)) return null;
        string suffix = "_" + mat + "_" + kind;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ChestTextures }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(p).EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        return null;
    }
}
