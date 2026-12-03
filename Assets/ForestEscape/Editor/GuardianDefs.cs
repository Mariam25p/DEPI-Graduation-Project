using UnityEditor;
using UnityEngine;

namespace ForestEscape.EditorTools
{
    /// <summary>The four guardian statues: models, names, sizes and orientation fixes. Index = element (0 Wind, 1 Water, 2 Earth, 3 Fire).</summary>
    public static class GuardianDefs
    {
        const string L1 = "Assets/level 1/";
        const string CR = "Assets/Blue Olive Studio/Crystals set/";

        public static readonly string[] Models =
        {
            L1 + "status/treasure-guardian-griffin/source/model.glb",
            L1 + "status/flusspferd_mit_jungem.glb",
            L1 + "status/moai_stylized_hard_surface_stone_head_game_ready (1).glb",
            L1 + "status/lowe.glb",
        };

        public static readonly string[] Names = { "Stone Griffin  (Wind)", "River Mother  (Water)", "Stone Face  (Earth)", "Lion of the Sun  (Fire)" };
        public static readonly float[] Heights = { 3.2f, 2.3f, 2.9f, 2.6f };

        /// <summary>
        /// Rotation applied to each model so that it stands upright and its face looks along +Z.
        /// Sketchfab models all come with different orientations; tweak here if a statue looks wrong, then rebuild.
        /// </summary>
        public static readonly Vector3[] ModelEuler =
        {
            new Vector3(0, 0, 0),     // griffin
            new Vector3(0, -90, 0),   // hippo: modelled facing sideways
            new Vector3(0, 0, 0),     // moai
            new Vector3(0, 0, 0),     // lion
        };

        /// <summary>Optional material that replaces the statue's own (null = keep). The moai gets carved stone.</summary>
        public static readonly string[] MaterialOverride = { null, null, "Assets/Holotna/Mountain/Materials/Rock01A.mat", null };

        public static void ApplyMaterial(GameObject statue, int e)
        {
            var path = MaterialOverride[e];
            if (string.IsNullOrEmpty(path)) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) return;
            foreach (var r in statue.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        public static readonly float[] Angles = { 315f, 135f, 225f, 45f }; // position around the glade
        public static readonly string[] Crystals =
        {
            CR + "Prefabs/Prefabs 1K/Crystal 1k/Crystal Cluster A 1k.prefab",
            CR + "Prefabs/Prefabs 1K/Saphire 1k/Saphire Cluster A 1k.prefab",
            CR + "Prefabs/Prefabs 1K/Emerald 1k/Emerald Cluster A 1k.prefab",
            CR + "Prefabs/Prefabs 1K/Orange citrine 1k/Orange citrine  Cluster A 1k.prefab",
        };
    }

    /// <summary>
    /// The two gates. Entry gate (before the glowing trail): the first model found in Assets/level 1/gate
    /// (drop the downloaded gate there), otherwise the ancient arch. Exit gate (after the glade): the ancient arch.
    /// Opening = (width, height, center height) of the doorway as a fraction of the model's size.
    /// </summary>
    public static class GateDefs
    {
        public const string EntryFolder = "Assets/level 1/gate";
        public const string ArchModel = "Assets/level 1/ancient-arch-3d-model/source/ancient arch 3d model.glb";
        public static readonly Vector3 EntryEuler = Vector3.zero;
        public static readonly Vector3 EntryOpening = new Vector3(0.34f, 0.5f, 0.42f);
        public static readonly Vector3 ArchOpening = new Vector3(0.19f, 0.47f, 0.41f); // measured from the model

        public static string EntryModel(out bool isCustom)
        {
            isCustom = false;
            if (AssetDatabase.IsValidFolder(EntryFolder))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { EntryFolder }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    var lower = p.ToLowerInvariant();
                    if (lower.EndsWith(".glb") || lower.EndsWith(".gltf") || lower.EndsWith(".fbx") || lower.EndsWith(".prefab") || lower.EndsWith(".obj"))
                    {
                        isCustom = true;
                        return p;
                    }
                }
            }
            return ArchModel;
        }
    }
}
