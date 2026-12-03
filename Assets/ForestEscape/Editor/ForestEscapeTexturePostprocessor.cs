using System.IO;
using UnityEditor;
using UnityEngine;

namespace ForestEscape.EditorTools
{
    /// <summary>Imports everything in Assets/ForestEscape/Resources/UI as crisp, 9-sliced sprites.</summary>
    public class ForestEscapeTexturePostprocessor : AssetPostprocessor
    {
        const string UiFolder = "Assets/ForestEscape/Resources/UI";

        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(UiFolder + "/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.spritePixelsPerUnit = 100;
            string name = Path.GetFileNameWithoutExtension(p);
            bool world = name == "portal_swirl" || name == "glow" || name == "sparkle" || name == "footprint" || name.StartsWith("rune_") || name == "panel_parchment";
            ti.mipmapEnabled = world;
            ti.spriteBorder = UIRes.Borders.TryGetValue(name, out var b) ? b : Vector4.zero;
        }

        [MenuItem("Forest Escape/Tools/Reimport UI Sprites")]
        public static void ReimportUI()
        {
            if (!AssetDatabase.IsValidFolder(UiFolder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { UiFolder }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }
    }
}
