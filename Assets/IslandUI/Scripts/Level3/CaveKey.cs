using System.Collections;
using UnityEngine;

// Level 3: the Key of the Cave. Hidden until the card puzzle is won, then it rises out of the box.
// Press E to take it -> third key is saved, then the cave exit opens (CaveExit).
public class CaveKey : Interactable
{
    public string keyName = "Key of the Cave";
    [Tooltip("Opens after the key is taken. Leave empty to show the level-complete panel instead.")]
    public CaveExit exit;
    public float riseHeight = 1.0f;
    public AudioClip appearSound;
    public AudioClip takeSound;

    [Header("Texts")]
    public string appearToast = "The box opens... a key glows inside!";
    public string takenToast = "You found the Key of the Cave!";

    Vector3 target;
    bool ready, taken;

    void Reset() { prompt = "Take the Key of the Cave"; }

    void Awake()
    {
        target = transform.position;
        SetShown(false);
    }

    void SetShown(bool on)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        foreach (var l in GetComponentsInChildren<Light>(true)) l.enabled = on;
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
    }

    public override bool CanInteract => base.CanInteract && ready && !taken;

    /// Called by CaveLevelManager after the card puzzle is won.
    public void Appear()
    {
        SetShown(true);
        IslandCompass.Show(transform, keyName);
        AudioFX.Play(appearSound);
        LevelHUD.Toast(appearToast);
        StartCoroutine(Rise());
    }

    IEnumerator Rise()
    {
        Vector3 from = target - Vector3.up * riseHeight;
        for (float t = 0f; t < 1.8f; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / 1.8f));
            transform.Rotate(0f, 160f * Time.deltaTime, 0f, Space.World);
            yield return null;
        }
        transform.position = target;
        ready = true;
    }

    void Update()
    {
        if (!ready || taken) return;
        transform.Rotate(0f, 50f * Time.deltaTime, 0f, Space.World);
        transform.position = target + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.08f;
    }

    public override void Interact()
    {
        if (taken) return;
        taken = true;
        AudioFX.Play(takeSound);

        // Third key in the team's shared save (Level 1 = key 1, Level 2 = key 2, Level 3 = key 3).
        ForestEscape.SaveSystem.SetKey(3);
        ForestEscape.SaveSystem.SetLevelReached(4);

        StartCoroutine(TakeRoutine());
    }

    IEnumerator TakeRoutine()
    {
        var cam = Camera.main ? Camera.main.transform : null;
        Vector3 s = transform.localScale, p = transform.position;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            float k = t / 0.6f;
            if (cam) transform.position = Vector3.Lerp(p, cam.position + cam.forward * 0.6f - cam.up * 0.2f, k);
            transform.localScale = Vector3.Lerp(s, Vector3.zero, k * k);
            yield return null;
        }
        SetShown(false);
        IslandCompass.Hide();

        if (exit)
        {
            LevelHUD.Toast(takenToast);
            yield return new WaitForSeconds(2.2f);
            exit.Open();
        }
        else if (LevelHUD.Instance) LevelHUD.Instance.OnGemCollected(keyName);
    }
}
