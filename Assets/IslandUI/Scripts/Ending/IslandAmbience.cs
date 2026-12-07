using UnityEngine;

// Sounds for the island outside (after the cave): birds + wind + calm music while exploring,
// and as you get close to the temple the music fades into something mysterious.
// Started by TempleAltar (so it only exists in IslandOutside). Clips: Resources/Outside + Resources/Intro/Intro_Music.
public class IslandAmbience : MonoBehaviour
{
    public Transform temple;
    public float mysteryStarts = 70f;   // metres from the temple
    public float mysteryFull = 22f;

    static IslandAmbience instance;
    AudioSource birds, wind, music, mystery;
    float master = 1f, masterTarget = 1f;

    public static void Create(Transform temple)
    {
        if (instance) return;
        instance = new GameObject("Island Ambience").AddComponent<IslandAmbience>();
        instance.temple = temple;
    }

    /// Fade everything out (the ending screen brings its own music).
    public static void FadeOut() { if (instance) instance.masterTarget = 0f; }

    void Start()
    {
        birds = Loop("Outside/Outside_Birds");
        wind = Loop("Outside/Outside_Wind");
        music = Loop("Outside/Outside_Music");
        mystery = Loop("Intro/Intro_Music");
        master = 0f;   // fade in at the start
    }

    AudioSource Loop(string path)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = Resources.Load<AudioClip>(path);
        s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
        if (s.clip) s.Play();
        return s;
    }

    void Update()
    {
        master = Mathf.MoveTowards(master, masterTarget, Time.unscaledDeltaTime / (masterTarget > master ? 3f : 2f));
        var cam = Camera.main;
        float k = 0f;
        if (temple && cam)
        {
            Vector3 d = cam.transform.position - temple.position; d.y = 0f;
            k = Mathf.InverseLerp(mysteryStarts, mysteryFull, d.magnitude);   // 0 far .. 1 at the temple
        }
        k = Mathf.SmoothStep(0f, 1f, k);
        birds.volume = Mathf.Lerp(0.45f, 0.12f, k) * master;
        wind.volume = Mathf.Lerp(0.25f, 0.35f, k) * master;
        music.volume = Mathf.Lerp(0.35f, 0f, k) * master;
        mystery.volume = Mathf.Lerp(0f, 0.6f, k) * master;
    }

    void OnDestroy() { if (instance == this) instance = null; }
}
