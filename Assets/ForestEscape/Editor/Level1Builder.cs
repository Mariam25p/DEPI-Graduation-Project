using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static ForestEscape.EditorTools.BuilderUtil;

namespace ForestEscape.EditorTools
{
    /// <summary>
    /// Menu: Forest Escape > Build Level 1
    /// Generates the whole Level 1 scene from the project's assets: terrain, forest, abandoned camp,
    /// ancient gate, glowing trail, Guardians' Glade puzzle, final portal, player, managers and lighting.
    /// Safe to run again: it rebuilds Assets/ForestEscape/Scenes/Level1.unity from scratch.
    /// </summary>
    public static class Level1Builder
    {
        const string ScenePath = Root + "/Scenes/Level1.unity";
        const string UiPath = Root + "/Resources/UI/";
        const string H = "Assets/Holotna/Mountain/";
        const string L1 = "Assets/level 1/";
        const string CR = "Assets/Blue Olive Studio/Crystals set/";
        const string CR_URP = CR + "URP assets/Materials -URP/Materials URP-1K";

        // ---------------- level layout (world X/Z, metres). Player walks roughly north (+Z).
        static readonly Vector2[] PathPts =
        {
            new Vector2(0, -6), new Vector2(1, 10), new Vector2(4, 24), new Vector2(7, 36), new Vector2(6, 50),
            new Vector2(0, 64), new Vector2(-6, 78), new Vector2(-9, 92), new Vector2(-8, 104), new Vector2(-8, 112),
            new Vector2(-6, 122), new Vector2(-2, 133), new Vector2(2, 144), new Vector2(3, 155), new Vector2(0, 166),
        };
        static readonly Vector2 SpawnXZ = new Vector2(0, -1);
        static readonly Vector2 CampXZ = new Vector2(16, 40);
        static readonly Vector2 GateXZ = new Vector2(-8, 108);
        static readonly Vector2 PlazaXZ = new Vector2(0, 182);
        static readonly Vector2 PortalXZ = new Vector2(0, 216);
        const float PlazaRadius = 16f;

        // terrain
        static readonly Vector3 TerrainPos = new Vector3(-160, -2, -70);
        const float TerrainSize = 320f, TerrainHeight = 60f;

        static Terrain _terrain;
        static System.Random _rng;
        static readonly List<Vector2> _treeSpots = new List<Vector2>();

        [MenuItem("Forest Escape/Build Level 1", priority = 0)]
        public static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Build Level 1",
                "This creates (or rebuilds) the scene Assets/ForestEscape/Scenes/Level1.unity using your imported assets.\n\nIt takes about a minute. Continue?",
                "Build", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try { Build(); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Forest Escape/Open Level 1", priority = 1)]
        public static void OpenLevel()
        {
            if (System.IO.File.Exists(ScenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
            else if (!System.IO.File.Exists(ScenePath))
                EditorUtility.DisplayDialog("Level 1", "The level has not been built yet. Use Forest Escape > Build Level 1.", "OK");
        }

        static void Progress(string msg, float p) => EditorUtility.DisplayProgressBar("Building Level 1", msg, p);

        public static void Build()
        {
            _rng = new System.Random(20261126);
            _treeSpots.Clear();
            ResetCrystalCache();
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Gen);
            EnsureFolder(GenMats);
            Progress("Importing UI sprites", 0.02f);
            ForestEscapeTexturePostprocessor.ReimportUI();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Progress("Quality settings", 0.04f);
            TuneQuality();
            Progress("Lighting & atmosphere", 0.05f);
            var env = new GameObject("--- ENVIRONMENT ---").transform;
            BuildLighting(env);
            Progress("Statue icons", 0.08f);
            StatueIcons.RenderAll();

            Progress("Sculpting terrain", 0.1f);
            BuildTerrain(env);

            Progress("Abandoned camp", 0.3f);
            var camp = BuildCamp();
            Progress("Ancient gate", 0.38f);
            var gate = BuildGate();
            Progress("Glowing trail", 0.45f);
            BuildMagicTrail();
            Progress("Guardians' glade", 0.55f);
            var plaza = BuildPlaza();
            Progress("Planting the forest", 0.65f);
            BuildForest(env);
            BuildBoundaries(env, gate.width);

            Progress("Player, cameras and game systems", 0.9f);
            BuildGameSystems(camp, gate, plaza);

            Progress("Saving", 0.97f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[ForestEscape] Level 1 built: " + ScenePath + "  — press Play!");
        }

        // =====================================================================================
        // Geometry helpers
        // =====================================================================================
        static float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        static Vector3 V3(Vector2 xz, float y = 0f) => new Vector3(xz.x, y, xz.y);

        static float Ground(float x, float z)
        {
            if (_terrain == null) return 0f;
            return _terrain.SampleHeight(new Vector3(x, 0, z)) + _terrain.transform.position.y;
        }
        static Vector3 OnGround(Vector2 xz, float lift = 0f) => new Vector3(xz.x, Ground(xz.x, xz.y) + lift, xz.y);

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b, out float t)
        {
            Vector2 ab = b - a;
            t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        static float DistToPath(Vector2 p)
        {
            float d = float.MaxValue;
            for (int i = 0; i < PathPts.Length - 1; i++) d = Mathf.Min(d, DistToSegment(p, PathPts[i], PathPts[i + 1], out _));
            return d;
        }

        /// <summary>Distance outside the walkable play space (negative = inside).</summary>
        static float PlayDist(Vector2 p)
        {
            // wide, open valley: the path is ~20 m of walkable meadow, with clearings around every landmark
            float d = DistToPath(p) - 9f;
            d = Mathf.Min(d, Vector2.Distance(p, SpawnXZ) - 12f);
            d = Mathf.Min(d, Vector2.Distance(p, CampXZ) - 15f);
            d = Mathf.Min(d, Vector2.Distance(p, GateXZ) - 16f);
            d = Mathf.Min(d, Vector2.Distance(p, PlazaXZ) - 24f);
            d = Mathf.Min(d, Vector2.Distance(p, PortalXZ) - 24f);
            return d;
        }

        /// <summary>Samples the path polyline every <paramref name="step"/> metres between two Z values.</summary>
        static List<(Vector2 pos, Vector2 dir)> SamplePath(float fromZ, float toZ, float step)
        {
            var list = new List<(Vector2, Vector2)>();
            float carry = 0f;
            for (int i = 0; i < PathPts.Length - 1; i++)
            {
                Vector2 a = PathPts[i], b = PathPts[i + 1];
                float len = Vector2.Distance(a, b);
                Vector2 dir = (b - a) / Mathf.Max(0.001f, len);
                float s = carry;
                for (; s < len; s += step)
                {
                    Vector2 p = a + dir * s;
                    if (p.y >= fromZ && p.y <= toZ) list.Add((p, dir));
                }
                carry = s - len;
            }
            return list;
        }

        // =====================================================================================
        // Lighting, sky, post-processing
        // =====================================================================================
        static void BuildLighting(Transform env)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(env, false);
            sunGo.transform.rotation = Quaternion.Euler(34f, -38f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.92f, 0.8f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;

            var sky = AssetDatabase.LoadAssetAtPath<Material>(H + "Misc/Skybox.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.52f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.2f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0045f;
            RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.78f);

            // global post FX
            var profile = NewProfile("Level1_PostFX");
            var tone = AddFx<Tonemapping>(profile); tone.mode.Override(TonemappingMode.ACES);
            var bloom = AddFx<Bloom>(profile); bloom.threshold.Override(1.05f); bloom.intensity.Override(0.5f); bloom.scatter.Override(0.5f);
            var vig = AddFx<Vignette>(profile); vig.intensity.Override(0.16f); vig.smoothness.Override(0.4f);
            var ca = AddFx<ColorAdjustments>(profile); ca.postExposure.Override(0.15f); ca.contrast.Override(14f); ca.saturation.Override(10f);
            var gv = new GameObject("Global Volume");
            gv.transform.SetParent(env, false);
            var vol = gv.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // the magic glade after the gate: cooler, more saturated, stronger glow
            var magic = NewProfile("Level1_MagicGlade");
            var mb = AddFx<Bloom>(magic); mb.intensity.Override(1.0f); mb.threshold.Override(0.95f);
            var mc = AddFx<ColorAdjustments>(magic); mc.colorFilter.Override(new Color(0.86f, 0.98f, 1f)); mc.saturation.Override(24f); mc.postExposure.Override(-0.1f);
            var lv = new GameObject("Magic Glade Volume");
            lv.transform.SetParent(env, false);
            lv.layer = 2;
            lv.transform.position = new Vector3(-2, 10, 158);
            var box = lv.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(90, 60, 100);
            var lvol = lv.AddComponent<Volume>();
            lvol.isGlobal = false;
            lvol.blendDistance = 14f;
            lvol.priority = 1;
            lvol.sharedProfile = magic;
        }

        /// <summary>
        /// Sharper image: 4x MSAA, longer shadows. Only Level 1's own URP asset is changed
        /// (GameManager switches to it while Level 1 is loaded); the shared project settings used by
        /// the main menu and Level 2 are left alone. Anisotropic filtering is set at runtime by SettingsData.
        /// </summary>
        static void TuneQuality()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Root + "/Resources/Level1_RPAsset.asset");
            if (urp != null)
            {
                urp.msaaSampleCount = 4;
                urp.renderScale = 1f;
                urp.shadowDistance = 90f;
                EditorUtility.SetDirty(urp);
            }
        }

        static VolumeProfile NewProfile(string name)
        {
            string path = Gen + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            return p;
        }

        static T AddFx<T>(VolumeProfile p) where T : VolumeComponent
        {
            var c = p.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            return c;
        }

        // =====================================================================================
        // Terrain
        // =====================================================================================
        static void BuildTerrain(Transform env)
        {
            int res = 257;
            var td = new TerrainData();
            td.heightmapResolution = res;
            td.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            var h = new float[res, res];
            for (int zi = 0; zi < res; zi++)
                for (int xi = 0; xi < res; xi++)
                {
                    float x = TerrainPos.x + xi / (float)(res - 1) * TerrainSize;
                    float z = TerrainPos.z + zi / (float)(res - 1) * TerrainSize;
                    var p = new Vector2(x, z);
                    float pd = PlayDist(p);
                    float hh = 2f + (Mathf.PerlinNoise(x * 0.09f, z * 0.09f) - 0.5f) * 0.3f;
                    float hill = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pd / 55f));
                    hh += hill * (6f + 20f * Mathf.PerlinNoise(x * 0.013f + 3.1f, z * 0.013f + 7.7f));
                    hh += hill * (Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f) - 0.5f) * 3f;
                    float edge = Mathf.Min(Mathf.Min(xi, res - 1 - xi), Mathf.Min(zi, res - 1 - zi)) / (float)(res - 1) * TerrainSize;
                    if (edge < 40f) hh += Mathf.Pow(1f - edge / 40f, 2f) * 18f;
                    h[zi, xi] = Mathf.Clamp01(hh / TerrainHeight);
                }
            td.SetHeights(0, 0, h);

