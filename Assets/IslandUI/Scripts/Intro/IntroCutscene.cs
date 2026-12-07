using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using ForestEscape;

// The opening cutscene (scene "Intro", between the Main Menu and Level 1):
//  1) grandfather's journal pages (the island, the temple, the three keys)
//  2) flying over the ocean towards the island... the storm... the plane goes down -> Level 1 (she wakes up).
// Built by Tools > Island UI > Build Intro Cutscene. Esc skips.
public class IntroCutscene : MonoBehaviour
{
    public string nextScene = "Level1";

    [Header("Journal")]
    [TextArea(2, 5)]
    public string[] journalPages =
    {
        "My grandfather spent his whole life searching for an island that no map could show.",
        "In his journal he wrote:\n\"The Lost Treasure sleeps in the ancient temple...\nsealed by three keys, hidden in the forest, the lake and the cave.\"",
        "Forty years later, I found his journal...\nand I went looking for the island.",
    };
    [Tooltip("Page (0-based) that shows the three keys under the text.")]
    public int keysPage = 1;
    public string[] keyLabels = { "Forest", "Lake", "Cave" };

    [Header("Flight")]
    public string flightLine = "Somewhere over the ocean...";
    public string stormLine = "Then the storm came.";
    public Vector3 flyStart, flyMid, crashPoint;
    public float cruiseTime = 11f;
    public float stormStartsAt = 4f;
    public float diveTime = 3.6f;

    [Header("Sounds")]
    public AudioClip music;
    public AudioClip pageTurn;
    public AudioClip engine;       // loop (a made-up drone is used when empty)
    public AudioClip wind;         // loop
    public AudioClip storm;        // loop
    public AudioClip thunder1, thunder2;
    public AudioClip engineFail;
    public AudioClip alarm;
    public AudioClip whoosh;
    public AudioClip crash;

    [Header("Look")]
    public Material rainMaterial;
    public Color fogColor = new Color(0.2f, 0.22f, 0.25f);
    public float stormFogDensity = 0.012f;

    Camera cam;
    Light sun;
    float sunStart, ambientStart;
    AudioSource musicSrc, engineSrc, windSrc, stormSrc, alarmSrc, sfx;
    ParticleSystem rain;
    Image black, flash;
    CanvasGroup pageGroup, keysGroup;
    Text pageText, subtitle;
    bool skipping, finished;
    Coroutine runCo;
    float shake;            // 0..1
    float roll;

    /// Starts the cutscene in the current scene (the menu island). It loads <paramref name="next"/> at the end.
    public static IntroCutscene Begin(string next)
    {
        var ic = new GameObject("Intro Cutscene").AddComponent<IntroCutscene>();
        ic.nextScene = next;
        return ic;
    }

    // Sounds live in Assets/IslandUI/Resources/Intro/ (Intro_Music, Intro_PageTurn, Intro_PlaneEngine, Intro_Wind,
    // Intro_Storm, Intro_Thunder1, Intro_Thunder2, Intro_EngineFail, Intro_Alarm, Intro_Whoosh, Intro_Crash).
    static AudioClip R(AudioClip set, string name) => set ? set : Resources.Load<AudioClip>("Intro/" + name);

    void LoadMissing()
    {
        music = R(music, "Intro_Music"); pageTurn = R(pageTurn, "Intro_PageTurn"); engine = R(engine, "Intro_PlaneEngine");
        wind = R(wind, "Intro_Wind"); storm = R(storm, "Intro_Storm"); thunder1 = R(thunder1, "Intro_Thunder1");
        thunder2 = R(thunder2, "Intro_Thunder2"); engineFail = R(engineFail, "Intro_EngineFail"); alarm = R(alarm, "Intro_Alarm");
        whoosh = R(whoosh, "Intro_Whoosh"); crash = R(crash, "Intro_Crash");
    }

