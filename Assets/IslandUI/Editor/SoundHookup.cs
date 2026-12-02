using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Island UI > Hook Up Sounds
// Run it once in MainMenu and once in Level2. Uses the clips in Assets/Audio/Edited.
public static class SoundHookup
{
    const string Folder = "Assets/Audio/Edited/";

    static AudioClip Clip(string name)
    {
        var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + name);
        if (!c) Debug.LogWarning("[Island UI] Missing sound: " + Folder + name);
        return c;
    }

    static AudioClip[] Clips(string prefix, int count)
    {
        var list = new AudioClip[count];
        for (int i = 0; i < count; i++) list[i] = Clip($"{prefix}{i + 1}.wav");
        return list;
    }

    [MenuItem("Tools/Island UI/Hook Up Sounds")]
    public static void Hook()
    {
        SetStreaming("Music_Menu.ogg", "Music_Lake.ogg", "Amb_Forest.ogg", "Amb_Lake.ogg", "Amb_Wind.ogg");

        var hover = Clip("UI_Hover.wav");
        var click = Clip("UI_Click.wav");
        int buttons = 0;
        foreach (var fx in Object.FindObjectsByType<UIButtonFX>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(fx, "Sounds");
            fx.hoverSound = hover;
            fx.clickSound = click;
            EditorUtility.SetDirty(fx);
            buttons++;
        }

        bool isMenu = Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include) != null;
        var hud = Object.FindFirstObjectByType<LevelHUD>(FindObjectsInactive.Include);

        if (isMenu)
            Loop("Music", Clip("Music_Menu.ogg"), 0.55f);

        if (hud)
        {
            Undo.RecordObject(hud, "Sounds");
            hud.noteSound = Clip("UI_NoteOpen.wav");
            hud.victorySound = Clip("Victory_Jingle.wav");
            EditorUtility.SetDirty(hud);

            foreach (var p in Object.FindObjectsByType<SequencePuzzle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(p, "Sounds");
                p.correctSound = Clip("Puzzle_StoneCorrect.wav");
                p.wrongSound = Clip("Puzzle_Wrong.wav");
                EditorUtility.SetDirty(p);
            }
            foreach (var r in Object.FindObjectsByType<RisingStones>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(r, "Sounds");
                r.riseSound = Clip("Puzzle_StonesRise.wav");
                EditorUtility.SetDirty(r);
            }
            foreach (var g in Object.FindObjectsByType<GemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(g, "Sounds");
                g.collectSound = Clip("Gem_Collect.wav");
                EditorUtility.SetDirty(g);
            }
            foreach (var w in Object.FindObjectsByType<WaterHazard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(w, "Sounds");
                w.splashSound = Clip("Water_Splash.wav");
                EditorUtility.SetDirty(w);
            }
            foreach (var pl in Object.FindObjectsByType<FirstPersonController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(pl, "Sounds");
                pl.grassSteps = Clips("Footstep_Grass_", 4);
                pl.stoneSteps = Clips("Footstep_Stone_", 4);
                pl.landSound = Clip("Player_Land.wav");
                EditorUtility.SetDirty(pl);
            }

            Loop("Music", Clip("Music_Lake.ogg"), 0.3f);
            Loop("Ambience - Forest", Clip("Amb_Forest.ogg"), 0.45f);
            Loop("Ambience - Wind", Clip("Amb_Wind.ogg"), 0.2f);
            var water = GameObject.Find("Lake Water");
            if (water) Loop("Ambience - Lake", Clip("Amb_Lake.ogg"), 1f, water.transform.position);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[Island UI] Sounds hooked up ({buttons} buttons{(isMenu ? ", menu music" : "")}{(hud ? ", level sounds" : "")}). Save the scene (Ctrl+S).");
    }

    // A looping AudioSource under an "Audio" object. Pass a position to make it 3D (heard near that spot).
    static void Loop(string name, AudioClip clip, float volume, Vector3? position = null)
    {
        if (!clip) return;
        var root = GameObject.Find("Audio");
        if (!root)
        {
            root = new GameObject("Audio");
            Undo.RegisterCreatedObjectUndo(root, "Audio");
        }

        var t = root.transform.Find(name);
        GameObject go = t ? t.gameObject : null;
        if (!go)
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Audio");
            go.transform.SetParent(root.transform, false);
        }

        var src = go.GetComponent<AudioSource>();
        if (!src) src = Undo.AddComponent<AudioSource>(go);
        Undo.RecordObject(src, "Audio");
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = true;
        src.volume = volume;
        src.dopplerLevel = 0f;

        if (position.HasValue)
        {
            go.transform.position = position.Value;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 8f;
            src.maxDistance = 40f;
        }
        else src.spatialBlend = 0f;

        EditorUtility.SetDirty(src);
    }

    // Long files stream from disk instead of sitting in memory.
    static void SetStreaming(params string[] names)
    {
        foreach (var n in names)
        {
            var imp = AssetImporter.GetAtPath(Folder + n) as AudioImporter;
            if (!imp) continue;
            var s = imp.defaultSampleSettings;
            if (s.loadType == AudioClipLoadType.Streaming) continue;
            s.loadType = AudioClipLoadType.Streaming;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }
    }
}
