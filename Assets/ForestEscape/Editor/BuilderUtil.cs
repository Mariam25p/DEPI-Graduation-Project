using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ForestEscape.EditorTools
{
    /// <summary>Helpers used by the Level 1 builder: placing and normalizing models, materials, particles.</summary>
    public static class BuilderUtil
    {
        public const string Root = "Assets/ForestEscape";
        public const string Gen = Root + "/Generated";
        public const string GenMats = Gen + "/Materials";

        public enum Fit { Height, MaxSize }

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogWarning("[ForestEscape] Missing asset: " + path);
            return a;
        }

        public static GameObject Instantiate(GameObject asset, Transform parent, bool unpack)
        {
            if (asset == null) return null;
            var go = PrefabUtility.InstantiatePrefab(asset) as GameObject;
            if (go == null) go = Object.Instantiate(asset);
            if (unpack && PrefabUtility.IsPartOfPrefabInstance(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            if (parent) go.transform.SetParent(parent, true);
            return go;
        }

        public static Bounds RendererBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            bool has = false;
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (!has) b = new Bounds(go.transform.position, Vector3.one * 0.5f);
            return b;
        }

        /// <summary>
        /// Instantiates a model under a new root placed at <paramref name="ground"/>, scales it to a target size
        /// and puts its bottom-center exactly on the root pivot. Works for any source scale (Sketchfab, FBX...).
        /// </summary>
        public static GameObject PlaceModel(string path, string name, Transform parent, Vector3 ground, float yaw, float size, Fit fit,
            float maxDimCap = 0f, bool unpack = true, bool collider = false, Vector3 modelEuler = default)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = ground;
            root.transform.rotation = Quaternion.identity;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject inst;
            if (asset == null)
            {
                Debug.LogWarning("[ForestEscape] Model not found, using a placeholder: " + path);
                inst = GameObject.CreatePrimitive(PrimitiveType.Cube);
                inst.name = "PLACEHOLDER (" + Path.GetFileName(path) + ")";
                Object.DestroyImmediate(inst.GetComponent<Collider>());
            }
            else inst = Instantiate(asset, null, unpack);
            // keep the model's own root rotation/scale (Sketchfab files use it to stand the model upright)
            Quaternion baseRot = inst.transform.localRotation;
            Vector3 baseScale = inst.transform.localScale;
            inst.transform.SetParent(root.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(modelEuler) * baseRot;
            inst.transform.localScale = baseScale;

            var b = RendererBounds(inst);
            float s = fit == Fit.Height ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float k = s > 0.0001f ? size / s : 1f;
            if (maxDimCap > 0f)
            {
                float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * k;
                if (maxDim > maxDimCap) k *= maxDimCap / maxDim;
            }
            inst.transform.localScale = baseScale * k;
            b = RendererBounds(inst);
            inst.transform.position += new Vector3(ground.x - b.center.x, ground.y - b.min.y, ground.z - b.center.z);
            if (collider)
            {
                b = RendererBounds(inst);
                var bc = root.AddComponent<BoxCollider>();
                bc.center = b.center - root.transform.position;
                bc.size = b.size;
            }
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Record(inst);
            return root;
        }

        public static void Record(GameObject go)
        {
            if (go != null && PrefabUtility.IsPartOfPrefabInstance(go))
                PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
        }

        public static GameObject PlacePrefab(GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, null, false);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            Record(go);
            return go;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }

        public static void RemoveColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        public static void AddMeshColliders(GameObject go)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static Light PointLight(string name, Transform parent, Vector3 pos, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ------------------------------------------------------------------ materials
        static Material SaveMat(string name, Material m)
        {
            EnsureFolder(GenMats);
            string path = GenMats + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = m.shader;
                existing.CopyPropertiesFromMaterial(m);
                existing.shaderKeywords = m.shaderKeywords;
                existing.renderQueue = m.renderQueue;
                existing.globalIlluminationFlags = m.globalIlluminationFlags;
                existing.SetOverrideTag("RenderType", m.GetTag("RenderType", false, "Opaque"));
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(m);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static Material Lit(string name, Color color, Color emission, float smooth = 0.35f, float metallic = 0f)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            if (emission.maxColorComponent > 0.001f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            m.enableInstancing = true;
            return SaveMat(name, m);
        }

        public static Material LitTextured(string name, Texture albedo, Texture normal, float smooth, float metallic)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (albedo) m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            return SaveMat(name, m);
        }

        /// <summary>URP Unlit, transparent, double sided. Additive for glows and portals, alpha for decals.</summary>
        public static Material Transparent(string name, Texture tex, Color color, bool additive, bool particles = false)
        {
            var sh = Shader.Find(particles ? "Universal Render Pipeline/Particles/Unlit" : "Universal Render Pipeline/Unlit");
            var m = new Material(sh);
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", additive ? (float)BlendMode.SrcAlpha : (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return SaveMat(name, m);
        }

        /// <summary>Copy of a material with emission switched on so it can glow at runtime.</summary>
        public static Material EmissiveCopy(Material src, string name)
        {
            if (src == null) return null;
            var m = new Material(src);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return SaveMat(name, m);
        }

        // ------------------------------------------------------------------ crystal pack (built-in -> URP materials)
        static Dictionary<string, Material> _urpCrystalMats;
        static string Norm(string s) => s.ToLowerInvariant().Replace(" ", "").Replace("urp", "").Replace("_", "");

        public static void FixCrystalMaterials(GameObject go, string urpMatFolder)
        {
            if (_urpCrystalMats == null)
            {
                _urpCrystalMats = new Dictionary<string, Material>();
                if (AssetDatabase.IsValidFolder(urpMatFolder))
                    foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { urpMatFolder }))
                    {
                        var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                        if (m != null) _urpCrystalMats[Norm(m.name)] = m;
                    }
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline")) continue;
                    if (_urpCrystalMats.TryGetValue(Norm(m.name), out var rep)) { mats[i] = rep; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        public static void ResetCrystalCache() { _urpCrystalMats = null; }

        /// <summary>FBX from Sketchfab: rebuild URP materials from the loose textures folder (name_albedo, name_normal).</summary>
        public static void FixMaterialsFromTextures(GameObject go, string texFolder, string prefix)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string baseName = mats[i].name;
                    var albedo = FindTex(texFolder, baseName + "_albedo");
                    if (albedo == null) continue;
                    var normal = FindTex(texFolder, baseName + "_normal");
                    if (normal != null) MakeNormalMap(normal);
                    bool gold = baseName.ToLowerInvariant().Contains("gold");
                    bool glass = baseName.ToLowerInvariant().Contains("glass");
                    var m = LitTextured(prefix + "_" + baseName.Replace(".", "_"), albedo, normal, glass ? 0.9f : (gold ? 0.65f : 0.35f), gold ? 1f : 0f);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        static Texture2D FindTex(string folder, string name)
        {
            foreach (var ext in new[] { ".jpg", ".png", ".jpeg" })
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + name + ext);
                if (t != null) return t;
            }
            return null;
        }

        static void MakeNormalMap(Texture2D t)
        {
            var path = AssetDatabase.GetAssetPath(t);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ particles
        public static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Material mat, Color c1, Color c2,
            float rate, float life, float speed, float size, int max, ParticleSystemShapeType shape, Vector3 shapeScale,
            float noise = 0f, float gravity = 0f, bool play = true, int burst = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = burst == 0;
            main.playOnAwake = play;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var em = ps.emission;
            em.rateOverTime = rate;
            if (burst > 0) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burst) });

            var sh = ps.shape;
            sh.shapeType = shape;
            sh.scale = shapeScale;
            sh.radius = 1f;
            if (shape == ParticleSystemShapeType.Cone) { sh.angle = 10f; sh.radius = shapeScale.x; sh.scale = Vector3.one; }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            if (noise > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noise;
                n.frequency = 0.35f;
                n.scrollSpeed = 0.2f;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }
    }
}