            // paint: 0 grass, 1 rock, 2 dirt path
            var layers = new[]
            {
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(H + "Misc/Ground01.terrainlayer"),
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(H + "Misc/Ground02.terrainlayer"),
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(H + "Misc/Ground03.terrainlayer"),
            };
            if (layers[0] != null && layers[1] != null && layers[2] != null)
            {
                td.terrainLayers = layers;
                int ar = 256;
                td.alphamapResolution = ar;
                var a = new float[ar, ar, 3];
                for (int zi = 0; zi < ar; zi++)
                    for (int xi = 0; xi < ar; xi++)
                    {
                        float u = xi / (float)(ar - 1), v = zi / (float)(ar - 1);
                        float x = TerrainPos.x + u * TerrainSize, z = TerrainPos.z + v * TerrainSize;
                        var p = new Vector2(x, z);
                        float dp = DistToPath(p);
                        float noise = Mathf.PerlinNoise(x * 0.3f, z * 0.3f);
                        float dirt = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.4f + noise * 0.8f, 3.2f + noise, dp));
                        float dc = Vector2.Distance(p, CampXZ);
                        if (dc < 9f) dirt = Mathf.Max(dirt, (1f - dc / 9f) * (0.5f + noise * 0.5f));
                        float rock = 0f;
                        float dpl = Vector2.Distance(p, PlazaXZ);
                        if (dpl < PlazaRadius) rock = Mathf.Max(rock, 0.85f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlazaRadius - 3f, PlazaRadius, dpl))));
                        float steep = td.GetSteepness(u, v);
                        rock = Mathf.Max(rock, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 36f, steep)));
                        float grass = Mathf.Max(0f, 1f - dirt - rock);
                        float sum = grass + rock + dirt + 0.0001f;
                        a[zi, xi, 0] = grass / sum; a[zi, xi, 1] = rock / sum; a[zi, xi, 2] = dirt / sum;
                    }
                td.SetAlphamaps(0, 0, a);
            }

            string tdPath = Gen + "/Level1_Terrain.asset";
            AssetDatabase.DeleteAsset(tdPath);
            AssetDatabase.CreateAsset(td, tdPath);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain";
            go.transform.SetParent(env, false);
            go.transform.position = TerrainPos;
            _terrain = go.GetComponent<Terrain>();
            var sh = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (sh != null)
            {
                var m = new Material(sh);
                string mp = GenMats + "/Level1_TerrainLit.mat";
                AssetDatabase.DeleteAsset(mp);
                AssetDatabase.CreateAsset(m, mp);
                _terrain.materialTemplate = m;
            }
            _terrain.drawInstanced = true;
            _terrain.heightmapPixelError = 3f;
            _terrain.basemapDistance = 400f;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        }

        // =====================================================================================
        // Camp
        // =====================================================================================
        public class CampRefs { public Transform center; public List<CollectibleItem> items = new List<CollectibleItem>(); }

        static CampRefs BuildCamp()
        {
            var refs = new CampRefs();
            var camp = new GameObject("--- CAMP ---").transform;
            Vector3 C = OnGround(CampXZ);
            float facePath = Mathf.Atan2(-1f, 0.15f) * Mathf.Rad2Deg; // toward the path (west)

            // big canvas tent
            PlaceModel(L1 + "camp/canvas-tent.glb", "Canvas Tent", camp, OnGround(CampXZ + new Vector2(4.5f, 4.5f)), facePath + 25f, 3.0f, Fit.Height, 5.5f, true, true);
            // campfire with flames and light
            var fire = PlaceModel(L1 + "camp/campfire.glb", "Campfire", camp, C, 0f, 1.3f, Fit.MaxSize, 0f, true, false);
            BuildFireFx(fire.transform, C + Vector3.up * 0.25f);
            // chairs around the fire
            foreach (float ang in new[] { 205f, 320f })
            {
                Vector2 off = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad)) * 2.6f;
                Vector2 p = CampXZ + off;
                float yaw = Mathf.Atan2(-off.x, -off.y) * Mathf.Rad2Deg;
                PlaceModel(L1 + "camp/camp-chair.glb", "Camp Chair", camp, OnGround(p), yaw, 0.95f, Fit.Height, 1.4f, true, true);
            }
            // table with the map and the lantern on top
            Vector2 tableXZ = CampXZ + new Vector2(-3.4f, 3.2f);
            var table = PlaceModel(L1 + "camp/camp-table.glb", "Camp Table", camp, OnGround(tableXZ), 15f, 0.78f, Fit.Height, 1.8f, true, true);
            float tableTop = RendererBounds(table).max.y;
            PlaceModel(L1 + "camp/camp-stove.glb", "Camp Stove", camp, OnGround(tableXZ + new Vector2(1.4f, -0.4f)), 40f, 0.45f, Fit.MaxSize, 0f, true, true);
            PlaceModel(L1 + "camp/gas-stove.glb", "Gas Stove", camp, OnGround(CampXZ + new Vector2(1.6f, -1.8f)), 70f, 0.4f, Fit.MaxSize, 0f, true, false);
            PlaceModel(L1 + "camp/sleeping-bag.glb", "Sleeping Bag", camp, OnGround(CampXZ + new Vector2(2.0f, 2.6f)), 120f, 1.9f, Fit.MaxSize, 0f, true, false);
            var cooler = PlaceModel(L1 + "camp/cooler-box.glb", "Cooler Box", camp, OnGround(CampXZ + new Vector2(3.4f, -2.6f)), -20f, 0.5f, Fit.Height, 0.9f, true, true);
            float coolerTop = RendererBounds(cooler).max.y;

            // ---------------- the five supplies
            refs.items.Add(Collectible("map", "Ancient Map", L1 + "camp/treasure_map.glb", camp,
                new Vector3(tableXZ.x + 0.15f, tableTop, tableXZ.y + 0.05f), 30f, 0.5f, Fit.MaxSize));
            refs.items.Add(Collectible("lantern", "Oil Lantern", L1 + "camp/camp-lantern.glb", camp,
                new Vector3(tableXZ.x - 0.4f, tableTop, tableXZ.y - 0.1f), 0f, 0.38f, Fit.Height));
            var compass = Collectible("compass", "Brass Compass", L1 + "camp/old-water-treasure/source/map.fbx", camp,
                new Vector3(CampXZ.x + 3.4f, coolerTop, CampXZ.y - 2.6f), 10f, 0.34f, Fit.MaxSize);
            FixMaterialsFromTextures(compass.gameObject, L1 + "camp/old-water-treasure/textures", "Compass");
            refs.items.Add(compass);
            refs.items.Add(Collectible("backpack", "Traveler's Backpack", L1 + "camp/hiking-backpack.glb", camp,
                OnGround(CampXZ + new Vector2(6.8f, 1.2f)), -70f, 0.62f, Fit.Height));
            refs.items.Add(Collectible("tent", "Folding Tent", L1 + "camp/dome-tent.glb", camp,
                OnGround(CampXZ + new Vector2(-1.2f, -6.0f)), 160f, 1.45f, Fit.Height));

            // rocks around the fire
            var peb = AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Pebbles01.prefab");
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = CampXZ + new Vector2(Rand(-6, 6), Rand(-6, 6));
                if (Vector2.Distance(p, CampXZ) < 2f) continue;
                PlacePrefab(peb, camp, OnGround(p), Rand(0, 360), Rand(0.6f, 1.1f));
            }

            // camp trigger
            var trig = new GameObject("CampArea");
            trig.transform.SetParent(camp, false);
            trig.transform.position = C + Vector3.up;
            trig.layer = 2;
            var sc = trig.AddComponent<SphereCollider>();
            sc.isTrigger = true; sc.radius = 12f;
            var at = trig.AddComponent<AreaTrigger>();
            at.areaName = "The Abandoned Camp";
            at.questEvent = "camp_found";
            refs.center = trig.transform;
            return refs;
        }

        static CollectibleItem Collectible(string id, string display, string path, Transform parent, Vector3 ground, float yaw, float size, Fit fit)
        {
            var root = PlaceModel(path, display, parent, ground, yaw, size, fit, 0f, true, false);
            var b = RendererBounds(root);
            var bc = root.AddComponent<BoxCollider>();
            bc.center = root.transform.InverseTransformPoint(b.center);
            Vector3 sz = b.size;
            bc.size = new Vector3(Mathf.Max(0.4f, sz.x), Mathf.Max(0.35f, sz.y), Mathf.Max(0.4f, sz.z));
            var ci = root.AddComponent<CollectibleItem>();
            ci.itemId = id;
            ci.displayName = display;
            ci.verb = "Pick up";
            var data = ItemDB.Get(id);
            ci.marker = Marker(root.transform, new Vector3(b.center.x, b.max.y + 0.75f, b.center.z), data != null ? data.icon : "marker", 0.22f, new Color(1f, 0.85f, 0.5f));
            return ci;
        }

        /// <summary>Floating, glowing icon above something important.</summary>
        static GameObject Marker(Transform parent, Vector3 worldPos, string icon, float scale, Color lightColor)
        {
            var m = new GameObject("Marker");
            m.transform.SetParent(parent, true);
            m.transform.position = worldPos;
            m.transform.localScale = Vector3.one * scale;
            m.layer = 2;
            var glow = new GameObject("Glow");
            glow.transform.SetParent(m.transform, false);
            glow.transform.localPosition = new Vector3(0, 0, 0.02f);
            glow.transform.localScale = Vector3.one * 1.9f;
            var gsr = glow.AddComponent<SpriteRenderer>();
            gsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "glow.png");
            gsr.color = new Color(1f, 0.85f, 0.45f, 0.75f);
            var ic = new GameObject("Icon");
            ic.transform.SetParent(m.transform, false);
            var sr = ic.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + icon + ".png");
            sr.sortingOrder = 1;
            var fm = m.AddComponent<FloatingMarker>();
            fm.hideWhenCloserThan = 1.2f;
            var l = PointLight("MarkerLight", m.transform, worldPos - Vector3.up * 0.5f, lightColor, 1.2f, 3f);
            l.transform.SetParent(m.transform, true);
            return m;
        }

        static void BuildFireFx(Transform parent, Vector3 pos)
        {
            var glowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "glow.png");
            var sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "sparkle.png");
            var flameMat = Transparent("FX_Flame", glowTex, Color.white, true, true);
            var emberMat = Transparent("FX_Ember", sparkTex, Color.white, true, true);
            var flames = Particles("Flames", parent, pos, flameMat, new Color(1f, 0.55f, 0.15f), new Color(1f, 0.82f, 0.35f),
                38f, 0.9f, 1.1f, 0.75f, 80, ParticleSystemShapeType.Cone, new Vector3(0.28f, 1, 1));
            var sol = flames.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.15f));
            flames.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var embers = Particles("Embers", parent, pos + Vector3.up * 0.2f, emberMat, new Color(1f, 0.6f, 0.2f), new Color(1f, 0.9f, 0.5f),
                7f, 2.2f, 1.4f, 0.09f, 40, ParticleSystemShapeType.Cone, new Vector3(0.3f, 1, 1), 0.6f, -0.05f);
            embers.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var l = PointLight("FireLight", parent, pos + Vector3.up * 0.6f, new Color(1f, 0.58f, 0.25f), 4f, 10f);
            l.shadows = LightShadows.None;
            var ff = l.gameObject.AddComponent<FireFlicker>();
            ff.fireLight = l; ff.baseIntensity = 4f;
        }

        // =====================================================================================
        // Ancient gate
        // =====================================================================================
        public class GateRefs { public Transform root; public float width; }

        static GateRefs BuildGate()
        {
            var refs = new GateRefs();
            var parent = new GameObject("--- ANCIENT GATE ---").transform;
            Vector3 G = OnGround(GateXZ);
            float archH = 8f;
            string gatePath = GateDefs.EntryModel(out bool customGate);
            Vector3 opening = customGate ? GateDefs.EntryOpening : GateDefs.ArchOpening;
            if (customGate) archH = 8.5f;
            var arch = PlaceModel(gatePath, "Ancient Gate", parent, G, 0f, archH, Fit.Height, 16f, true, false, customGate ? GateDefs.EntryEuler : Vector3.zero);
            // make the opening face the path (+Z): if the model is deeper than wide, turn it
            arch.transform.rotation = Quaternion.identity;
            var b = RendererBounds(arch);
            float yaw = b.size.z > b.size.x ? 90f : 0f;
            float W = Mathf.Max(b.size.x, b.size.z);
            float D = Mathf.Min(b.size.x, b.size.z);
            archH = b.size.y;
            arch.transform.rotation = Quaternion.Euler(0, yaw, 0);
            refs.root = arch.transform;
            refs.width = W;

            var gate = arch.AddComponent<AncientGate>();
            gate.displayName = "Ancient Gate";
            gate.verb = "Open Door";
            gate.lightIntensity = 8f;

            Vector3 center = G + Vector3.up * (archH * opening.z);
            var swirlTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "portal_swirl.png");
            var glowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "glow.png");
            var portalMat = Transparent("FX_GatePortal", swirlTex, new Color(1f, 0.82f, 0.45f, 1f), true);
            var glowMat = Transparent("FX_GateGlow", glowTex, new Color(0.6f, 1f, 0.95f, 0.8f), true);

            var visual = new GameObject("PortalVisual").transform;
            visual.SetParent(arch.transform, false);
            visual.position = center;
            visual.rotation = Quaternion.identity;
            float pw = W * opening.x, ph = archH * opening.y;
            var glowQ = Primitive(PrimitiveType.Quad, "Glow", visual, center, new Vector3(pw * 1.3f, ph * 1.15f, 1), glowMat);
            glowQ.transform.rotation = Quaternion.identity;
            var swirl = Primitive(PrimitiveType.Quad, "Swirl", visual, center + Vector3.forward * 0.05f, new Vector3(pw * 1.05f, ph, 1), portalMat);
            // solid pillars and lintel around the doorway (mesh colliders would catch on the hanging vines)
            float openTop = center.y + ph * 0.5f;
            float pillarW = Mathf.Max(0.5f, (W - pw) * 0.5f);
            GateBox(arch.transform, "PillarLeft", new Vector3(G.x - pw * 0.5f - pillarW * 0.5f, G.y + archH * 0.5f, G.z), new Vector3(pillarW, archH, D * 0.8f));
            GateBox(arch.transform, "PillarRight", new Vector3(G.x + pw * 0.5f + pillarW * 0.5f, G.y + archH * 0.5f, G.z), new Vector3(pillarW, archH, D * 0.8f));
            GateBox(arch.transform, "Lintel", new Vector3(G.x, (openTop + G.y + archH) * 0.5f, G.z), new Vector3(pw + 0.2f, Mathf.Max(0.3f, G.y + archH - openTop), D * 0.8f));
            var sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "sparkle.png");
            var moteMat = Transparent("FX_Mote", sparkTex, Color.white, true, true);
            Particles("PortalMotes", visual, center, moteMat, new Color(1f, 0.85f, 0.5f), new Color(0.6f, 1f, 0.95f),
                10f, 3f, 0.3f, 0.12f, 60, ParticleSystemShapeType.Box, new Vector3(pw, ph, 0.8f), 0.5f);
            var burst = Particles("OpenBurst", arch.transform, center, moteMat, new Color(1f, 0.85f, 0.5f), new Color(0.6f, 1f, 1f),
                0f, 2.2f, 4f, 0.25f, 200, ParticleSystemShapeType.Sphere, Vector3.one, 0.8f, 0f, false, 150);
            var light = PointLight("PortalLight", arch.transform, center + Vector3.back * 1.5f, new Color(1f, 0.85f, 0.55f), 8f, 14f);

            // invisible wall inside the arch while sealed (this is what the player aims at)
            var blocker = new GameObject("SealedDoor");
            blocker.transform.SetParent(arch.transform, false);
            blocker.transform.position = center;
            blocker.transform.rotation = Quaternion.identity;
            var bbc = blocker.AddComponent<BoxCollider>();
            bbc.size = new Vector3(pw * 1.1f, ph, 0.6f);

            var pass = new GameObject("PassTrigger");
            pass.transform.SetParent(arch.transform, false);
            pass.transform.position = center + Vector3.forward * 1.6f;
            pass.transform.rotation = Quaternion.identity;
            pass.layer = 2;
            var pbc = pass.AddComponent<BoxCollider>();
            pbc.isTrigger = true;
            pbc.size = new Vector3(pw * 1.2f, ph, 1.6f);
            var pat = pass.AddComponent<AreaTrigger>();
            pat.areaName = "The Whispering Trail";
            pat.questEvent = "gate_passed";
            pat.portalFlash = true;

            gate.portalVisual = visual;
            gate.swirl = swirl.transform;
            gate.portalLight = light;
            gate.blocker = bbc;
            gate.passTrigger = pass;
            gate.openBurst = burst;

            // "you reached the gate" zone, a little before the arch
            var reach = new GameObject("GateArea");
            reach.transform.SetParent(parent, false);
            reach.transform.position = G + Vector3.back * 7f + Vector3.up;
            reach.layer = 2;
            var rsc = reach.AddComponent<SphereCollider>();
            rsc.isTrigger = true; rsc.radius = 9f;
            var rat = reach.AddComponent<AreaTrigger>();
            rat.areaName = "The Ancient Gate";
            rat.questEvent = "gate_reached";

            // a line of standing rocks on both sides of the gate
            var rocks = new[] { AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Rock01.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Rock02.prefab") };
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 16; i++)
                {
                    float x = GateXZ.x + side * (W * 0.5f + 1.5f + i * 4.2f);
                    var r = rocks[i % 2];
                    if (r == null) continue;
                    var go = PlacePrefab(r, parent, new Vector3(x, Ground(x, GateXZ.y) - 0.4f, GateXZ.y + Rand(-1f, 1f)), Rand(0, 360), Rand(1.6f, 2.6f));
                    if (go != null && go.GetComponentInChildren<Collider>() == null) go.AddComponent<BoxCollider>();
                }
            Marker(arch.transform, G + Vector3.up * (archH + 1.2f), "icon_gate", 0.45f, new Color(1f, 0.85f, 0.55f));
            return refs;
        }

        static void GateBox(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
        }

        // =====================================================================================
        // Glowing trail: footprints, magic mushrooms, crystal flowers, fireflies
        // =====================================================================================
        static void BuildMagicTrail()
        {
            var parent = new GameObject("--- WHISPERING TRAIL ---").transform;
            var footTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "footprint.png");
            var footMat = Transparent("FX_Footprint", footTex, new Color(0.55f, 1f, 0.95f, 0.8f), false);

            // footprints
            var prints = new List<Renderer>();
            var fpRoot = new GameObject("Footprints").transform;
            fpRoot.SetParent(parent, false);
            int k = 0;
            foreach (var (p, dir) in SamplePath(GateXZ.y + 3f, PlazaXZ.y - PlazaRadius - 1f, 0.8f))
            {
                Vector2 right = new Vector2(dir.y, -dir.x);
                Vector2 pos = p + right * ((k % 2 == 0) ? 0.17f : -0.17f) + new Vector2(Rand(-0.04f, 0.04f), Rand(-0.04f, 0.04f));
                float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + Rand(-8f, 8f);
                var q = Primitive(PrimitiveType.Quad, "Footprint", fpRoot, OnGround(pos, 0.035f), new Vector3(0.17f, 0.34f, 1f), footMat);
                q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                var r = q.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                prints.Add(r);
                k++;
            }
            var gf = fpRoot.gameObject.AddComponent<GlowingFootprints>();
            gf.prints = prints.ToArray();

            // mushrooms
            var stem = Lit("Mushroom_Stem", new Color(0.86f, 0.83f, 0.72f), new Color(0.15f, 0.22f, 0.2f), 0.2f);
            var caps = new[]
            {
                Lit("Mushroom_Cap_Teal", new Color(0.2f, 0.55f, 0.55f), new Color(0.25f, 1.6f, 1.4f), 0.55f),
                Lit("Mushroom_Cap_Violet", new Color(0.45f, 0.25f, 0.6f), new Color(1.1f, 0.5f, 1.8f), 0.55f),
                Lit("Mushroom_Cap_Blue", new Color(0.2f, 0.35f, 0.65f), new Color(0.35f, 0.8f, 2.0f), 0.55f),
            };
            var mushRoot = new GameObject("Magic Mushrooms").transform;
            mushRoot.SetParent(parent, false);
            int cluster = 0;
            foreach (var (p, dir) in SamplePath(GateXZ.y + 2f, PlazaXZ.y - PlazaRadius + 2f, 3.1f))
            {
                Vector2 right = new Vector2(dir.y, -dir.x);
                float side = cluster % 2 == 0 ? 1f : -1f;
                Vector2 c = p + right * side * Rand(2.3f, 3.6f);
                int capIdx = _rng.Next(caps.Length);
                var cl = MushroomCluster(mushRoot, c, stem, caps[capIdx], _rng.Next(2, 5), 1f);
                if (cluster % 3 == 0)
                {
                    Color lc = capIdx == 0 ? new Color(0.3f, 1f, 0.9f) : capIdx == 1 ? new Color(0.8f, 0.45f, 1f) : new Color(0.4f, 0.65f, 1f);
                    var l = PointLight("Glow", cl.transform, OnGround(c, 0.6f), lc, 1.4f, 5f);
                    var mg = cl.AddComponent<MagicGlow>();
                    mg.glowLight = l; mg.lightIntensity = 1.4f; mg.color = lc; mg.emission = 1.8f;
                    var rs = new List<Renderer>();
                    foreach (var r in cl.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial == caps[capIdx]) rs.Add(r);
                    mg.renderers = rs.ToArray();
                }
                cluster++;
            }
            // a few giant mushrooms at the glade entrance
            foreach (var off in new[] { new Vector2(-5.5f, -1f), new Vector2(6f, 1.5f) })
                MushroomCluster(mushRoot, new Vector2(0, PlazaXZ.y - PlazaRadius - 2f) + off, stem, caps[1], 1, 3.2f);

            // crystal "flowers" and glow blossoms
            string[] smallCrystals =
            {
                CR + "Prefabs/Prefabs 1K/Saphire 1k/Saphire Crystal A 1k.prefab",
                CR + "Prefabs/Prefabs 1K/Amethyst 1k/Amethyst Crystal B 1k.prefab",
                CR + "Prefabs/Prefabs 1K/Emerald 1k/Emerald Crystal C 1k.prefab",
                CR + "Prefabs/Prefabs 1K/Crystal 1k/Crystal D 1k.prefab",
            };
            var crystalRoot = new GameObject("Crystal Flowers").transform;
            crystalRoot.SetParent(parent, false);
            int ci = 0;
            foreach (var (p, dir) in SamplePath(GateXZ.y + 5f, PlazaXZ.y - PlazaRadius, 6.5f))
            {
                Vector2 right = new Vector2(dir.y, -dir.x);
                float side = ci % 2 == 0 ? -1f : 1f;
                Vector2 c = p + right * side * Rand(2.8f, 4.2f);
                var go = PlaceModel(smallCrystals[ci % smallCrystals.Length], "Crystal", crystalRoot, OnGround(c, -0.05f), Rand(0, 360), Rand(0.45f, 0.85f), Fit.Height, 1.2f, true, false);
                FixCrystalMaterials(go, CR_URP);
                ci++;
            }

            var blossomRoot = new GameObject("Glow Blossoms").transform;
            blossomRoot.SetParent(parent, false);
            var stemMat = Lit("Blossom_Stem", new Color(0.2f, 0.4f, 0.25f), Color.black, 0.2f);
            var bulbMats = new[]
            {
                Lit("Blossom_Pink", new Color(1f, 0.6f, 0.85f), new Color(2.2f, 0.7f, 1.6f), 0.5f),
                Lit("Blossom_Gold", new Color(1f, 0.85f, 0.4f), new Color(2.2f, 1.6f, 0.4f), 0.5f),
                Lit("Blossom_Cyan", new Color(0.5f, 1f, 0.95f), new Color(0.5f, 2.2f, 2.0f), 0.5f),
            };
            int bi = 0;
            foreach (var (p, dir) in SamplePath(GateXZ.y + 3f, PlazaXZ.y - PlazaRadius, 2.4f))
            {
                Vector2 right = new Vector2(dir.y, -dir.x);
                for (int s = -1; s <= 1; s += 2)
                {
                    if (_rng.NextDouble() < 0.35) continue;
                    Vector2 c = p + right * s * Rand(1.7f, 2.6f);
                    var cl = new GameObject("Blossom").transform;
                    cl.SetParent(blossomRoot, false);
                    cl.position = OnGround(c);
                    var bm = bulbMats[(bi++) % bulbMats.Length];
                    int n = _rng.Next(3, 6);
                    for (int j = 0; j < n; j++)
                    {
                        Vector2 o = c + new Vector2(Rand(-0.25f, 0.25f), Rand(-0.25f, 0.25f));
                        float hgt = Rand(0.25f, 0.55f);
                        var st = Primitive(PrimitiveType.Cylinder, "Stem", cl, OnGround(o, hgt * 0.5f), new Vector3(0.018f, hgt * 0.5f, 0.018f), stemMat);
                        st.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                        float bs = Rand(0.05f, 0.085f);
                        var bulb = Primitive(PrimitiveType.Sphere, "Bulb", cl, OnGround(o, hgt + bs * 0.3f), Vector3.one * bs, bm);
                        bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }

            // fireflies along the trail
            var sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "glow.png");
            var flyMat = Transparent("FX_Firefly", sparkTex, Color.white, true, true);
            foreach (var (p, dir) in SamplePath(GateXZ.y, PlazaXZ.y + 10f, 16f))
            {
                var ps = Particles("Fireflies", parent, OnGround(p, 1.4f), flyMat, new Color(0.75f, 1f, 0.45f), new Color(0.45f, 1f, 0.95f),
                    7f, 6f, 0.15f, 0.13f, 50, ParticleSystemShapeType.Box, new Vector3(12f, 2.4f, 16f), 0.45f);
                ps.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y));
            }
        }

        static GameObject MushroomCluster(Transform parent, Vector2 c, Material stem, Material cap, int count, float scale)
        {
            var cl = new GameObject("Mushrooms");
            cl.transform.SetParent(parent, false);
            cl.transform.position = OnGround(c);
            for (int i = 0; i < count; i++)
            {
                Vector2 o = c + (i == 0 ? Vector2.zero : new Vector2(Rand(-0.5f, 0.5f), Rand(-0.5f, 0.5f)) * scale);
                float h = Rand(0.22f, 0.6f) * scale * (i == 0 ? 1.25f : 1f);
                float r = h * Rand(0.45f, 0.65f);
                var s = Primitive(PrimitiveType.Cylinder, "Stem", cl.transform, OnGround(o, h * 0.5f), new Vector3(r * 0.32f, h * 0.5f, r * 0.32f), stem);
                s.transform.rotation = Quaternion.Euler(Rand(-8, 8), 0, Rand(-8, 8));
                var top = Primitive(PrimitiveType.Sphere, "Cap", cl.transform, OnGround(o, h), new Vector3(r * 2f, r * 0.85f, r * 2f), cap);
                top.transform.rotation = s.transform.rotation;
                if (scale > 2f)
                {
                    s.AddComponent<CapsuleCollider>();
                }
            }
            return cl;
        }

        // =====================================================================================
        // Guardians' Glade (plaza + puzzle + key + portal)
        // =====================================================================================
        public class PlazaRefs
        {
            public Transform center, area, inscription, portal;
        }

        static string[] StatueModels => GuardianDefs.Models;
        static string[] StatueNames => GuardianDefs.Names;
        static float[] StatueHeights => GuardianDefs.Heights;
        static float[] StatueAngles => GuardianDefs.Angles;
        static string[] StatueCrystals => GuardianDefs.Crystals;

        static PlazaRefs BuildPlaza()
        {
            var refs = new PlazaRefs();
            var parent = new GameObject("--- GUARDIANS' GLADE ---").transform;
            Vector3 P = OnGround(PlazaXZ);
            var stoneMat = AssetDatabase.LoadAssetAtPath<Material>(H + "Materials/Rock01A.mat");
            if (stoneMat == null) stoneMat = Lit("Glade_Stone", new Color(0.55f, 0.55f, 0.52f), Color.black, 0.15f);

            // standing stones ring (gaps: south entrance, north portal)
            var rockA = AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Rock01.prefab");
            var rockB = AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Rock02.prefab");
            for (float a = 0; a < 360f; a += 21f)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(a, 270f)) < 24f || Mathf.Abs(Mathf.DeltaAngle(a, 90f)) < 20f) continue;
                Vector2 p = PlazaXZ + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * (PlazaRadius + 1.5f);
                var r = (a % 42f < 21f) ? rockA : rockB;
                if (r == null) continue;
                var go = PlacePrefab(r, parent, OnGround(p, -0.3f), Rand(0, 360), Rand(1.2f, 1.9f));
                if (go != null)
                {
                    go.transform.localScale = new Vector3(go.transform.localScale.x * 0.8f, go.transform.localScale.y * 1.8f, go.transform.localScale.z * 0.8f);
                    Record(go);
                }
            }

            // center pedestal + crystal
            var pedestal = Primitive(PrimitiveType.Cylinder, "Center Pedestal", parent, P + Vector3.up * 0.45f, new Vector3(2.8f, 0.45f, 2.8f), stoneMat, true);
            float pedTop = P.y + 0.9f;
            var crystal = PlaceModel(CR + "Prefabs/Prefabs 1K/Amethyst 1k/Amethyst Cluster A 1k.prefab", "Heart Crystal", parent, new Vector3(P.x, pedTop - 0.05f, P.z), 0f, 1.9f, Fit.Height, 2.6f, true, false);
            FixCrystalMaterials(crystal, CR_URP);
            var centerLight = PointLight("HeartLight", parent, P + Vector3.up * 2.2f, new Color(0.8f, 0.55f, 1f), 0.4f, 16f);
            var sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "sparkle.png");
            var moteMat = Transparent("FX_Mote", sparkTex, Color.white, true, true);
            var burst = Particles("SolveBurst", parent, P + Vector3.up * 1.8f, moteMat, new Color(1f, 0.85f, 0.4f), new Color(0.7f, 0.6f, 1f),
                0f, 3f, 6f, 0.3f, 300, ParticleSystemShapeType.Sphere, Vector3.one, 1f, -0.05f, false, 220);
            refs.center = pedestal.transform;

            // statues
            var puzzleGo = new GameObject("Guardian Puzzle");
            puzzleGo.transform.SetParent(parent, false);
            var puzzle = puzzleGo.AddComponent<GuardianPuzzle>();
            var statues = new GuardianStatue[4];
            for (int e = 0; e < 4; e++) statues[e] = BuildGuardian(parent, e, P, stoneMat, moteMat);
            puzzle.statues = statues;
            puzzle.correctOrder = new[] { 0, 1, 2, 3 };
            puzzle.centerLight = centerLight;
            puzzle.centerBurst = burst;
            puzzle.centerCrystal = crystal.transform;

            // key
            var key = BuildKey(parent, P + Vector3.up * 3.0f);
            puzzle.keyObject = key;

            // inscription stone at the entrance
            Vector2 insXZ = PlazaXZ + new Vector2(4.2f, -PlazaRadius + 1.2f);
            Vector3 insPos = OnGround(insXZ);
            var ins = new GameObject("Ancient Inscription");
            ins.transform.SetParent(parent, false);
            ins.transform.position = insPos;
            float insYaw = Mathf.Atan2(PathPts[PathPts.Length - 1].x - insXZ.x, PathPts[PathPts.Length - 1].y - 6f - insXZ.y) * Mathf.Rad2Deg;
            ins.transform.rotation = Quaternion.Euler(0, insYaw, 0);
            var slab = Primitive(PrimitiveType.Cube, "Slab", ins.transform, insPos + Vector3.up * 1.05f, new Vector3(1.7f, 2.1f, 0.38f), stoneMat);
            slab.transform.rotation = ins.transform.rotation * Quaternion.Euler(-6f, 0, 0);
            var bc = ins.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1.05f, 0); bc.size = new Vector3(1.8f, 2.2f, 0.6f);
            for (int e = 0; e < 4; e++)
            {
                var rt = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + UIRes.ElementRunes[e] + ".png");
                var rm = Transparent("FX_InscriptionRune_" + e, rt, new Color(0.55f, 1f, 0.95f, 0.9f), true);
                var q = Primitive(PrimitiveType.Quad, "Rune", slab.transform, Vector3.zero, Vector3.one, rm);
                q.transform.localPosition = new Vector3(-0.3f + (e % 2) * 0.6f, 0.2f - (e / 2) * 0.42f, 0.51f);
                q.transform.localRotation = Quaternion.Euler(0, 180, 0);
                q.transform.localScale = new Vector3(0.3f / 1.7f, 0.3f / 2.1f, 1f);
            }
            var note = ins.AddComponent<ReadableNote>();
            note.displayName = "Ancient Inscription";
            note.verb = "Read";
            PointLight("InscriptionLight", ins.transform, insPos + ins.transform.forward * 1.2f + Vector3.up * 1.6f, new Color(0.5f, 1f, 0.95f), 1.6f, 5f);
            Marker(ins.transform, insPos + Vector3.up * 2.9f, "marker", 0.3f, new Color(0.5f, 1f, 0.95f));
            refs.inscription = ins.transform;

            // plaza trigger
            var area = new GameObject("GladeArea");
            area.transform.SetParent(parent, false);
            area.transform.position = P + Vector3.up;
            area.layer = 2;
            var sc = area.AddComponent<SphereCollider>();
            sc.isTrigger = true; sc.radius = PlazaRadius + 1f;
            var at = area.AddComponent<AreaTrigger>();
            at.areaName = "Glade of the Four Guardians";
            at.questEvent = "plaza_reached";
            refs.area = area.transform;

            // soft light over the whole glade so the guardians read clearly
            PointLight("GladeLight", parent, P + Vector3.up * 9f, new Color(0.85f, 0.95f, 1f), 2.6f, 34f);
            refs.portal = BuildFinalPortal(parent, key);
            return refs;
        }

        static GuardianStatue BuildGuardian(Transform parent, int e, Vector3 P, Material stoneMat, Material moteMat)
        {
            float a = StatueAngles[e] * Mathf.Deg2Rad;
            Vector2 xz = PlazaXZ + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 9.5f;
            Vector3 pos = OnGround(xz);
            Vector3 toCenter = (P - pos); toCenter.y = 0; toCenter.Normalize();
            float yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
            Color col = UIRes.ElementColors[e];

            var root = new GameObject("Guardian - " + UIRes.ElementNames[e]);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);

            var ped = Primitive(PrimitiveType.Cube, "Pedestal", root.transform, pos + Vector3.up * 0.35f, new Vector3(2.3f, 0.7f, 2.3f), stoneMat);
            ped.transform.rotation = root.transform.rotation;
            var statue = PlaceModel(StatueModels[e], StatueNames[e], root.transform, pos + Vector3.up * 0.7f, yaw, StatueHeights[e], Fit.Height, 3.8f, true, false, GuardianDefs.ModelEuler[e]);
            GuardianDefs.ApplyMaterial(statue, e);

            // rune carved on the front of the pedestal (faces the center)
            var runeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + UIRes.ElementRunes[e] + ".png");
            var runeMat = Transparent("FX_Rune_" + UIRes.ElementNames[e], runeTex, col * 0.4f, false);
            var rune = Primitive(PrimitiveType.Quad, "Rune", root.transform, pos + toCenter * 1.165f + Vector3.up * 0.36f, new Vector3(0.55f, 0.55f, 1f), runeMat);
            rune.transform.rotation = Quaternion.LookRotation(-toCenter);

            // element crystals on the front corners of the pedestal
            var glow = new List<Renderer> { rune.GetComponent<Renderer>() };
            Vector3 right = Vector3.Cross(Vector3.up, toCenter);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 cp = pos + toCenter * 0.75f + right * (0.75f * s) + Vector3.up * 0.7f;
                var c = PlaceModel(StatueCrystals[e], "Crystal", root.transform, cp, Rand(0, 360), 0.65f, Fit.Height, 0.9f, true, false);
                FixCrystalMaterials(c, CR_URP);
                foreach (var r in c.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null) mats[i] = EmissiveCopy(mats[i], "Glow_" + UIRes.ElementNames[e] + "_" + mats[i].name.Replace(" ", "_"));
                    r.sharedMaterials = mats;
                    glow.Add(r);
                }
            }

            var light = PointLight("GuardianLight", root.transform, pos + toCenter * 1.4f + Vector3.up * 1.6f, col, 0.15f, 7f);
            PointLight("Uplight", root.transform, pos + toCenter * 2.4f + Vector3.up * 0.5f, new Color(1f, 0.95f, 0.86f), 2.4f, 7f);

            // big floating element symbol above the guardian
            var sbnd = RendererBounds(statue);
            var fr = new GameObject("FloatingRune");
            fr.transform.SetParent(root.transform, false);
            fr.transform.position = new Vector3(pos.x, sbnd.max.y + 0.9f, pos.z);
            fr.transform.localScale = Vector3.one * 0.36f;
            fr.layer = 2;
            var frGlow = new GameObject("Glow");
            frGlow.transform.SetParent(fr.transform, false);
            frGlow.transform.localPosition = new Vector3(0, 0, 0.02f);
            frGlow.transform.localScale = Vector3.one * 1.9f;
            var gsr = frGlow.AddComponent<SpriteRenderer>();
            gsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "glow.png");
            gsr.color = new Color(col.r, col.g, col.b, 0.55f);
            var frIcon = new GameObject("Symbol");
            frIcon.transform.SetParent(fr.transform, false);
            var rsr = frIcon.AddComponent<SpriteRenderer>();
            rsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + UIRes.ElementRunes[e] + ".png");
            rsr.color = new Color(col.r, col.g, col.b, 0.6f);
            rsr.sortingOrder = 1;
            var fm = fr.AddComponent<FloatingMarker>();
            fm.bobHeight = 0.15f; fm.maxVisibleDistance = 120f;
            var sparks = Particles("Sparkles", root.transform, pos + Vector3.up * 1.6f, moteMat, col, Color.white,
                12f, 2.5f, 0.6f, 0.16f, 80, ParticleSystemShapeType.Box, new Vector3(1.8f, 2.4f, 1.8f), 0.6f, -0.02f, false);

            var bc = root.AddComponent<BoxCollider>();
            var sb = RendererBounds(statue);
            float top = Mathf.Max(sb.max.y - pos.y, 1.2f);
            bc.center = new Vector3(0, top * 0.5f, 0);
            bc.size = new Vector3(2.4f, top, 2.4f);

            var g = root.AddComponent<GuardianStatue>();
            g.element = e;
            g.displayName = StatueNames[e];
            g.verb = "Activate Guardian";
            g.glowRenderers = glow.ToArray();
            g.glowLight = light;
            g.sparkles = sparks;
            g.model = statue.transform;
            g.floatingRune = rsr;
            return g;
        }

        static LevelKey BuildKey(Transform parent, Vector3 pos)
        {
            var gold = Lit("Key_Gold", new Color(1f, 0.78f, 0.32f), new Color(0.5f, 0.35f, 0.08f), 0.8f, 1f);
            var gem = Lit("Key_Gem", new Color(0.5f, 1f, 0.95f), new Color(0.6f, 2.4f, 2.2f), 0.9f);
            var root = new GameObject("Guardian Key");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localScale = Vector3.one * 1.4f;
            Vector3 ringC = new Vector3(-0.3f, 0, 0);
            int segs = 16;
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                var seg = Primitive(PrimitiveType.Cylinder, "Ring", model, Vector3.zero, new Vector3(0.05f, 0.036f, 0.05f), gold);
                seg.transform.localPosition = ringC + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.15f;
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0));
            }
            var g = Primitive(PrimitiveType.Sphere, "Gem", model, Vector3.zero, Vector3.one * 0.12f, gem);
            g.transform.localPosition = ringC;
            var shaft = Primitive(PrimitiveType.Cylinder, "Shaft", model, Vector3.zero, new Vector3(0.045f, 0.32f, 0.045f), gold);
            shaft.transform.localPosition = new Vector3(0.17f, 0, 0);
            shaft.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var t1 = Primitive(PrimitiveType.Cube, "Tooth", model, Vector3.zero, new Vector3(0.045f, 0.13f, 0.035f), gold);
            t1.transform.localPosition = new Vector3(0.38f, -0.08f, 0);
            var t2 = Primitive(PrimitiveType.Cube, "Tooth", model, Vector3.zero, new Vector3(0.045f, 0.09f, 0.035f), gold);
            t2.transform.localPosition = new Vector3(0.46f, -0.06f, 0);
            PointLight("KeyLight", root.transform, pos, new Color(1f, 0.8f, 0.4f), 2.2f, 5f);
            var bc = root.AddComponent<BoxCollider>();
            bc.size = new Vector3(1.4f, 0.8f, 0.8f);
            var key = root.AddComponent<LevelKey>();
            key.displayName = "Key of the Four Guardians";
            key.verb = "Take";
            root.SetActive(false);
            return key;
        }

        /// <summary>Exit gate: two standing stones with a capstone, golden portal inside, in an open meadow.</summary>
        static Transform BuildFinalPortal(Transform parent, LevelKey key)
        {
            Vector3 F = OnGround(PortalXZ);
            var root = new GameObject("Exit Portal");
            root.transform.SetParent(parent, false);
            root.transform.position = F;
            var stone = AssetDatabase.LoadAssetAtPath<Material>(H + "Materials/Rock01A.mat");
            if (stone == null) stone = Lit("Glade_Stone", new Color(0.55f, 0.55f, 0.52f), Color.black, 0.15f);
            float h = 5.6f, gap = 3.6f;
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var pillar = Primitive(PrimitiveType.Cube, "Standing Stone", root.transform, F + new Vector3(sgn * (gap * 0.5f + 0.75f), h * 0.5f - 0.3f, 0), new Vector3(1.5f, h, 1.3f), stone, true);
                pillar.transform.rotation = Quaternion.Euler(Rand(-3, 3), Rand(-8, 8), sgn * -2.5f);
            }
            var cap = Primitive(PrimitiveType.Cube, "Capstone", root.transform, F + new Vector3(0, h - 0.05f, 0), new Vector3(gap + 3.6f, 1.1f, 1.7f), stone, true);
            cap.transform.rotation = Quaternion.Euler(0, Rand(-4, 4), 1.5f);
            var rockA = AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Rock01.prefab");
            for (int i = 0; i < 4; i++)
            {
                var r = PlacePrefab(rockA, root.transform, F + new Vector3((i < 2 ? -1 : 1) * Rand(3.2f, 4.5f), -0.3f, Rand(-1.5f, 1.5f)), Rand(0, 360), Rand(0.5f, 0.9f));
                if (r != null && r.GetComponentInChildren<Collider>() == null) r.AddComponent<BoxCollider>();
            }
            // little crystals growing at the feet of the stones
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var c = PlaceModel(CR + "Prefabs/Prefabs 1K/Amethyst 1k/Amethyst Cluster A 1k.prefab", "Crystal", root.transform, F + new Vector3(sgn * (gap * 0.5f + 1.9f), 0, 0.9f), Rand(0, 360), 0.8f, Fit.Height, 1.2f, true, false);
                FixCrystalMaterials(c, CR_URP);
            }

            Vector3 center = F + Vector3.up * 2.45f;
            float pw = gap * 0.95f, ph = h - 1.15f;
            var swirlTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "portal_swirl.png");
            var glowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "glow.png");
            var swirlMat = Transparent("FX_ExitPortal", swirlTex, new Color(1f, 0.82f, 0.45f, 1f), true);
            var glowMat = Transparent("FX_ExitGlow", glowTex, new Color(0.6f, 1f, 0.95f, 0.8f), true);
            var visual = new GameObject("PortalVisual").transform;
            visual.SetParent(root.transform, false);
            visual.position = center;
            visual.rotation = Quaternion.identity;
            Primitive(PrimitiveType.Quad, "Glow", visual, center, new Vector3(pw * 1.35f, ph * 1.2f, 1), glowMat);
            var swirl = Primitive(PrimitiveType.Quad, "Swirl", visual, center + Vector3.back * 0.05f, new Vector3(pw, ph, 1), swirlMat);
            var sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "sparkle.png");
            var moteMat = Transparent("FX_Mote", sparkTex, Color.white, true, true);
            Particles("Motes", visual, center, moteMat, new Color(1f, 0.85f, 0.5f), new Color(0.6f, 1f, 0.95f),
                14f, 3f, 0.4f, 0.14f, 80, ParticleSystemShapeType.Box, new Vector3(pw, ph, 0.8f), 0.5f);
            var light = PointLight("PortalLight", root.transform, center + Vector3.back * 1.5f, new Color(1f, 0.85f, 0.55f), 8f, 14f);

            var fp = root.AddComponent<FinalPortal>();
            var trig = root.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0, 2.45f, 0);
            trig.size = new Vector3(pw, ph, 1.6f);
            root.layer = 2;
            fp.visual = visual;
            fp.swirl = swirl.transform;
            fp.portalLight = light;
            fp.enterTrigger = trig;
            key.portal = fp;
            return root.transform;
        }

        // =====================================================================================
        // Forest scatter
        // =====================================================================================
        static void BuildForest(Transform env)
        {
            var forest = new GameObject("--- FOREST ---").transform;
            forest.SetParent(env, false);
            var trees = new[] { AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Tree01A.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Tree01B.prefab") };
            var bush = AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Bush01.prefab");
            var grasses = new[] { AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Grass01A.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Grass01B.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Grass01C.prefab") };
            var flowers = new[] { AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Flower01A.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Flower01B.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Flowers01A.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Flowers01B.prefab") };
            var rocks = new[] { AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Rock01.prefab"), AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Rock02.prefab") };
            var pebbles = AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Pebbles01.prefab");
            var mountain = AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/Mountain01.prefab");

            Transform G(string n) { var t = new GameObject(n).transform; t.SetParent(forest, false); return t; }
            var tTrees = G("Trees"); var tBush = G("Bushes"); var tGrass = G("Grass"); var tFlow = G("Flowers"); var tRock = G("Rocks"); var tMount = G("Mountains");

            bool Free(Vector2 p, float minDist)
            {
                foreach (var s in _treeSpots) if ((s - p).sqrMagnitude < minDist * minDist) return false;
                return true;
            }
            bool NearSpecial(Vector2 p, float r) =>
                Vector2.Distance(p, CampXZ) < 11f + r || Vector2.Distance(p, PlazaXZ) < PlazaRadius + 3f + r ||
                Vector2.Distance(p, SpawnXZ) < 6f + r || Vector2.Distance(p, PortalXZ) < 12f + r || Mathf.Abs(p.y - GateXZ.y) < 3f && Mathf.Abs(p.x - GateXZ.x) < 8f + r;

            // big tree the player wakes up under
            if (trees[1] != null)
            {
                var wake = PlacePrefab(trees[1], tTrees, OnGround(SpawnXZ + new Vector2(-2.5f, -3.5f), -0.2f), 40f, 1.5f);
                _treeSpots.Add(SpawnXZ + new Vector2(-2.5f, -3.5f));
            }

            int placed = 0;
            for (int i = 0; i < 9000 && placed < 340; i++)
            {
                var p = new Vector2(Rand(-150, 150), Rand(-60, 240));
                float pd = PlayDist(p);
                if (pd < 2.5f || NearSpecial(p, 0f)) continue;
                float prob = pd < 22f ? 0.95f : pd < 50f ? 0.55f : 0.25f;
                if (_rng.NextDouble() > prob) continue;
                if (!Free(p, pd < 22f ? 4.2f : 6f)) continue;
                var t = trees[_rng.Next(2)];
                if (t == null) continue;
                PlacePrefab(t, tTrees, OnGround(p, -0.15f), Rand(0, 360), Rand(0.85f, 1.35f));
                _treeSpots.Add(p);
                placed++;
            }

            for (int i = 0, n = 0; i < 3000 && n < 130; i++)
            {
                var p = new Vector2(Rand(-90, 90), Rand(-40, 225));
                float pd = PlayDist(p);
                if (pd < -3f || pd > 18f || DistToPath(p) < 3.2f || NearSpecial(p, -2f)) continue;
                if (bush == null) break;
                PlacePrefab(bush, tBush, OnGround(p, -0.1f), Rand(0, 360), Rand(0.8f, 1.5f)); n++;
            }
            for (int i = 0, n = 0; i < 6000 && n < 900; i++)
            {
                var p = new Vector2(Rand(-80, 80), Rand(-35, 222));
                float pd = PlayDist(p);
                if (pd < -9f || pd > 12f || DistToPath(p) < 1.8f) continue;
                if (Vector2.Distance(p, PlazaXZ) < PlazaRadius - 1f || Vector2.Distance(p, CampXZ) < 4f) continue;
                var g = grasses[_rng.Next(3)];
                if (g == null) continue;
                PlacePrefab(g, tGrass, OnGround(p, -0.05f), Rand(0, 360), Rand(0.8f, 1.35f)); n++;
            }
            for (int i = 0, n = 0; i < 4000 && n < 280; i++)
            {
                var p = new Vector2(Rand(-80, 80), Rand(-35, 222));
                float pd = PlayDist(p);
                if (pd < -8f || pd > 10f || DistToPath(p) < 2.2f) continue;
                if (Vector2.Distance(p, PlazaXZ) < PlazaRadius - 1f || Vector2.Distance(p, CampXZ) < 5f) continue;
                var f = flowers[_rng.Next(flowers.Length)];
                if (f == null) continue;
                PlacePrefab(f, tFlow, OnGround(p, -0.03f), Rand(0, 360), Rand(0.8f, 1.3f)); n++;
            }
            for (int i = 0, n = 0; i < 2000 && n < 70; i++)
            {
                var p = new Vector2(Rand(-120, 120), Rand(-50, 235));
                float pd = PlayDist(p);
                if (pd < 1.5f || pd > 45f || NearSpecial(p, 2f)) continue;
                var r = rocks[_rng.Next(2)];
                if (r == null) continue;
                PlacePrefab(r, tRock, OnGround(p, -0.3f), Rand(0, 360), Rand(0.6f, 2.2f)); n++;
            }
            for (int i = 0, n = 0; i < 2000 && n < 70; i++)
            {
                var p = new Vector2(Rand(-60, 60), Rand(-20, 220));
                float dp = DistToPath(p);
                if (dp < 2.2f || dp > 4.5f || pebbles == null) continue;
                PlacePrefab(pebbles, tRock, OnGround(p, -0.02f), Rand(0, 360), Rand(0.6f, 1.2f)); n++;
            }
            if (mountain != null)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i / 12f * Mathf.PI * 2f + Rand(-0.1f, 0.1f);
                    Vector3 p = new Vector3(Mathf.Cos(a) * 200f, -4f, 90f + Mathf.Sin(a) * 210f);
                    PlaceModel(H + "Prefabs/Mountain01.prefab", "Mountain", tMount, p, Rand(0, 360), Rand(70f, 115f), Fit.Height, 0f, false, false);
                }
            }
        }

        static void BuildBoundaries(Transform env, float gateWidth)
        {
            var b = new GameObject("--- INVISIBLE WALLS ---").transform;
            b.SetParent(env, false);
            void Wall(string n, Vector3 center, Vector3 size)
            {
                var w = new GameObject(n);
                w.transform.SetParent(b, false);
                w.transform.position = center;
                var bc = w.AddComponent<BoxCollider>();
                bc.size = size;
            }
            float minX = TerrainPos.x + 2f, maxX = TerrainPos.x + TerrainSize - 2f;
            float minZ = TerrainPos.z + 2f, maxZ = TerrainPos.z + TerrainSize - 2f;
            Wall("West", new Vector3(minX, 40, (minZ + maxZ) * 0.5f), new Vector3(1, 140, TerrainSize));
            Wall("East", new Vector3(maxX, 40, (minZ + maxZ) * 0.5f), new Vector3(1, 140, TerrainSize));
            Wall("South", new Vector3(0, 40, minZ), new Vector3(TerrainSize, 140, 1));
            Wall("North", new Vector3(0, 40, PortalXZ.y + 26f), new Vector3(TerrainSize, 140, 1));
            // the gate splits the forest in two: walls on both sides of the arch
            float half = gateWidth * 0.5f + 0.3f;
            float leftLen = (GateXZ.x - half) - minX, rightLen = maxX - (GateXZ.x + half);
            Wall("GateWall_Left", new Vector3(minX + leftLen * 0.5f, 40, GateXZ.y), new Vector3(leftLen, 140, 2));
            Wall("GateWall_Right", new Vector3(GateXZ.x + half + rightLen * 0.5f, 40, GateXZ.y), new Vector3(rightLen, 140, 2));
        }

        // =====================================================================================
        // Player, cameras, managers
        // =====================================================================================
        static void BuildGameSystems(CampRefs camp, GateRefs gate, PlazaRefs plaza)
        {
            var sys = new GameObject("--- GAME ---").transform;

            // spawn point
            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.SetParent(sys, false);
            spawn.position = OnGround(SpawnXZ, 0.1f);
            var toPath = PathPts[2] - SpawnXZ;
            spawn.rotation = Quaternion.Euler(0, Mathf.Atan2(toPath.x, toPath.y) * Mathf.Rad2Deg, 0);

            // player
            var player = new GameObject("Player");
            player.transform.SetParent(sys, false);
            player.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            player.layer = 2;
            player.tag = "Player";
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.32f; cc.center = new Vector3(0, 0.875f, 0);
            cc.slopeLimit = 45f; cc.stepOffset = 0.45f; cc.skinWidth = 0.04f;
            var camGo = new GameObject("PlayerCamera");
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0, 1.62f, 0);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 700f; cam.fieldOfView = 72f;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            data.volumeLayerMask = (1 << 0) | (1 << 2);
            camGo.AddComponent<CameraShake>();
            var lanternGo = new GameObject("Lantern");
            lanternGo.transform.SetParent(camGo.transform, false);
            lanternGo.transform.localPosition = new Vector3(0.25f, -0.25f, 0.2f);
            var lantern = lanternGo.AddComponent<Light>();
            lantern.type = LightType.Spot;
            lantern.range = 20f; lantern.spotAngle = 75f; lantern.innerSpotAngle = 40f;
            lantern.intensity = 6f; lantern.color = new Color(1f, 0.84f, 0.6f);
            lantern.shadows = LightShadows.None;
            lantern.enabled = false;

            var fpc = player.AddComponent<FirstPersonController>();
            fpc.cameraRoot = camGo.transform; fpc.playerCamera = cam;
            var inter = player.AddComponent<PlayerInteractor>();
            inter.cam = cam;
            var pl = player.AddComponent<PlayerLantern>();
            pl.lanternLight = lantern;
            player.AddComponent<Health>();
            camGo.SetActive(false); // the menu camera is used first

            // menu camera orbiting the camp fire
            var menuGo = new GameObject("MenuCamera");
            menuGo.transform.SetParent(sys, false);
            menuGo.tag = "MainCamera";
            var mcam = menuGo.AddComponent<Camera>();
            mcam.fieldOfView = 50f; mcam.farClipPlane = 700f;
            menuGo.AddComponent<AudioListener>();
            var mdata = mcam.GetUniversalAdditionalCameraData();
            mdata.renderPostProcessing = true;
            mdata.antialiasing = AntialiasingMode.None;
            mdata.volumeLayerMask = (1 << 0) | (1 << 2);
            var orbit = menuGo.AddComponent<MenuCameraOrbit>();
            orbit.center = OnGround(CampXZ);
            orbit.radius = 15f; orbit.height = 5.5f; orbit.speed = 2.5f;
            menuGo.transform.position = orbit.center + new Vector3(-15f, 5.5f, 0f);
            menuGo.transform.LookAt(orbit.center + Vector3.up * 1.5f);

            // managers
            var mgr = new GameObject("_GameManagers");
            mgr.transform.SetParent(sys, false);
            var gm = mgr.AddComponent<GameManager>();
            gm.player = fpc; gm.playerSpawn = spawn; gm.menuCamera = mcam;
            var qm = mgr.AddComponent<QuestManager>();
            qm.campTarget = camp.center;
            qm.gateTarget = gate.root;
            qm.plazaTarget = plaza.area;
            qm.inscriptionTarget = plaza.inscription;
            qm.centerTarget = plaza.center;
            qm.portalTarget = plaza.portal;
            mgr.AddComponent<Inventory>();
            mgr.AddComponent<AudioManager>();
            var map = mgr.AddComponent<MapCapture>();
            map.center = new Vector3(0, 0, 95);
            map.size = new Vector2(180, 230);
            mgr.AddComponent<GameUI>();
        }

        /// <summary>Puts Level 1 right after the main menu scene (or first if there is none); other scenes keep their state.</summary>
        static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) list.Add(s);
            int menu = list.FindIndex(s => System.IO.Path.GetFileNameWithoutExtension(s.path) == GameManager.MenuScene);
            list.Insert(menu >= 0 ? menu + 1 : 0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
