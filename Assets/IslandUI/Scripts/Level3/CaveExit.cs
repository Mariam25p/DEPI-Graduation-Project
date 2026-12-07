using System.Collections;
using UnityEngine;

// Level 3: the way out of the cave. Closed by a rock until the Key of the Cave is taken.
// Then: rumble + shake, the rock slides away, daylight pours in. Walk into the light to leave.
public class CaveExit : MonoBehaviour
{
    [Header("Parts (filled by Tools > Island UI > Add Cave Exit)")]
    public Transform blockingRock;
    public Vector3 rockSlide = new Vector3(2.8f, -1.2f, 0.4f);
    public Vector3 rockTurn = new Vector3(0f, 30f, 20f);
    public Light daylight;
    public float daylightIntensity = 8f;
    [Tooltip("Bright 'outside' picture behind the rock; shown when it opens.")]
    public GameObject glow;
    public Transform enterPoint;
    public float enterRadius = 1.8f;

    [Header("Where to go")]
    [Tooltip("Scene to load when the player walks out (e.g. the ending). If empty or not in Build Settings, the level-complete panel is shown.")]
    public string nextScene = "";
    public string keyName = "Key of the Cave";

    [Header("Texts")]
    public string openToast = "The cave trembles... light breaks through the far wall!";
    public string followToast = "Follow the compass and the light out of the cave.";

    [Header("Feel")]
    public float moveTime = 2.6f;
    public float shakeStrength = 1.2f;
    public AudioClip rumbleSound;
    [Range(0f, 1f)] public float rumbleVolume = 0.9f;

    public bool IsOpen { get; private set; }
    bool leaving;
    FirstPersonController player;

    void Start()
    {
        player = FindAnyObjectByType<FirstPersonController>();
        if (daylight) daylight.intensity = 0f;
        if (glow) glow.SetActive(false);
    }

    public void Open()
    {
        if (IsOpen) return;
        StartCoroutine(OpenRoutine());
    }

    IEnumerator OpenRoutine()
    {
        AudioFX.Play(rumbleSound, rumbleVolume);
        LevelHUD.Toast(openToast);
        IslandCompass.Show(enterPoint ? enterPoint : transform, "Way Out");
        if (glow) glow.SetActive(true);

        Transform pivot = player ? player.cameraPivot : null;
        Quaternion pivotRot = pivot ? pivot.localRotation : Quaternion.identity;
        Vector3 from = blockingRock ? blockingRock.position : Vector3.zero;
        Quaternion fromRot = blockingRock ? blockingRock.rotation : Quaternion.identity;
        Vector3 to = from + transform.TransformVector(rockSlide);
        Quaternion toRot = fromRot * Quaternion.Euler(rockTurn);

        FirstPersonController.InputBlocked = true;
        for (float t = 0f; t < 1f; t += Time.deltaTime / moveTime)
        {
            float e = t * t * (3f - 2f * t);
            if (blockingRock)
            {
                blockingRock.position = Vector3.Lerp(from, to, e) + Random.insideUnitSphere * 0.03f * (1f - e);
                blockingRock.rotation = Quaternion.Slerp(fromRot, toRot, e);
            }
            if (pivot)
            {
                float s = shakeStrength * Mathf.Sin(t * Mathf.PI);
                pivot.localRotation = pivotRot * Quaternion.Euler(Random.Range(-s, s), Random.Range(-s, s), 0f);
            }
            if (daylight) daylight.intensity = Mathf.Lerp(0f, daylightIntensity, e);
            yield return null;
        }
        if (blockingRock) { blockingRock.position = to; blockingRock.rotation = toRot; blockingRock.gameObject.SetActive(false); }
        if (pivot) pivot.localRotation = pivotRot;
        FirstPersonController.InputBlocked = false;
        IsOpen = true;

        yield return new WaitForSeconds(2.8f);
        if (!leaving) LevelHUD.Toast(followToast);
    }

    void Update()
    {
        if (!IsOpen || leaving || !player || !enterPoint) return;
        Vector3 d = player.transform.position - enterPoint.position;
        // leave as soon as she reaches the light (same distance where the compass says "here"),
        // so fallen rubble in a narrow tunnel can never stop her from getting out
        float r = Mathf.Max(enterRadius * transform.lossyScale.x, 4f);
        if (new Vector2(d.x, d.z).magnitude < r) Leave();
    }

    void Leave()
    {
        leaving = true;
        if (!string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene))
            SceneFader.Load(nextScene);
        else if (LevelHUD.Instance)
            LevelHUD.Instance.OnGemCollected(keyName);   // "Key of the Cave Found!" panel (until the ending exists)
    }

    void OnDrawGizmosSelected()
    {
        if (!enterPoint) return;
        Gizmos.color = new Color(1f, 0.95f, 0.6f, 0.6f);
        Gizmos.DrawWireSphere(enterPoint.position, enterRadius * transform.lossyScale.x);
    }
}
