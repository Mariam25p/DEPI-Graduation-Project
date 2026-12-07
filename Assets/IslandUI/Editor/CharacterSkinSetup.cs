using UnityEditor;
using UnityEngine;

// Tools > Island UI > Character Skin Settings
// Creates (or selects) Assets/IslandUI/Resources/CharacterSkinSettings.asset, pointing at the team character.
public static class CharacterSkinSetup
{
    const string AssetPath = "Assets/IslandUI/Resources/CharacterSkinSettings.asset";
    const string PrefabPath = "Assets/Characters/MechanicGirl/MechanicGirl_Player.prefab";

    [MenuItem("Tools/Island UI/Character Skin Settings")]
    public static void Open()
    {
        var s = AssetDatabase.LoadAssetAtPath<CharacterSkinSettings>(AssetPath);
        if (!s)
        {
            if (!AssetDatabase.IsValidFolder("Assets/IslandUI/Resources")) AssetDatabase.CreateFolder("Assets/IslandUI", "Resources");
            s = ScriptableObject.CreateInstance<CharacterSkinSettings>();
            AssetDatabase.CreateAsset(s, AssetPath);
        }
        if (!s.modelPrefab) s.modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!s.modelPrefab) Debug.LogWarning("[CharacterSkin] Character prefab not found at " + PrefabPath + ". Run: git checkout level-2 -- Assets/Characters Assets/Characters.meta");
        EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets();
        Selection.activeObject = s;
        EditorGUIUtility.PingObject(s);
    }
}