    // Flight path + sea from the island's terrain (when not set by hand).
    void AutoPath()
    {
        var terrains = Terrain.activeTerrains;
        Bounds island = new Bounds(Vector3.zero, Vector3.one * 200f);
        float top = 60f, edgeLow = float.MaxValue;
        bool first = true;
        foreach (var t in terrains)
        {
            Vector3 o = t.transform.position, s = t.terrainData.size;
            var b = new Bounds(o + s * 0.5f, s);
            if (first) { island = b; first = false; } else island.Encapsulate(b);
            for (int i = 0; i <= 20; i++)
            {
                float f = i / 20f;
                foreach (var p in new[] { new Vector3(o.x + s.x * f, 0, o.z), new Vector3(o.x + s.x * f, 0, o.z + s.z),
                                          new Vector3(o.x, 0, o.z + s.z * f), new Vector3(o.x + s.x, 0, o.z + s.z * f) })
                    edgeLow = Mathf.Min(edgeLow, t.SampleHeight(p) + o.y);
            }
            top = Mathf.Max(top, o.y + t.terrainData.bounds.max.y);
        }
        Vector3 c = island.center;
        float r = Mathf.Max(island.extents.x, island.extents.z);
        Vector3 dir = new Vector3(0.35f, 0f, -1f).normalized;
        if (flyStart == Vector3.zero)
        {
            flyStart = new Vector3(c.x, top + 70f, c.z) + dir * (r * 2.2f + 150f);
            flyMid = new Vector3(c.x, top + 45f, c.z) + dir * (r * 0.9f);
            Vector3 g = new Vector3(c.x, 0f, c.z) + dir * (r * 0.25f);
            foreach (var t in terrains) { Vector3 o = t.transform.position, s = t.terrainData.size;
                if (g.x >= o.x && g.x <= o.x + s.x && g.z >= o.z && g.z <= o.z + s.z) g.y = t.SampleHeight(g) + o.y; }
            crashPoint = g + Vector3.up * 2f;
        }
        if (!GameObject.Find("Ocean") && terrains.Length > 0)
        {
            var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ocean.name = "Ocean";
            Destroy(ocean.GetComponent<Collider>());
            ocean.transform.position = new Vector3(c.x, edgeLow - 0.6f, c.z);
            ocean.transform.localScale = new Vector3(600f, 1f, 600f);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.05f, 0.22f, 0.32f));
            m.SetFloat("_Smoothness", 0.9f);
            ocean.GetComponent<Renderer>().sharedMaterial = m;
        }
        if (!rainMaterial)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh) rainMaterial = new Material(sh);
        }
    }

    // ------------------------------------------------------------------ setup
    void Start()
    {
        LoadMissing();
        AutoPath();
        Time.timeScale = 1f;
        AudioListener.volume = PlayerPrefs.GetFloat(MainMenu.VolumeKey, 0.8f);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        cam = Camera.main ? Camera.main : FindAnyObjectByType<Camera>();
        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 3000f);
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { sun = l; break; }
        if (RenderSettings.sun) sun = RenderSettings.sun;
        sunStart = sun ? sun.intensity : 1f;
        ambientStart = RenderSettings.ambientIntensity;
        if (RenderSettings.skybox) RenderSettings.skybox = new Material(RenderSettings.skybox);   // never change the real asset
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, fogColor, 0.3f);
        RenderSettings.fogDensity = 0.0015f;

        // other sounds in the copied island (menu music etc.)
        foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) a.Stop();

        musicSrc = Src(false); engineSrc = Src(true); windSrc = Src(true); stormSrc = Src(true); alarmSrc = Src(true); sfx = Src(false);
        BuildUI();
        BuildRain();
        cam.transform.position = flyStart;
        cam.transform.rotation = Quaternion.LookRotation(Flat(flyMid - flyStart) + Vector3.down * 0.15f);
        runCo = StartCoroutine(Run());
    }

    AudioSource Src(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = loop; s.playOnAwake = false; s.spatialBlend = 0f;
        return s;
    }

    void Update()
    {
        if (finished || skipping) return;
        var k = UnityEngine.InputSystem.Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame) StartCoroutine(Skip());
    }

    // ------------------------------------------------------------------ the story
    IEnumerator Run()
    {
        // 1) the journal
        musicSrc.clip = music; musicSrc.volume = 0f; musicSrc.loop = true; musicSrc.Play();
        StartCoroutine(Fade(musicSrc, 0.6f, 2f));
        yield return new WaitForSeconds(0.6f);
        for (int i = 0; i < journalPages.Length; i++)
        {
            if (i > 0) { Play(pageTurn, 0.8f); yield return FadeGroup(pageGroup, 0f, 0.35f); }
            pageText.text = "";
            keysGroup.alpha = 0f;
            yield return FadeGroup(pageGroup, 1f, 0.5f);
            yield return Typewrite(pageText, journalPages[i]);
            if (i == keysPage) yield return FadeGroup(keysGroup, 1f, 0.8f);
            yield return new WaitForSeconds(Mathf.Clamp(journalPages[i].Length * 0.035f, 2.2f, 4.5f));
        }
        Play(pageTurn, 0.8f);
        yield return FadeGroup(pageGroup, 0f, 0.6f);
        StartCoroutine(Fade(musicSrc, 0.15f, 3f));

        // 2) the flight
        engineSrc.clip = engine ? engine : MakeEngineDrone(); engineSrc.volume = 0f; engineSrc.Play();
        windSrc.clip = wind; windSrc.volume = 0f; if (wind) windSrc.Play();
        StartCoroutine(Fade(engineSrc, 0.55f, 2f));
        StartCoroutine(Fade(windSrc, 0.35f, 2f));
        StartCoroutine(FadeImage(black, 0f, 2f));
        StartCoroutine(Subtitle(flightLine, 3.5f, 1f));

        bool stormStarted = false;
        float nextThunder = 0f;
        for (float t = 0f; t < cruiseTime; t += Time.deltaTime)
        {
            float k = t / cruiseTime;
            Vector3 p = Vector3.Lerp(flyStart, flyMid, k);
            p.y += Mathf.Sin(t * 1.3f) * 0.6f;
            cam.transform.position = p;
            Vector3 look = Flat(flyMid - flyStart).normalized + Vector3.down * Mathf.Lerp(0.15f, 0.25f, k);
            roll = Mathf.Sin(t * 0.7f) * 3f + shake * Mathf.Sin(t * 9f) * 6f;
            Aim(look);

            if (!stormStarted && t >= stormStartsAt)
            {
                stormStarted = true;
                StartCoroutine(StormRamp(cruiseTime - stormStartsAt));
                StartCoroutine(Subtitle(stormLine, 3f, 0.6f));
                nextThunder = t + 1.2f;
            }
            if (stormStarted && t >= nextThunder)
            {
                StartCoroutine(Lightning(Random.value < 0.5f ? thunder1 : (thunder2 ? thunder2 : thunder1), 0.7f));
                nextThunder = t + Random.Range(2.2f, 3.5f);
            }
            yield return null;
        }

        // engine dies, alarm, big thunder... and down
        Play(engineFail, 1f);
        StartCoroutine(EngineDies());
        alarmSrc.clip = alarm; alarmSrc.volume = 0.55f; if (alarm) alarmSrc.Play();
        StartCoroutine(Lightning(thunder1, 1f));
        yield return new WaitForSeconds(0.5f);
        Play(whoosh, 1f);
        Vector3 from = cam.transform.position;
        for (float t = 0f; t < diveTime; t += Time.deltaTime)
        {
            float k = t / diveTime;
            float e = k * k;
            cam.transform.position = Vector3.Lerp(from, crashPoint, e);
            shake = 1f;
            roll = Mathf.Lerp(0f, 35f, k) + Mathf.Sin(t * 14f) * 8f;
            Aim(Vector3.Lerp(Flat(crashPoint - from).normalized + Vector3.down * 0.3f, (crashPoint - from).normalized, k));
            if (k > 0.55f && Random.value < 0.03f) StartCoroutine(Lightning(null, 0.5f));
            yield return null;
        }

        // impact
        black.color = Color.black;
        flash.color = new Color(1, 1, 1, 0);
        foreach (var s in new[] { engineSrc, windSrc, stormSrc, alarmSrc, musicSrc }) s.Stop();
        if (rain) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Play(crash, 1f);
        subtitle.text = "";
        yield return new WaitForSeconds(3f);
        Finish();
    }

    IEnumerator Skip()
    {
        skipping = true;
        if (runCo != null) StopCoroutine(runCo);
        foreach (var s in new[] { engineSrc, windSrc, stormSrc, alarmSrc, musicSrc }) StartCoroutine(Fade(s, 0f, 0.5f));
        yield return FadeImage(black, 1f, 0.5f);
        Finish();
    }

    void Finish()
    {
        if (finished) return;
        finished = true;
        if (Application.CanStreamedLevelBeLoaded(nextScene)) SceneFader.Load(nextScene);
        else Debug.LogWarning($"[Intro] Scene '{nextScene}' is not in Build Settings.");
    }

    // ------------------------------------------------------------------ storm pieces
    IEnumerator StormRamp(float time)
    {
        stormSrc.clip = storm; stormSrc.volume = 0f; if (storm) stormSrc.Play();
        var em = rain ? rain.emission : default;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            RenderSettings.fogDensity = Mathf.Lerp(0.0015f, stormFogDensity, e);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, fogColor, Time.deltaTime);
            RenderSettings.ambientIntensity = Mathf.Lerp(ambientStart, ambientStart * 0.35f, e);
            if (sun) sun.intensity = Mathf.Lerp(sunStart, sunStart * 0.2f, e);
            if (RenderSettings.skybox && RenderSettings.skybox.HasProperty("_Exposure")) RenderSettings.skybox.SetFloat("_Exposure", Mathf.Lerp(1f, 0.25f, e));
            stormSrc.volume = Mathf.Lerp(0f, 0.8f, e);
            windSrc.volume = Mathf.Lerp(0.35f, 0.7f, e);
            if (rain) em.rateOverTime = Mathf.Lerp(0f, 1800f, e);
            shake = Mathf.Lerp(0f, 0.6f, e);
            yield return null;
        }
    }

    IEnumerator Lightning(AudioClip thunder, float strength)
    {
        float baseSun = sun ? sun.intensity : 0f;
        for (int i = 0; i < 2; i++)
        {
            flash.color = new Color(1f, 1f, 1f, 0.75f * strength);
            if (sun) sun.intensity = sunStart * 2.5f * strength;
            yield return new WaitForSeconds(0.06f);
            flash.color = new Color(1f, 1f, 1f, 0.15f);
            if (sun) sun.intensity = baseSun;
            yield return new WaitForSeconds(0.08f);
        }
        if (thunder) Play(thunder, strength);
        yield return FadeImage(flash, 0f, 0.4f);
    }

    IEnumerator EngineDies()
    {
        float v = engineSrc.volume;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.2f)
        {
            engineSrc.pitch = Mathf.Lerp(1f, 0.45f, t) + Random.Range(-0.08f, 0.08f);
            engineSrc.volume = Mathf.Lerp(v, 0.05f, t) * (Random.value < 0.15f ? 0.2f : 1f);
            yield return null;
        }
        engineSrc.Stop();
    }

    void Aim(Vector3 dir)
    {
        var q = Quaternion.LookRotation(dir.sqrMagnitude > 0.001f ? dir : Vector3.forward, Vector3.up);
        float s = shake * 1.2f;
        cam.transform.rotation = q * Quaternion.Euler(Random.Range(-s, s), Random.Range(-s, s), roll);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void Play(AudioClip c, float v) { if (c) sfx.PlayOneShot(c, v); }

    // ------------------------------------------------------------------ UI
    void BuildUI()
    {
        var go = new GameObject("Intro UI", typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)go.transform;

        flash = UIKit.Img(root, "Flash", "white", new Color(1, 1, 1, 0));
        flash.preserveAspect = false; flash.rectTransform.Stretch();
        black = UIKit.Img(root, "Black", "white", Color.black);
        black.preserveAspect = false; black.rectTransform.Stretch();

        // journal page
        var page = UIKit.Rect("Journal", root).Stretch();
        pageGroup = page.Group(0f, false);
        var paper = UIKit.Panel(page, "Page", "panel_parchment");
        paper.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 640));
        var title = UIKit.Txt(paper.transform, "Title", "Grandfather's Journal", UIRes.Title, 26, UIRes.Gold, TextAnchor.MiddleCenter);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(900, 40));
        var div = UIKit.Img(paper.transform, "Div", "divider", UIRes.InkSoft);
        div.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0, -98), new Vector2(420, 24));
        pageText = UIKit.Txt(paper.transform, "Text", "", UIRes.Italic, 38, UIRes.Ink, TextAnchor.MiddleCenter);
        pageText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 300));
        pageText.Shadowed(new Color(0, 0, 0, 0.5f), 2f);

        var keys = UIKit.Rect("Keys", paper.transform);
        keys.Place(new Vector2(0.5f, 0f), new Vector2(0, 120), new Vector2(720, 150));
        keysGroup = keys.Group(0f, false);
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 230f;
            var glow = UIKit.Img(keys, "Glow", "glow", new Color(1f, 0.8f, 0.35f, 0.6f));
            glow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(x, 20), new Vector2(150, 150));
            var key = UIKit.Img(keys, "Key", "icon_key", Color.white);
            key.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(x, 20), new Vector2(96, 96));
            var lbl = UIKit.Txt(keys, "Label", i < keyLabels.Length ? keyLabels[i] : "", UIRes.Title, 24, UIRes.Gold, TextAnchor.MiddleCenter);
            lbl.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(x, -52), new Vector2(200, 34));
        }

        subtitle = UIKit.Txt(root, "Subtitle", "", UIRes.Italic, 40, UIRes.Ivory, TextAnchor.MiddleCenter);
        subtitle.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0, 130), new Vector2(1400, 60));
        subtitle.Shadowed(new Color(0, 0, 0, 0.9f), 3f);

        var hint = UIKit.Txt(root, "Skip", "Esc  -  Skip", UIRes.Body, 22, new Color(1f, 0.95f, 0.84f, 0.55f), TextAnchor.MiddleRight);
        hint.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40, 30), new Vector2(300, 30));

    }

    IEnumerator Typewrite(Text t, string s)
    {
        for (int i = 1; i <= s.Length; i++)
        {
            t.text = s.Substring(0, i);
            yield return new WaitForSeconds(s[i - 1] == '\n' ? 0.25f : 0.028f);
        }
    }

    IEnumerator Subtitle(string s, float hold, float delay)
    {
        yield return new WaitForSeconds(delay);
        subtitle.text = s;
        var c = subtitle.color;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f) { subtitle.color = new Color(c.r, c.g, c.b, t); yield return null; }
        yield return new WaitForSeconds(hold);
        for (float t = 1f; t > 0f; t -= Time.deltaTime / 0.8f) { subtitle.color = new Color(c.r, c.g, c.b, t); yield return null; }
        if (subtitle.text == s) subtitle.text = "";
        subtitle.color = new Color(c.r, c.g, c.b, 1f);
    }

    static IEnumerator FadeGroup(CanvasGroup g, float to, float time)
    {
        float from = g.alpha;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time) { g.alpha = Mathf.Lerp(from, to, t); yield return null; }
        g.alpha = to;
    }

    static IEnumerator FadeImage(Image i, float to, float time)
    {
        Color c = i.color; float from = c.a;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time) { c.a = Mathf.Lerp(from, to, t); i.color = c; yield return null; }
        c.a = to; i.color = c;
    }

    static IEnumerator Fade(AudioSource s, float to, float time)
    {
        if (!s) yield break;
        float from = s.volume;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time) { s.volume = Mathf.Lerp(from, to, t); yield return null; }
        s.volume = to;
    }

    // ------------------------------------------------------------------ rain + a made-up engine sound
    void BuildRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 6f, 10f);
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rain.main;
        main.loop = true; main.playOnAwake = false;
        main.startLifetime = 0.9f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 4000;
        var em = rain.emission; em.rateOverTime = 0f;
        var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(30f, 1f, 30f);
        var vel = rain.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
        vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(-22f); vel.z = new ParticleSystem.MinMaxCurve(-14f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f; r.lengthScale = 2f;
        if (rainMaterial) r.sharedMaterial = rainMaterial;
        rain.Play();
    }

    static AudioClip MakeEngineDrone()
    {
        const int rate = 44100; int n = rate * 2;
        var data = new float[n];
        float brown = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            brown = Mathf.Clamp(brown + (Random.value * 2f - 1f) * 0.02f, -1f, 1f);
            float prop = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 24f * t);   // propeller beat (24 Hz -> loops cleanly in 2 s)
            data[i] = (0.35f * Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.2f * Mathf.Sin(2f * Mathf.PI * 110f * t) + 0.25f * brown) * prop * 0.6f;
        }
        var clip = AudioClip.Create("Engine Drone", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
