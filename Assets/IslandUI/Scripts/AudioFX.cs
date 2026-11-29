using UnityEngine;

// Plays short 2D sounds (UI, puzzle, pickups).
// Lives on the "UI Sounds" object in each scene so you can see and tweak its AudioSource.
// It survives scene loads, so a button click is not cut off when the button loads another scene.
[RequireComponent(typeof(AudioSource))]
public class AudioFX : MonoBehaviour
{
    [Tooltip("Multiplies every sound played through AudioFX.")]
    [Range(0f, 1f)] public float masterVolume = 1f;

    static AudioFX instance;
    AudioSource source;

    void Awake()
    {
        if (instance && instance != this) { Destroy(gameObject); return; }
        instance = this;
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        if (transform.parent) transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    static AudioFX Get()
    {
        if (instance) return instance;
        instance = FindAnyObjectByType<AudioFX>();
        if (!instance)
        {
            // Fallback if a scene has no "UI Sounds" object.
            var go = new GameObject("UI Sounds");
            go.AddComponent<AudioSource>();
            instance = go.AddComponent<AudioFX>();
        }
        if (!instance.source) instance.Awake();
        return instance;
    }

    public static void Play(AudioClip clip, float volume = 1f)
    {
        if (!clip) return;
        var fx = Get();
        fx.source.PlayOneShot(clip, volume * fx.masterVolume);
    }

    public static void Play(AudioClip[] clips, float volume = 1f)
    {
        if (clips == null || clips.Length == 0) return;
        Play(clips[Random.Range(0, clips.Length)], volume);
    }
}
