using System.Collections;
using UnityEngine;

// The ending (Island Outside temple): press E on the altar -> the three keys fly out of the bag
// into their keyholes one by one, the ground shakes and the treasure chest rises in front of the altar.
public class TempleAltar : Interactable
{
    [Header("Keyholes (left to right)")]
    public Transform[] keySlots = new Transform[3];
    public Light[] slotLights = new Light[3];
    public string[] keyNames = { "Key of the Forest", "Key of the Lake", "Key of the Cave" };
    public Color[] keyColors = { new Color(0.45f, 1f, 0.5f), new Color(0.4f, 0.8f, 1f), new Color(1f, 0.72f, 0.3f) };
    public Material keyMaterial;

    [Header("What happens next")]
    public TreasureChest chest;
    public Light altarGlow;
    public float glowBoost = 7f;

    [Header("Feel")]
    public AudioClip keySound;
    public AudioClip rumbleSound;
    public float shakeStrength = 1.0f;

    [Header("Texts")]
    public string missingKeysToast = "Three keyholes... but you only have {0} / 3 keys.";
    public string placedToast = "The three keys turn... the temple awakens!";
    public string chestToast = "Open the treasure chest!";

    [Tooltip("Editor only: lets you test the ending by pressing Play in IslandOutside without collecting the keys.")]
    public bool editorAllowMissingKeys = true;

    bool used;

    void Reset() { prompt = "Place the three keys"; }

    void Awake()
    {
        // an invisible wall over the altar so the player can't climb/jump onto it
        // (child of this object, so looking at it still shows "Place the three keys")
        var area = GetComponent<BoxCollider>();
        if (area && !transform.Find("Altar Blocker"))
        {
            var go = new GameObject("Altar Blocker");
            go.transform.SetParent(transform, false);
            var b = go.AddComponent<BoxCollider>();
            float bottom = area.center.y - area.size.y * 0.5f;
            b.size = new Vector3(area.size.x, 3.2f, Mathf.Max(0.2f, area.size.z - 0.3f));
            b.center = new Vector3(area.center.x, bottom + 1.6f, area.center.z - 0.15f);
        }
        // music and ambience for the island outside
        IslandAmbience.Create(transform);
    }

    public override bool CanInteract => base.CanInteract && !used;

    public override void Interact()
    {
        if (used) return;
        int have = ForestEscape.SaveSystem.KeyCount;
        bool ok = have >= ForestEscape.SaveSystem.TotalKeys;
#if UNITY_EDITOR
        if (!ok && editorAllowMissingKeys) { Debug.Log($"[Ending] Testing in the Editor with {have}/3 keys."); ok = true; }
#endif
        if (!ok) { LevelHUD.Toast(string.Format(missingKeysToast, have)); return; }
        used = true;
        StartCoroutine(Sequence());
    }

