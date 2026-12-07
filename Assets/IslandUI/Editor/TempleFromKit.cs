using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Island UI > Make Temple From Kit
// The Cartoon Temple Building Kit comes as loose pieces + an example scene where they are already put together.
// This takes that ready-made temple from "Example Scene 1", saves it as ONE prefab (Assets/Temple/Temple.prefab),
// and switches the kit's materials to URP so nothing is pink. Then use "Place Temple (Island Outside)".
public static class TempleFromKit
{
    const string KitFolder = "Assets/Cartoon Temple Building Kit";
    const string ExampleScene = KitFolder + "/Scenes/Example Scene 1.unity";
    const string PrefabPath = "Assets/Temple/Temple.prefab";

    [MenuItem("Tools/Island UI/Make Temple From Kit")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(KitFolder) || AssetDatabase.LoadAssetAtPath<SceneAsset>(ExampleScene) == null)
        {
            EditorUtility.DisplayDialog("Temple", "Couldn't find the Cartoon Temple Building Kit example scene.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        int fixedMats = FixMaterials();

        var active = SceneManager.GetActiveScene();
        var example = EditorSceneManager.OpenScene(ExampleScene, OpenSceneMode.Additive);

        var temple = new GameObject("Temple");
        SceneManager.MoveGameObjectToScene(temple, active);
        int pieces = 0;
        foreach (var r in example.GetRootGameObjects())
        {
            if (r.GetComponentInChildren<Camera>(true) || (r.GetComponent<Light>() && !r.GetComponentInChildren<Renderer>(true))) continue;
            if (r.name.ToLower().Contains("reflection") || r.name.ToLower().Contains("post")) continue;
            if (!r.GetComponentInChildren<Renderer>(true)) continue;
            var copy = Object.Instantiate(r);
            copy.name = r.name;
            SceneManager.MoveGameObjectToScene(copy, active);
            copy.transform.SetParent(temple.transform, true);
            pieces++;
        }
        EditorSceneManager.CloseScene(example, true);

        // pivot at the bottom-centre of everything, so it sits on the ground nicely
        var rs = temple.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            Bounds b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            Vector3 pivot = new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (Transform c in temple.transform) c.position -= pivot;
        }
        foreach (var t in temple.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

        if (!AssetDatabase.IsValidFolder("Assets/Temple")) AssetDatabase.CreateFolder("Assets", "Temple");
        PrefabUtility.SaveAsPrefabAsset(temple, PrefabPath);
        Object.DestroyImmediate(temple);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Temple] Temple prefab made from the kit's example scene ({pieces} parts, {fixedMats} materials switched to URP): {PrefabPath}");
        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
    }

    // Built-in "Standard" materials show pink in URP: move them to URP/Lit and keep texture, colour, emission.
    static int FixMaterials()
    {
        var urp = Shader.Find("Universal Render Pipeline/Lit");
        if (!urp) return 0;
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { KitFolder }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (!m || m.shader == urp || m.shader.name.StartsWith("Universal Render Pipeline")) continue;
            Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            Texture emiss = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
            Color emCol = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            Texture normal = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
            m.shader = urp;
            if (main) m.SetTexture("_BaseMap", main);
            m.SetColor("_BaseColor", col);
            if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (emiss || emCol.maxColorComponent > 0.01f)
            {
                if (emiss) m.SetTexture("_EmissionMap", emiss);
                m.SetColor("_EmissionColor", emCol);
                m.EnableKeyword("_EMISSION");
            }
            m.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(m);
            n++;
        }
        AssetDatabase.SaveAssets();
        return n;
    }
}
