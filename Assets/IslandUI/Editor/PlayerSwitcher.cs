using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Use Team Character in Level 2
//   Turns off the first-person Player and puts the team's character + third-person camera in its place,
//   wired to our HUD, notes, puzzle (E to interact), water hazard, pause and footsteps.
// Tools > Island UI > Use First-Person Player in Level 2
//   Switches back. Nothing is deleted, so you can flip between the two any time.
public static class PlayerSwitcher
{
    const string Level2 = "Assets/Scenes/Level2.unity";
    const string CharPrefab = "Assets/Characters/MechanicGirl/MechanicGirl_Player.prefab";
    const string CharShaders = "Assets/Characters/MechanicGirl/Shaders";

    [MenuItem("Tools/Island UI/Use Team Character in Level 2")]
    public static void UseCharacter()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefab);
        if (!prefab) { EditorUtility.DisplayDialog("Team Character", "Run 'Import Team Character' first.", "OK"); return; }
        if (!OpenLevel2()) return;

        // Make sure the character's Shader Graphs are rebuilt (fixes pink materials)
        if (AssetDatabase.IsValidFolder(CharShaders))
            AssetDatabase.ImportAsset(CharShaders, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

        var fps = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
        var bridge = Object.FindAnyObjectByType<ThirdPersonBridge>(FindObjectsInactive.Include);

        // Character
        GameObject ch;
        if (bridge) ch = bridge.gameObject;
        else
        {
            ch = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            ch.name = "Character";
            if (fps) ch.transform.SetPositionAndRotation(fps.transform.position + Vector3.up * 0.1f, Quaternion.Euler(0, fps.transform.eulerAngles.y, 0));
            bridge = ch.AddComponent<ThirdPersonBridge>();
        }
        ch.tag = "Player";
        ch.SetActive(true);

        // Third-person camera
        var camGo = GameObject.Find("Third Person Camera");
        if (!camGo)
        {
            camGo = new GameObject("Third Person Camera");
            camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            var urp = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urp != null) camGo.AddComponent(urp);
            camGo.transform.SetPositionAndRotation(ch.transform.position + ch.transform.rotation * new Vector3(0, 2.5f, -5f), ch.transform.rotation);
        }
        camGo.tag = "MainCamera";
        camGo.SetActive(true);
        if (fps)
        {
            var fpsCam = fps.GetComponentInChildren<Camera>(true);
            if (fpsCam) camGo.GetComponent<Camera>().farClipPlane = fpsCam.farClipPlane;
        }

        var freeLook = camGo.GetComponents<MonoBehaviour>().FirstOrDefault(c => c && c.GetType().Name == "FreeLookCamera")
                       ?? AddByName(camGo, "FreeLookCamera");
        SetRef(freeLook, "target", ch.transform);

        var interactor = camGo.GetComponent<Interactor>() ?? camGo.AddComponent<Interactor>();
        interactor.player = ch.transform;

        var move = ch.GetComponents<MonoBehaviour>().FirstOrDefault(c => c && c.GetType().Name == "CharacterMovement3D");
        SetRef(move, "cameraTransform", camGo.transform);

        bridge.movement = move;
        bridge.freeLookCamera = freeLook;
        if (fps)
        {
            bridge.grassSteps = fps.grassSteps;
            bridge.stoneSteps = fps.stoneSteps;
            bridge.landSound = fps.landSound;
            bridge.stepVolume = fps.stepVolume;
        }
        EditorUtility.SetDirty(bridge);

        foreach (var hz in Object.FindObjectsByType<WaterHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { hz.character = bridge; EditorUtility.SetDirty(hz); }

        if (fps) fps.gameObject.SetActive(false);

        Save();
        Selection.activeGameObject = ch;
        Debug.Log("[PlayerSwitcher] Level 2 now uses the team character (first-person Player is turned off, not deleted).");
    }

    [MenuItem("Tools/Island UI/Use First-Person Player in Level 2")]
    public static void UseFirstPerson()
    {
        if (!OpenLevel2()) return;
        var fps = Object.FindAnyObjectByType<FirstPersonController>(FindObjectsInactive.Include);
        var bridge = Object.FindAnyObjectByType<ThirdPersonBridge>(FindObjectsInactive.Include);
        var camGo = GameObject.Find("Third Person Camera");
        if (fps) fps.gameObject.SetActive(true);
        if (bridge) bridge.gameObject.SetActive(false);
        if (camGo) camGo.SetActive(false);
        Save();
        Debug.Log("[PlayerSwitcher] Level 2 now uses the first-person Player.");
    }

    static bool OpenLevel2()
    {
        if (EditorSceneManager.GetActiveScene().path == Level2) return true;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        EditorSceneManager.OpenScene(Level2, OpenSceneMode.Single);
        return true;
    }

    static void Save()
    {
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static MonoBehaviour AddByName(GameObject go, string typeName)
    {
        var t = System.AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => { try { return a.GetTypes(); } catch { return new System.Type[0]; } })
            .FirstOrDefault(x => x.Name == typeName && typeof(MonoBehaviour).IsAssignableFrom(x));
        return t != null ? (MonoBehaviour)go.AddComponent(t) : null;
    }

    static void SetRef(Object target, string field, Object value)
    {
        if (!target) return;
        var so = new SerializedObject(target);
        var p = so.FindProperty(field);
        if (p != null) { p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