    IEnumerator Sequence()
    {
        FirstPersonController.InputBlocked = true;
        LevelHUD.SetPrompt(null);
        var cam = Camera.main ? Camera.main.transform : null;

        for (int i = 0; i < keySlots.Length; i++)
        {
            if (!keySlots[i]) continue;
            Color c = i < keyColors.Length ? keyColors[i] : Color.yellow;
            var key = MakeKey(c);
            Transform slot = keySlots[i];
            Quaternion inRot = Quaternion.LookRotation(-slot.forward, Vector3.up);
            Vector3 hover = slot.position + slot.forward * 0.45f;
            Vector3 start = cam ? cam.position + cam.forward * 0.6f - cam.up * 0.25f : hover + Vector3.up;
            Quaternion startRot = cam ? cam.rotation : inRot;

            // fly from the bag to the keyhole
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.75f)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                key.position = Vector3.Lerp(start, hover, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.35f;
                key.rotation = Quaternion.Slerp(startRot, inRot, e);
                key.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, e);
                yield return null;
            }
            // push in
            Vector3 inside = slot.position + slot.forward * 0.12f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f) { key.position = Vector3.Lerp(hover, inside, t); yield return null; }
            key.position = inside;
            // turn
            AudioFX.Play(keySound);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f) { key.rotation = inRot * Quaternion.Euler(0f, 0f, 90f * t); yield return null; }
            key.rotation = inRot * Quaternion.Euler(0f, 0f, 90f);
            key.SetParent(slot, true);

            if (i < slotLights.Length && slotLights[i])
            {
                slotLights[i].color = c;
                slotLights[i].enabled = true;
                StartCoroutine(FadeLight(slotLights[i], 0f, 2.5f, 0.5f));
            }
            yield return new WaitForSeconds(0.4f);
        }

        LevelHUD.Toast(placedToast);
        AudioFX.Play(rumbleSound);
        SetGlow(glowBoost);
        if (chest) chest.Rise();

        // the ground shakes while the chest rises
        var player = FindAnyObjectByType<FirstPersonController>();
        Transform pivot = player ? player.cameraPivot : null;
        Quaternion pivotRot = pivot ? pivot.localRotation : Quaternion.identity;
        float dur = chest ? chest.riseTime : 2.5f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            if (pivot)
            {
                float s = shakeStrength * Mathf.Sin(t * Mathf.PI);
                pivot.localRotation = pivotRot * Quaternion.Euler(Random.Range(-s, s), Random.Range(-s, s), 0f);
            }
            yield return null;
        }
        if (pivot) pivot.localRotation = pivotRot;

        FirstPersonController.InputBlocked = false;
        yield return new WaitForSeconds(0.6f);
        LevelHUD.Toast(chestToast);
    }

    void SetGlow(float v)
    {
        if (!altarGlow) return;
        var f = altarGlow.GetComponent<TorchFlicker>();
        if (f) f.baseIntensity = v; else altarGlow.intensity = v;
    }

    static IEnumerator FadeLight(Light l, float a, float b, float time)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / time) { l.intensity = Mathf.Lerp(a, b, t); yield return null; }
        l.intensity = b;
    }

    // A little glowing key made of simple shapes (shaft along +Z, ring at the back).
    Transform MakeKey(Color c)
    {
        var root = new GameObject("Placed Key").transform;
        Material m = keyMaterial ? new Material(keyMaterial) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = Color.Lerp(c, new Color(1f, 0.85f, 0.4f), 0.35f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c * 1.6f);

        Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.02f), new Vector3(0.05f, 0.05f, 0.34f), Quaternion.identity, m);              // shaft
        Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.2f), new Vector3(0.16f, 0.025f, 0.16f), Quaternion.Euler(90f, 0f, 0f), m); // ring
        Part(root, PrimitiveType.Cube, new Vector3(0f, -0.045f, 0.13f), new Vector3(0.03f, 0.06f, 0.04f), Quaternion.identity, m);         // tooth
        Part(root, PrimitiveType.Cube, new Vector3(0f, -0.035f, 0.07f), new Vector3(0.03f, 0.04f, 0.03f), Quaternion.identity, m);         // tooth
        var l = new GameObject("Key Light").AddComponent<Light>();
        l.transform.SetParent(root, false);
        l.type = LightType.Point; l.color = c; l.range = 1.2f; l.intensity = 1.2f;
        return root;
    }

    static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material m)
    {
        var g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localRotation = rot;
        g.GetComponent<Renderer>().sharedMaterial = m;
    }

#if UNITY_EDITOR
    // Tools > Island UI > Test Ending: starts Play standing in front of the chest, facing the altar.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EditorTestStart()
    {
        if (!UnityEditor.SessionState.GetBool("Ending.TestStart", false)) return;
        UnityEditor.SessionState.SetBool("Ending.TestStart", false);
        var a = FindAnyObjectByType<TempleAltar>();
        var p = FindAnyObjectByType<FirstPersonController>();
        if (!a || !p) return;
        Vector3 f = a.transform.forward; f.y = 0f; f.Normalize();
        Vector3 pos = (a.chest ? a.chest.transform.position : a.transform.position) + f * 2.5f + Vector3.up * 0.1f;
        p.Teleport(pos, Quaternion.LookRotation(-f, Vector3.up));
    }
#endif
}
