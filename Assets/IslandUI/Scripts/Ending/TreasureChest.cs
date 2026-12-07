using System.Collections;
using UnityEngine;

// The Lost Treasure: hidden under the temple floor until the three keys are placed (TempleAltar),
// then it rises. Press E -> the lid opens, gold light pours out and the ending screen plays.
public class TreasureChest : Interactable
{
    public Transform lid;
    public float openAngle = -105f;
    public Light innerLight;
    public float innerLightIntensity = 6f;
    public ParticleSystem sparkles;
    public ParticleSystem dust;
    public EndingScreen ending;

    [Header("Rise")]
    public float riseHeight = 1.3f;
    public float riseTime = 2.6f;

    [Header("Sounds")]
    public AudioClip openSound;

    Vector3 target;
    bool ready, opened;

    void Reset() { prompt = "Open the treasure chest"; }

    void Awake()
    {
        target = transform.position;
        SetShown(false);
        if (innerLight) innerLight.intensity = 0f;
    }

    void SetShown(bool on)
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer)) r.enabled = on;
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
    }

    public override bool CanInteract => base.CanInteract && ready && !opened;

    public void Rise()
    {
        SetShown(true);
        StartCoroutine(RiseRoutine());
    }

    IEnumerator RiseRoutine()
    {
        if (dust) dust.Play();
        Vector3 from = target - Vector3.up * riseHeight;
        for (float t = 0f; t < 1f; t += Time.deltaTime / riseTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(from, target, e) + Random.insideUnitSphere * 0.015f * (1f - e);
            yield return null;
        }
        transform.position = target;
        if (dust) dust.Stop();
        if (sparkles) { var em = sparkles.emission; em.rateOverTime = 6f; sparkles.Play(); }
        ready = true;
    }

    public override void Interact()
    {
        if (!ready || opened) return;
        opened = true;
        StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        FirstPersonController.InputBlocked = true;
        LevelHUD.SetPrompt(null);
        AudioFX.Play(openSound);

        Quaternion closed = lid ? lid.localRotation : Quaternion.identity;
        Quaternion open = closed * Quaternion.Euler(openAngle, 0f, 0f);
        if (sparkles) { var em = sparkles.emission; em.rateOverTime = 60f; }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f)
        {
            float e = 1f - (1f - t) * (1f - t);
            if (lid) lid.localRotation = Quaternion.Slerp(closed, open, e);
            if (innerLight) innerLight.intensity = Mathf.Lerp(0f, innerLightIntensity, e);
            yield return null;
        }
        if (lid) lid.localRotation = open;

        yield return new WaitForSeconds(1.2f);
        if (ending) ending.Play();
        else Debug.LogWarning("[Ending] No EndingScreen linked to the chest.");
    }
}
