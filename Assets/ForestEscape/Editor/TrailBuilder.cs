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
    /// Menu: Forest Escape > Build Forest Trail
    /// The walk between Level 1 and Mariam's lake level (Level 2): a winding forest trail, the compass pointing
    /// to a stone gate, and the crystal lake shining behind it. Walking through the gate loads Level 2.
    /// Uses the same look as Level 1 (Holotna forest, same sky, fog and post-processing).
    /// </summary>
    public static class TrailBuilder
    {
        const string TrailScenePath = Root + "/Scenes/ForestTrail.unity";
        const string Rest2ScenePath = Root + "/Scenes/" + GameManager.Rest2Scene + ".unity";
        const string L1 = "Assets/level 1/";
        // 1 = the trail from Level 1 to the lake (Level 2); 2 = the forest rest after Level 2, leading to Level 3
        static int _profile = 1;
        static string ScenePath => _profile == 1 ? TrailScenePath : Rest2ScenePath;
        static Vector2 CampXZ => _profile == 1 ? new Vector2(9f, 11f) : new Vector2(-9f, 11f);
        static DayNight _dayNight;
        static RestSequence _rest;
        static readonly List<GameObject> _nightObjects = new List<GameObject>();
        const string UiPath = Root + "/Resources/UI/";
        const string H = "Assets/Holotna/Mountain/";
        const string CR = "Assets/Blue Olive Studio/Crystals set/";
        const string CR_URP = CR + "URP assets/Materials -URP/Materials URP-1K";
        const string WaterMat = "Assets/Houidisoft technology/Simple water/Resources/water material sample.mat";

        // layout (world X/Z, metres). The player walks north (+Z) to the gate; the lake lies behind it.
        // a short walk (~22 m) from the spawn to the arch; the lake lies right behind it
        static readonly Vector2[] PathPts =
        {
            new Vector2(0, -4), new Vector2(1.5f, 6), new Vector2(-1, 14), new Vector2(0, 21),
        };
        static readonly Vector2 SpawnXZ = new Vector2(0, -1);
        static readonly Vector2 GateXZ = new Vector2(0, 23);
        static readonly Vector2 LakeXZ = new Vector2(0, 68);
        const float LakeRadius = 34f;
        const float WaterY = -0.9f;

        static readonly Vector3 TerrainPos = new Vector3(-110, -2, -50);
        const float TerrainSize = 220f, TerrainHeight = 60f;
        static float _gateWidth = 8f;

        static Terrain _terrain;
        static System.Random _rng;
        static readonly List<Vector2> _treeSpots = new List<Vector2>();

        [MenuItem("Forest Escape/Build Forest Trail (Level 1 -> Level 2)", priority = 2)]
        public static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Build Forest Trail",
                "This creates (or rebuilds) Assets/ForestEscape/Scenes/ForestTrail.unity — the walk and night camp from Level 1 to the lake level.\n\nIt does not change Level 1 or Level 2. Continue?",
                "Build", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            _profile = 1;
            try { Build(); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("Forest Escape/Build Forest Rest 2 (Level 2 -> Level 3)", priority = 3)]
        public static void BuildRest2Menu()
        {
            if (!EditorUtility.DisplayDialog("Build Forest Rest 2",
                "This creates (or rebuilds) Assets/ForestEscape/Scenes/" + GameManager.Rest2Scene + ".unity — the night camp after the lake, with the gate to Level 3.\n\nIt does not change Level 1 or Level 2. Continue?",
                "Build", "Cancel")) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            _profile = 2;
            try { Build(); }
            finally { EditorUtility.ClearProgressBar(); _profile = 1; }
        }

        static void Progress(string msg, float p) => EditorUtility.DisplayProgressBar("Building Forest Trail", msg, p);

        public static void Build()
        {
            _rng = new System.Random(_profile == 1 ? 20261204 : 20261205);
            _treeSpots.Clear();
            _nightObjects.Clear();
            ResetCrystalCache();
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Gen);
            EnsureFolder(GenMats);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var env = new GameObject("--- ENVIRONMENT ---").transform;
            Progress("Lighting", 0.05f);
            BuildLighting(env);
            Progress("Terrain", 0.15f);
            BuildTerrain(env);
            Progress("The crystal lake", 0.35f);
            BuildLake(env);
            Progress("Lake gate", 0.45f);
            var gate = BuildGate(env);
            var camp = BuildCampSpot(env);
            BuildNightLights(env);
            var riddle = _profile == 1 ? BuildRiddleStone(env) : null;
            Progress("Forest", 0.6f);
            BuildForest(env);
            BuildWalls(env);
            Progress("Player and game systems", 0.9f);
            BuildGameSystems(gate, riddle, camp);

            Progress("Saving", 0.97f);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            if (_profile == 1) MakeKeyPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[ForestEscape] Scene built: " + ScenePath);
        }

        // ------------------------------------------------------------------ helpers
        static float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        static float Ground(float x, float z) => _terrain == null ? 0f : _terrain.SampleHeight(new Vector3(x, 0, z)) + _terrain.transform.position.y;
        static Vector3 OnGround(Vector2 xz, float lift = 0f) => new Vector3(xz.x, Ground(xz.x, xz.y) + lift, xz.y);

        static float DistToPath(Vector2 p)
        {
            float d = float.MaxValue;
            for (int i = 0; i < PathPts.Length - 1; i++)
            {
                Vector2 a = PathPts[i], ab = PathPts[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
                d = Mathf.Min(d, Vector2.Distance(p, a + ab * t));
            }
            return d;
        }

        /// <summary>Distance outside the walkable trail, gate clearing and lake shore (negative = inside).</summary>
        static float PlayDist(Vector2 p)
        {
            float d = DistToPath(p) - 8f;
            d = Mathf.Min(d, Vector2.Distance(p, SpawnXZ) - 11f);
            d = Mathf.Min(d, Vector2.Distance(p, GateXZ) - 16f);
            d = Mathf.Min(d, Vector2.Distance(p, CampXZ) - 9f);
            d = Mathf.Min(d, Vector2.Distance(p, LakeXZ) - (LakeRadius + 14f));
            return d;
        }

        // ------------------------------------------------------------------ lighting (same as Level 1)
        static void BuildLighting(Transform env)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(env, false);
            sunGo.transform.rotation = Quaternion.Euler(30f, -20f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.9f, 0.76f);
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
            RenderSettings.fogDensity = 0.004f;
            RenderSettings.fogColor = new Color(0.66f, 0.76f, 0.78f);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Gen + "/Level1_PostFX.asset");
            if (profile != null)
            {
                var gv = new GameObject("Global Volume");
                gv.transform.SetParent(env, false);
                var vol = gv.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }
        }

        // ------------------------------------------------------------------ terrain
        static void BuildTerrain(Transform env)
        {
            int res = 257;
            var td = new TerrainData { heightmapResolution = res };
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
                    float hill = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pd / 50f));
                    hh += hill * (6f + 20f * Mathf.PerlinNoise(x * 0.013f + 5.3f, z * 0.013f + 1.7f));
                    hh += hill * (Mathf.PerlinNoise(x * 0.05f + 2f, z * 0.05f) - 0.5f) * 3f;
                    // lake basin: the shore slopes gently down under the water
                    float dl = Vector2.Distance(p, LakeXZ);
                    if (dl < LakeRadius + 8f)
                    {
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LakeRadius + 8f, LakeRadius - 10f, dl));
                        hh = Mathf.Lerp(hh, -0.5f, k);
                    }
                    float edge = Mathf.Min(Mathf.Min(xi, res - 1 - xi), Mathf.Min(zi, res - 1 - zi)) / (float)(res - 1) * TerrainSize;
                    if (edge < 36f) hh += Mathf.Pow(1f - edge / 36f, 2f) * 18f;
                    h[zi, xi] = Mathf.Clamp01((hh + 2f) / TerrainHeight); // +2: terrain sits at y = -4 so the lake bed can go below 0
                }
            td.SetHeights(0, 0, h);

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
                        float noise = Mathf.PerlinNoise(x * 0.3f, z * 0.3f);
                        float dp = z < GateXZ.y + 2f ? DistToPath(p) : 99f;
                        float dirt = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.4f + noise * 0.8f, 3.2f + noise, dp));
                        float dl = Vector2.Distance(p, LakeXZ);
                        float shore = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LakeRadius - 2f, LakeRadius + 6f, dl));
                        float rock = Mathf.Max(shore * 0.7f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 36f, td.GetSteepness(u, v))));
                        float grass = Mathf.Max(0f, 1f - dirt - rock);
                        float sum = grass + rock + dirt + 0.0001f;
                        a[zi, xi, 0] = grass / sum; a[zi, xi, 1] = rock / sum; a[zi, xi, 2] = dirt / sum;
                    }
                td.SetAlphamaps(0, 0, a);
            }
            string tdPath = Gen + (_profile == 1 ? "/ForestTrail_Terrain.asset" : "/ForestRest2_Terrain.asset");
            AssetDatabase.DeleteAsset(tdPath);
            AssetDatabase.CreateAsset(td, tdPath);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain";
            go.transform.SetParent(env, false);
            go.transform.position = TerrainPos + Vector3.down * 2f;
            _terrain = go.GetComponent<Terrain>();
            var lit = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/Level1_TerrainLit.mat");
            if (lit != null) _terrain.materialTemplate = lit;
            _terrain.drawInstanced = true;
            _terrain.heightmapPixelError = 3f;
            _terrain.basemapDistance = 400f;
        }

        // ------------------------------------------------------------------ lake
        static void BuildLake(Transform env)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(WaterMat);
            if (mat == null) mat = Lit("Trail_Water", new Color(0.18f, 0.45f, 0.55f), Color.black, 0.95f);
            var water = Primitive(PrimitiveType.Plane, "Crystal Lake", env, new Vector3(LakeXZ.x, WaterY, LakeXZ.y), new Vector3(13f, 1f, 13f), mat);
            water.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            // a few crystals glittering on the far shore, like a hint of what waits in Level 2
            for (int i = 0; i < 6; i++)
            {
                float ang = Mathf.Lerp(-60f, 60f, i / 5f) * Mathf.Deg2Rad;
                var p = LakeXZ + new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * (LakeRadius + 3f);
                var c = PlaceModel(CR + "Prefabs/Prefabs 1K/Saphire 1k/Saphire Cluster A 1k.prefab", "Shore Crystal", env, OnGround(p), Rand(0, 360), Rand(1.2f, 2.4f), Fit.Height, 3f, true, false);
                FixCrystalMaterials(c, CR_URP);
            }
        }

        // ------------------------------------------------------------------ gate to the lake (Level 1's ancient arch)
        static Transform BuildGate(Transform env)
        {
            Vector3 G = OnGround(GateXZ);
            string gatePath = GateDefs.EntryModel(out bool customGate);
            Vector3 opening = customGate ? GateDefs.EntryOpening : GateDefs.ArchOpening;
            float archH = customGate ? 8.5f : 8f;
            var arch = PlaceModel(gatePath, _profile == 1 ? "Lake Gate" : "Level 3 Gate", env, G, 0f, archH, Fit.Height, 16f, true, false, customGate ? GateDefs.EntryEuler : Vector3.zero);
            arch.transform.rotation = Quaternion.identity;
            var b = RendererBounds(arch);
            float yaw = b.size.z > b.size.x ? 90f : 0f;
            float W = Mathf.Max(b.size.x, b.size.z), D = Mathf.Min(b.size.x, b.size.z);
            archH = b.size.y;
            arch.transform.rotation = Quaternion.Euler(0, yaw, 0);
            _gateWidth = W;

            Vector3 center = G + Vector3.up * (archH * opening.z);
            float pw = W * opening.x, ph = archH * opening.y;
            var portalMat = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/FX_GatePortal.mat");
            if (portalMat == null) portalMat = Transparent("FX_GatePortal", AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "portal_swirl.png"), new Color(1f, 0.82f, 0.45f, 1f), true);
            var glowMat = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/FX_GateGlow.mat");
            if (glowMat == null) glowMat = Transparent("FX_GateGlow", AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "glow.png"), new Color(0.6f, 1f, 0.95f, 0.8f), true);
            var visual = new GameObject("PortalVisual").transform;
            visual.SetParent(arch.transform, false);
            visual.position = center;
            visual.rotation = Quaternion.identity;
            Primitive(PrimitiveType.Quad, "Glow", visual, center, new Vector3(pw * 1.3f, ph * 1.15f, 1), glowMat).transform.rotation = Quaternion.identity;
            var swirl = Primitive(PrimitiveType.Quad, "Swirl", visual, center + Vector3.forward * 0.05f, new Vector3(pw * 1.05f, ph, 1), portalMat);
            swirl.transform.rotation = Quaternion.identity;
            var moteMat = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/FX_Mote.mat");
            if (moteMat == null) moteMat = Transparent("FX_Mote", AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "sparkle.png"), Color.white, true, true);
            Particles("PortalMotes", visual, center, moteMat, new Color(1f, 0.85f, 0.5f), new Color(0.6f, 1f, 0.95f),
                10f, 3f, 0.3f, 0.12f, 60, ParticleSystemShapeType.Box, new Vector3(pw, ph, 0.8f), 0.5f);
            PointLight("PortalLight", visual, center + Vector3.back * 1.5f, new Color(1f, 0.85f, 0.55f), 8f, 14f);

            // solid pillars and lintel around the doorway (same as Level 1)
            float openTop = center.y + ph * 0.5f;
            float pillarW = Mathf.Max(0.5f, (W - pw) * 0.5f);
            Box(arch.transform, "PillarLeft", new Vector3(G.x - pw * 0.5f - pillarW * 0.5f, G.y + archH * 0.5f, G.z), new Vector3(pillarW, archH, D * 0.8f));
            Box(arch.transform, "PillarRight", new Vector3(G.x + pw * 0.5f + pillarW * 0.5f, G.y + archH * 0.5f, G.z), new Vector3(pillarW, archH, D * 0.8f));
            Box(arch.transform, "Lintel", new Vector3(G.x, (openTop + G.y + archH) * 0.5f, G.z), new Vector3(pw + 0.2f, Mathf.Max(0.3f, G.y + archH - openTop), D * 0.8f));

            // walking into the glowing doorway loads the lake level
            var pass = new GameObject("EnterLake");
            pass.transform.SetParent(arch.transform, false);
            pass.transform.position = new Vector3(G.x, G.y + 2f, G.z);
            pass.transform.rotation = Quaternion.identity;
            pass.layer = 2;
            var pbc = pass.AddComponent<BoxCollider>();
            pbc.isTrigger = true;
            pbc.size = new Vector3(pw * 1.1f, 4f, Mathf.Max(2f, D));
            var sg = pass.AddComponent<SceneGate>();
            sg.radius = Mathf.Max(3.2f, pw * 0.75f); // walking up to the glowing doorway is enough
            // sealed until the riddle is solved: no glow, and an invisible door in the opening
            var sealedDoor = new GameObject("SealedDoor");
            sealedDoor.transform.SetParent(arch.transform, false);
            sealedDoor.transform.position = center;
            sealedDoor.transform.rotation = Quaternion.identity;
            var seal = sealedDoor.AddComponent<BoxCollider>();
            seal.size = new Vector3(pw * 1.1f, ph, 0.6f);
            sg.locked = true;
            sg.portalVisual = visual.gameObject;
            sg.blocker = seal;
            _gate = sg;
            sg.sceneName = _profile == 1 ? GameManager.LakeScene : GameManager.Level3Scene;
            sg.swirl = swirl.transform;
            return arch.transform;
        }

        static SceneGate _gate;

        /// <summary>A rune stone in front of the arch. Reading it opens the riddle; the right answer wakes the gate.</summary>
        static Transform BuildRiddleStone(Transform env)
        {
            Vector2 xz = GateXZ + new Vector2(-4.5f, -5.5f);
            Vector3 P = OnGround(xz);
            var root = new GameObject("Riddle Stone");
            root.transform.SetParent(env, false);
            root.transform.position = P;
            Vector3 toSpawn = new Vector3(SpawnXZ.x - xz.x, 0, SpawnXZ.y - xz.y);
            root.transform.rotation = Quaternion.LookRotation(toSpawn.normalized, Vector3.up);
            var stone = AssetDatabase.LoadAssetAtPath<Material>(H + "Materials/Rock01A.mat");
            if (stone == null) stone = Lit("Trail_Stone", new Color(0.55f, 0.55f, 0.52f), Color.black, 0.15f);
            var slab = Primitive(PrimitiveType.Cube, "Slab", root.transform, P + Vector3.up * 0.75f, new Vector3(1.3f, 1.5f, 0.45f), stone, true);
            slab.transform.rotation = root.transform.rotation * Quaternion.Euler(-8f, 0, 0);
            Primitive(PrimitiveType.Cube, "Base", root.transform, P + Vector3.up * 0.12f, new Vector3(1.8f, 0.25f, 1.0f), stone, true).transform.rotation = root.transform.rotation;
            // glowing rune on the face of the stone
            var runeMat = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/FX_GatePortal.mat");
            var rune = Primitive(PrimitiveType.Quad, "Rune", root.transform, Vector3.zero, new Vector3(0.9f, 0.9f, 1f), runeMat);
            rune.transform.position = P + Vector3.up * 0.95f + root.transform.forward * 0.26f;
            rune.transform.rotation = root.transform.rotation * Quaternion.Euler(-8f, 180f, 0);
            PointLight("RuneLight", root.transform, P + Vector3.up * 1.2f + root.transform.forward * 0.8f, new Color(1f, 0.85f, 0.55f), 2.5f, 5f);
            // floating "?" marker like the quest markers in Level 1
            var m = new GameObject("Marker");
            m.transform.SetParent(root.transform, true);
            m.transform.position = P + Vector3.up * 2.4f;
            m.transform.localScale = Vector3.one * 0.45f;
            m.layer = 2;
            var glow = new GameObject("Glow");
            glow.transform.SetParent(m.transform, false);
            glow.transform.localScale = Vector3.one * 1.9f;
            var gsr = glow.AddComponent<SpriteRenderer>();
            gsr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "glow.png");
            gsr.color = new Color(1f, 0.85f, 0.45f, 0.75f);
            var ic = new GameObject("Icon");
            ic.transform.SetParent(m.transform, false);
            var sr = ic.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "marker.png");
            sr.sortingOrder = 1;
            m.AddComponent<FloatingMarker>().hideWhenCloserThan = 1.2f;

            var bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 0.8f, 0);
            bc.size = new Vector3(1.6f, 1.7f, 1.0f);
            var gr = root.AddComponent<GateRiddle>();
            gr.displayName = "Riddle Stone";
            gr.verb = "Read";
            gr.gate = _gate;
            return root.transform;
        }

        static void Box(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ------------------------------------------------------------------ forest scatter
        // ------------------------------------------------------------------ the night camp
        static GameObject _campTent, _campFire;

        static Material GenMat(string name, System.Func<Material> make)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/" + name + ".mat");
            return m != null ? m : make();
        }

        /// <summary>A small clearing beside the trail: a stone ring with firewood, the tent (hidden until pitched) and the fire (unlit).</summary>
        static Transform BuildCampSpot(Transform env)
        {
            Vector3 C = OnGround(CampXZ);
            var camp = new GameObject("Camp Spot").transform;
            camp.SetParent(env, false);
            camp.position = C;
            var glowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "glow.png");
            var sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "sparkle.png");

            // the campfire (wood and stones are always there; the flames come when she lights it)
            var fireModel = PlaceModel(L1 + "camp/campfire.glb", "Campfire", camp, C, 0f, 1.3f, Fit.MaxSize, 0f, true, false);
            var fire = new GameObject("Fire").transform;
            fire.SetParent(camp, false);
            fire.position = C + Vector3.up * 0.25f;
            var flameMat = GenMat("FX_Flame", () => Transparent("FX_Flame", glowTex, Color.white, true, true));
            var emberMat = GenMat("FX_Ember", () => Transparent("FX_Ember", sparkTex, Color.white, true, true));
            var flames = Particles("Flames", fire, fire.position, flameMat, new Color(1f, 0.55f, 0.15f), new Color(1f, 0.82f, 0.35f),
                38f, 0.9f, 1.1f, 0.75f, 80, ParticleSystemShapeType.Cone, new Vector3(0.28f, 1, 1));
            var sol = flames.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.15f));
            flames.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var embers = Particles("Embers", fire, fire.position + Vector3.up * 0.2f, emberMat, new Color(1f, 0.6f, 0.2f), new Color(1f, 0.9f, 0.5f),
                7f, 2.2f, 1.4f, 0.09f, 40, ParticleSystemShapeType.Cone, new Vector3(0.3f, 1, 1), 0.6f, -0.05f);
            embers.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var l = PointLight("FireLight", fire, fire.position + Vector3.up * 0.6f, new Color(1f, 0.58f, 0.25f), 5f, 12f);
            l.shadows = LightShadows.None;
            var ff = l.gameObject.AddComponent<FireFlicker>();
            ff.fireLight = l; ff.baseIntensity = 5f;
            _campFire = fire.gameObject;

            // the tent from the camp, pitched beside the fire
            Vector2 tentXZ = CampXZ + new Vector2(0f, 3.6f);
            float tentYaw = Mathf.Atan2(CampXZ.x - tentXZ.x, CampXZ.y - tentXZ.y) * Mathf.Rad2Deg;
            _campTent = PlaceModel(L1 + "camp/canvas-tent.glb", "Pitched Tent", camp, OnGround(tentXZ), tentYaw, 2.6f, Fit.Height, 4.5f, true, true);
            if (_campTent == null)
            {
                _campTent = new GameObject("Pitched Tent");
                _campTent.transform.SetParent(camp, false);
            }

            // a sleeping bag and a log to sit on, so the clearing reads as a camp spot even in daylight
            PlaceModel(L1 + "camp/sleeping-bag.glb", "Sleeping Bag", camp, OnGround(CampXZ + new Vector2(-2.2f, 1.6f)), 70f, 1.9f, Fit.MaxSize, 0f, true, false);

            // fireflies around the clearing at night
            var flyMat = GenMat("FX_Firefly", () => Transparent("FX_Firefly", glowTex, Color.white, true, true));
            var flies = Particles("Camp Fireflies", camp, C + Vector3.up * 1.4f, flyMat, new Color(0.75f, 1f, 0.45f), new Color(0.45f, 1f, 0.95f),
                9f, 6f, 0.15f, 0.13f, 60, ParticleSystemShapeType.Box, new Vector3(14f, 2.4f, 14f), 0.45f);
            _nightObjects.Add(flies.gameObject);
            return camp;
        }

        /// <summary>Lantern posts along the trail and fireflies: at night the path still glows so she can see around her.</summary>
        static void BuildNightLights(Transform env)
        {
            var root = new GameObject("--- NIGHT LIGHTS ---").transform;
            root.SetParent(env, false);
            var glowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(UiPath + "glow.png");
            var flyMat = GenMat("FX_Firefly", () => Transparent("FX_Firefly", glowTex, Color.white, true, true));
            var lights = new GameObject("Lantern Lights");
            lights.transform.SetParent(root, false);
            int i = 0;
            for (float z = 1f; z < GateXZ.y - 2f; z += 6.5f, i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector2 c = new Vector2(PathX(z) + side * 2.6f, z);
                var lantern = PlaceModel(L1 + "camp/camp-lantern.glb", "Path Lantern", root, OnGround(c), Rand(0, 360), 0.55f, Fit.Height, 0f, true, false);
                float top = lantern != null ? RendererBounds(lantern).center.y : Ground(c.x, c.y) + 0.3f;
                var pl = PointLight("LanternLight", lights.transform, new Vector3(c.x, top + 0.15f, c.y), new Color(1f, 0.72f, 0.38f), 2.6f, 7f);
                pl.shadows = LightShadows.None;
            }
            _nightObjects.Add(lights);
            for (float z = -2f; z < GateXZ.y; z += 9f)
            {
                var ps = Particles("Fireflies", root, OnGround(new Vector2(PathX(z), z), 1.4f), flyMat, new Color(0.75f, 1f, 0.45f), new Color(0.45f, 1f, 0.95f),
                    6f, 6f, 0.15f, 0.12f, 45, ParticleSystemShapeType.Box, new Vector3(12f, 2.4f, 10f), 0.45f);
                _nightObjects.Add(ps.gameObject);
            }
        }

        /// <summary>X of the trail at a given Z.</summary>
        static float PathX(float z)
        {
            for (int i = 0; i < PathPts.Length - 1; i++)
                if (z <= PathPts[i + 1].y)
                    return Mathf.Lerp(PathPts[i].x, PathPts[i + 1].x, Mathf.InverseLerp(PathPts[i].y, PathPts[i + 1].y, z));
            return PathPts[PathPts.Length - 1].x;
        }

        static void BuildForest(Transform env)
        {
            var forest = new GameObject("--- FOREST ---").transform;
            forest.SetParent(env, false);
            GameObject P(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(H + "Prefabs/" + n + ".prefab");
            var trees = new[] { P("Tree01A"), P("Tree01B") };
            var bush = P("Bush01");
            var grasses = new[] { P("Grass01A"), P("Grass01B"), P("Grass01C") };
            var flowers = new[] { P("Flower01A"), P("Flower01B"), P("Flowers01A"), P("Flowers01B") };
            var rocks = new[] { P("Rock01"), P("Rock02") };
            var pebbles = P("Pebbles01");

            bool Free(Vector2 p, float minDist)
            {
                foreach (var s in _treeSpots) if ((s - p).sqrMagnitude < minDist * minDist) return false;
                return true;
            }
            bool Special(Vector2 p, float r) =>
                Vector2.Distance(p, SpawnXZ) < 6f + r || Vector2.Distance(p, GateXZ) < 9f + r || Vector2.Distance(p, CampXZ) < 6.5f + r || Vector2.Distance(p, LakeXZ) < LakeRadius + 4f + r;

            int placed = 0;
            for (int i = 0; i < 8000 && placed < 260; i++)
            {
                var p = new Vector2(Rand(-100, 100), Rand(-45, 160));
                float pd = PlayDist(p);
                if (pd < 2.5f || Special(p, 0f)) continue;
                if (_rng.NextDouble() > (pd < 22f ? 0.95f : pd < 50f ? 0.55f : 0.25f)) continue;
                if (!Free(p, pd < 22f ? 4.2f : 6f)) continue;
                var t = trees[_rng.Next(2)];
                if (t == null) continue;
                PlacePrefab(t, forest, OnGround(p, -0.15f), Rand(0, 360), Rand(0.85f, 1.35f));
                _treeSpots.Add(p);
                placed++;
            }
            for (int i = 0, n = 0; i < 2500 && n < 110 && bush != null; i++)
            {
                var p = new Vector2(Rand(-45, 45), Rand(-25, 30));
                float pd = PlayDist(p);
                if (pd < -3f || pd > 16f || DistToPath(p) < 3.2f || Special(p, -2f) || Vector2.Distance(p, CampXZ) < 6f) continue;
                PlacePrefab(bush, forest, OnGround(p, -0.1f), Rand(0, 360), Rand(0.8f, 1.5f)); n++;
            }
            for (int i = 0, n = 0; i < 5000 && n < 700; i++)
            {
                var p = new Vector2(Rand(-45, 45), Rand(-25, 30));
                float pd = PlayDist(p);
                if (pd < -8f || pd > 12f || DistToPath(p) < 1.8f || Vector2.Distance(p, LakeXZ) < LakeRadius + 2f || Vector2.Distance(p, CampXZ) < 4.5f) continue;
                var g = grasses[_rng.Next(3)];
                if (g != null) { PlacePrefab(g, forest, OnGround(p, -0.05f), Rand(0, 360), Rand(0.8f, 1.35f)); n++; }
            }
            for (int i = 0, n = 0; i < 3000 && n < 240; i++)
            {
                var p = new Vector2(Rand(-45, 45), Rand(-25, 30));
                float pd = PlayDist(p);
                if (pd < -8f || pd > 10f || DistToPath(p) < 2.2f || Vector2.Distance(p, LakeXZ) < LakeRadius + 2f || Vector2.Distance(p, CampXZ) < 4.5f) continue;
                var f = flowers[_rng.Next(flowers.Length)];
                if (f != null) { PlacePrefab(f, forest, OnGround(p, -0.03f), Rand(0, 360), Rand(0.8f, 1.3f)); n++; }
            }
            for (int i = 0, n = 0; i < 1500 && n < 55; i++)
            {
                var p = new Vector2(Rand(-90, 90), Rand(-40, 150));
                float pd = PlayDist(p);
                if (pd < 1.5f || pd > 45f || Special(p, 2f)) continue;
                var r = rocks[_rng.Next(2)];
                if (r != null) { PlacePrefab(r, forest, OnGround(p, -0.3f), Rand(0, 360), Rand(0.6f, 2.2f)); n++; }
            }
            for (int i = 0, n = 0; i < 1500 && n < 50 && pebbles != null; i++)
            {
                var p = new Vector2(Rand(-15, 15), Rand(-6, 20));
                float dp = DistToPath(p);
                if (dp < 2.2f || dp > 4.5f) continue;
                PlacePrefab(pebbles, forest, OnGround(p, -0.02f), Rand(0, 360), Rand(0.6f, 1.2f)); n++;
            }
            if (P("Mountain01") != null)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i / 12f * Mathf.PI * 2f + Rand(-0.1f, 0.1f);
                    Vector3 p = new Vector3(Mathf.Cos(a) * 150f, -4f, 40f + Mathf.Sin(a) * 150f);
                    PlaceModel(H + "Prefabs/Mountain01.prefab", "Mountain", forest, p, Rand(0, 360), Rand(70f, 115f), Fit.Height, 0f, false, false);
                }
            }
        }

        static void BuildWalls(Transform env)
        {
            var b = new GameObject("--- INVISIBLE WALLS ---").transform;
            b.SetParent(env, false);
            void Wall(string n, Vector3 c, Vector3 s)
            {
                var w = new GameObject(n);
                w.transform.SetParent(b, false);
                w.transform.position = c;
                w.AddComponent<BoxCollider>().size = s;
            }
            float minX = TerrainPos.x + 2f, maxX = TerrainPos.x + TerrainSize - 2f, minZ = TerrainPos.z + 2f;
            Wall("West", new Vector3(minX, 40, TerrainPos.z + TerrainSize * 0.5f), new Vector3(1, 140, TerrainSize));
            Wall("East", new Vector3(maxX, 40, TerrainPos.z + TerrainSize * 0.5f), new Vector3(1, 140, TerrainSize));
            Wall("South", new Vector3(0, 40, minZ), new Vector3(TerrainSize, 140, 1));
            // the gate is the only way on: walls left and right of it, and nothing past it
            float half = _gateWidth * 0.5f + 0.3f;
            float leftLen = -half - minX, rightLen = maxX - half;
            Wall("GateWall_Left", new Vector3(minX + leftLen * 0.5f, 40, GateXZ.y), new Vector3(leftLen, 140, 2));
            Wall("GateWall_Right", new Vector3(half + rightLen * 0.5f, 40, GateXZ.y), new Vector3(rightLen, 140, 2));
            Wall("BehindGate", new Vector3(0, 40, GateXZ.y + 3f), new Vector3(TerrainSize, 140, 1));
        }

        // ------------------------------------------------------------------ player & systems (same as Level 1)
        static void BuildGameSystems(Transform gate, Transform riddle, Transform camp)
        {
            var sys = new GameObject("--- GAME ---").transform;
            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.SetParent(sys, false);
            spawn.position = OnGround(SpawnXZ, 0.1f);
            var toPath = GateXZ - SpawnXZ; // face the arch: walking straight ahead leads into the doorway
            spawn.rotation = Quaternion.Euler(0, Mathf.Atan2(toPath.x, toPath.y) * Mathf.Rad2Deg, 0);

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
            player.AddComponent<PlayerInteractor>().cam = cam;
            player.AddComponent<PlayerLantern>().lanternLight = lantern;
            player.AddComponent<Health>();
            camGo.SetActive(false);

            var mgr = new GameObject("_GameManagers");
            mgr.transform.SetParent(sys, false);
            var gm = mgr.AddComponent<GameManager>();
            gm.player = fpc; gm.playerSpawn = spawn;
            gm.wakeUpIntro = false;
            gm.chapterTitle = _profile == 1 ? "The Path to the Lake" : "Night in the Forest";
            gm.chapterSubtitle = _profile == 1 ? "Chapter II" : "Chapter III";
            gm.nextLevelScene = _profile == 1 ? GameManager.LakeScene : GameManager.Level3Scene;
            var qm = mgr.AddComponent<QuestManager>();
            qm.chapter = _profile == 1 ? 2 : 3;
            qm.lakeTarget = gate;
            qm.riddleTarget = riddle;
            qm.campTarget = camp;

            // the evening, the camp and the morning
            var story = new GameObject("RestStory");
            story.transform.SetParent(sys, false);
            _dayNight = story.AddComponent<DayNight>();
            _dayNight.sun = RenderSettings.sun;
            _dayNight.nightObjects = _nightObjects.ToArray();
            _rest = story.AddComponent<RestSequence>();
            _rest.dayNight = _dayNight;
            _rest.walkBeforeDusk = 10f;
            _rest.duskDuration = 8f;
            _rest.campSpot = camp;
            _rest.tent = _campTent;
            _rest.campfireFire = _campFire;
            if (_profile == 2) _rest.gateToOpenAtDawn = _gate;
            if (riddle != null && riddle.TryGetComponent<GateRiddle>(out var gr)) gr.requiresRest = _rest;
            var inv = mgr.AddComponent<Inventory>();
            inv.startingItems = new[] { "map", "compass", "lantern", "backpack", "tent", "key" };
            mgr.AddComponent<AudioManager>();
            var map = mgr.AddComponent<MapCapture>();
            map.center = new Vector3(0, 0, 30);
            map.size = new Vector2(120, 140);
            mgr.AddComponent<GameUI>();
        }

        /// <summary>
        /// Saves the golden key of Level 1 (visual only) as Resources/ForestEscape_Key.prefab.
        /// Level 2 shows it in place of the lake gem, so every level rewards the same kind of key.
        /// </summary>
        [MenuItem("Forest Escape/Tools/Make Key Prefab", priority = 50)]
        public static void MakeKeyPrefab()
        {
            var gold = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/Key_Gold.mat");
            if (gold == null) gold = Lit("Key_Gold", new Color(1f, 0.78f, 0.32f), new Color(0.5f, 0.35f, 0.08f), 0.8f, 1f);
            var gem = AssetDatabase.LoadAssetAtPath<Material>(GenMats + "/Key_Gem.mat");
            if (gem == null) gem = Lit("Key_Gem", new Color(0.5f, 1f, 0.95f), new Color(0.6f, 2.4f, 2.2f), 0.9f);
            var root = new GameObject("ForestEscape_Key");
            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            model.localScale = Vector3.one * 1.4f;
            Vector3 ringC = new Vector3(-0.3f, 0, 0);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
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
            PointLight("KeyLight", root.transform, Vector3.zero, new Color(1f, 0.8f, 0.4f), 2.2f, 5f);
            EnsureFolder(Root + "/Resources");
            PrefabUtility.SaveAsPrefabAsset(root, Root + "/Resources/ForestEscape_Key.prefab");
            Object.DestroyImmediate(root);
        }

        /// <summary>Puts the trail right after Level 1 (before Level 2); other scenes keep their order and state.</summary>
        static void AddToBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path != ScenePath) list.Add(s);
            int l1 = list.FindIndex(s => System.IO.Path.GetFileNameWithoutExtension(s.path) == "Level1");
            int l2 = list.FindIndex(s => System.IO.Path.GetFileNameWithoutExtension(s.path) == GameManager.LakeScene);
            int at = _profile == 1 ? (l1 >= 0 ? l1 + 1 : (l2 >= 0 ? l2 : list.Count)) : (l2 >= 0 ? l2 + 1 : list.Count);
            list.Insert(at, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
