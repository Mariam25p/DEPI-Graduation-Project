using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

// Puts things that used to be created/wired only in code into the scenes,
// so they are visible in the Hierarchy and editable in the Inspector.
public static class ShowInScene
{
    static readonly string[] Scenes = { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Level2.unity" };

    [MenuItem("Tools/Island UI/Show Everything In Scenes")]
    public static void Run()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string start = EditorSceneManager.GetActiveScene().path;
        string report = "";

        foreach (var path in Scenes)
        {
            if (!System.IO.File.Exists(path)) { report += $"Missing: {path}\n"; continue; }
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            // 1) UI Sounds object (AudioFX + AudioSource)
            var fx = Object.FindAnyObjectByType<AudioFX>(FindObjectsInactive.Include);
            if (!fx)
            {
                var go = new GameObject("UI Sounds");
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                fx = go.AddComponent<AudioFX>();
                report += $"{scene.name}: added 'UI Sounds'\n";
            }

            // 2) Gem -> HUD wiring visible as an event in the Inspector
            var gem = Object.FindAnyObjectByType<GemPickup>(FindObjectsInactive.Include);
            var hud = Object.FindAnyObjectByType<LevelHUD>(FindObjectsInactive.Include);
            if (gem && hud)
            {
                Undo.RecordObject(gem, "Wire gem");
                for (int i = gem.onCollected.GetPersistentEventCount() - 1; i >= 0; i--)
                    UnityEventTools.RemovePersistentListener(gem.onCollected, i);
                UnityEventTools.AddPersistentListener(gem.onCollected, new UnityAction<string>(hud.OnGemCollected));
                EditorUtility.SetDirty(gem);
                report += $"{scene.name}: Gem 'On Collected' -> LevelHUD.OnGemCollected\n";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        if (!string.IsNullOrEmpty(start)) EditorSceneManager.OpenScene(start, OpenSceneMode.Single);
        Debug.Log("[ShowInScene]\n" + report);
    }
}
