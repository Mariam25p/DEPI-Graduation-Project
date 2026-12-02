using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Improve Lake Water
// Gives the lake a detailed mesh (so the shader's waves can move it), bigger slow ripples,
// a soft broken foam line on the shore and richer colors.
public static class LakeWaterTweaks
{
    const string Folder = "Assets/Levels/Level2";
    const string NormalTex = "Assets/Houidisoft technology/Simple water/Resources/Normals 1.png";

    [MenuItem("Tools/Island UI/Improve Lake Water")]
    public static void Improve()
    {
        var water = GameObject.Find("Lake Water");
        if (!water)
        {
            EditorUtility.DisplayDialog("Lake Water", "Open Level2 first (no 'Lake Water' object in this scene).", "OK");
            return;
        }
        var mf = water.GetComponent<MeshFilter>();
        var mr = water.GetComponent<MeshRenderer>();
        float radius = mf.sharedMesh ? mf.sharedMesh.bounds.extents.x : 18f;

        // 1) Detailed disc so vertex waves are visible.
        string meshPath = $"{Folder}/LakeDiscDetailed.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (!mesh)
        {
            mesh = BuildDisc(radius, 36, 144);
            AssetDatabase.CreateAsset(mesh, meshPath);
        }
        Undo.RecordObject(mf, "Improve Lake Water");
        mf.sharedMesh = mesh;

        // 2) Normal map must be imported as a normal map for the ripples to look right.
        var normalImporter = AssetImporter.GetAtPath(NormalTex) as TextureImporter;
        if (normalImporter && normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.wrapMode = TextureWrapMode.Repeat;
            normalImporter.SaveAndReimport();
        }

        // 3) Material settings.
        var m = mr.sharedMaterial;
        Undo.RecordObject(m, "Improve Lake Water");
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTex);
        if (normal && m.HasProperty("_NormalMap")) m.SetTexture("_NormalMap", normal);
        if (m.HasProperty("_FoamNoiseTex")) m.SetTexture("_FoamNoiseTex", FoamNoise());

        // UVs on the lake mesh are world meters / 4.
        Set(m, "_WaveSpeed", 1.1f);
        Set(m, "_WaveStrength", 0.07f);
        Set(m, "_WaveScale", 0.7f);

        Set(m, "_NormalTiling", 1.4f);     // ripples ~3 m wide
        Set(m, "_NormalStrength", 0.45f);
        Set(m, "_NormalSpeed", 0.06f);

        Set(m, "_FresnelPower", 4f);
        Set(m, "_ReflectionStrength", 0.55f);

        Set(m, "_FoamDistance", 0.14f);
        Set(m, "_FoamTiling", 2.5f);
        Set(m, "_FoamSpeed", 0.04f);
        SetColor(m, "_FoamColor", new Color(1f, 1f, 1f, 0.85f));

        Set(m, "_WaterDepth", 0.6f);
        SetColor(m, "_ShallowColor", new Color(0.28f, 0.74f, 0.74f, 0.55f));
        SetColor(m, "_DeepColor", new Color(0.05f, 0.30f, 0.50f, 0.93f));

        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(water.scene);
        Debug.Log("[Island UI] Lake water improved. Save the scene (Ctrl+S).");
    }

    static void Set(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }
    static void SetColor(Material m, string p, Color c) { if (m.HasProperty(p)) m.SetColor(p, c); }

    static Mesh BuildDisc(float radius, int rings, int segments)
    {
        int count = 1 + rings * segments;
        var verts = new Vector3[count];
        var uvs = new Vector2[count];
        var tris = new int[(segments + (rings - 1) * segments * 2) * 3];

        verts[0] = Vector3.zero;
        uvs[0] = Vector2.zero;
        for (int r = 1; r <= rings; r++)
        for (int s = 0; s < segments; s++)
        {
            float a = s / (float)segments * Mathf.PI * 2f;
            var v = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius * r / rings;
            int i = 1 + (r - 1) * segments + s;
            verts[i] = v;
            uvs[i] = new Vector2(v.x, v.z) / 4f;
        }

        int t = 0;
        for (int s = 0; s < segments; s++)
        {
            int a = 1 + s, b = 1 + (s + 1) % segments;
            tris[t++] = 0; tris[t++] = b; tris[t++] = a;
        }
        for (int r = 1; r < rings; r++)
        for (int s = 0; s < segments; s++)
        {
            int a = 1 + (r - 1) * segments + s;
            int b = 1 + (r - 1) * segments + (s + 1) % segments;
            int c = 1 + r * segments + s;
            int d = 1 + r * segments + (s + 1) % segments;
            tris[t++] = a; tris[t++] = b; tris[t++] = c;
            tris[t++] = b; tris[t++] = d; tris[t++] = c;
        }

        var mesh = new Mesh { name = "LakeDiscDetailed" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.up * 1f); // room for waves
        return mesh;
    }

    // Soft, tileable blotchy noise so the shoreline foam breaks into patches.
    static Texture2D FoamNoise()
    {
        string path = $"{Folder}/FoamNoise.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing) return existing;

        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var rnd = new System.Random(7);
        float[] ph = new float[8];
        for (int i = 0; i < ph.Length; i++) ph[i] = (float)rnd.NextDouble() * Mathf.PI * 2f;

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = x / (float)size * Mathf.PI * 2f, v = y / (float)size * Mathf.PI * 2f;
            float n = 0.5f
                + 0.22f * Mathf.Sin(3 * u + 2 * v + ph[0]) * Mathf.Sin(2 * u - 4 * v + ph[1])
                + 0.15f * Mathf.Sin(7 * u - 3 * v + ph[2]) * Mathf.Sin(5 * v + ph[3])
                + 0.10f * Mathf.Sin(11 * u + 9 * v + ph[4])
                + 0.07f * Mathf.Sin(17 * v - 13 * u + ph[5]);
            float f = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.68f, n));
            tex.SetPixel(x, y, new Color(f, f, f, 1f));
        }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp)
        {
            imp.sRGBTexture = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
