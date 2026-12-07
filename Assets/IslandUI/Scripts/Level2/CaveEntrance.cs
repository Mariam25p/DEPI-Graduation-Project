using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Level 2 -> Level 3, the optional "brave" route.
// A cave by the lake is sealed by a big rock. After the Key of the Lake is taken, press E on the rock:
// the teammate's 8-Puzzle opens. Solving it shakes the ground, slides the rock aside, lights the cave
// and shows "A passage has opened in the rocks...". Walking into the cave fades into Level3.
// After the key, Level2Bridge's compass points here (no going back to camp).
public class CaveEntrance : Interactable
{
    [Header("Parts (filled by Tools > Island UI > Add Cave Entrance)")]
    public Transform blockingRock;
    [Tooltip("Where the rock ends up, relative to where it starts (in this object's space).")]
    public Vector3 rockSlide = new Vector3(3.2f, -0.6f, 0.6f);
    public Vector3 rockTurn = new Vector3(0f, 25f, -12f);
    public Light caveLight;
    public float caveLightIntensity = 6f;
    [Tooltip("Glow shown over the cave once the key is taken, so the player notices it.")]
    public GameObject beacon;
    [Tooltip("Walk close to this point (after the rock moved) to enter the cave.")]
    public Transform enterPoint;
    public float enterRadius = 1.3f;

    [Header("Rules")]
    [Tooltip("The rock can only be opened after the Key of the Lake is taken.")]
    public bool needsLakeKey = true;
    public string nextScene = "Level3";

    [Header("Texts")]
    public string lockedPrompt = "A huge rock seals the cave";
    public string puzzlePrompt = "Move the rock (8-Puzzle)";
    public string lockedToast = "The rock won't move... Find the Key of the Lake first.";
    [Tooltip("Extra toast a few seconds after the key. Empty = none (Level2Bridge already says to follow the compass).")]
    public string keyHintToast = "";
    public string openedToast = "A passage has opened in the rocks...";
    public string enterToast = "Enter the cave when you're ready.";
    public string missingSceneToast = "Level 3 is not in Build Settings yet.";

    [Header("Feel")]
    public float moveTime = 2.4f;
    public float shakeStrength = 1.2f;
    public AudioClip rumbleSound;
    [Range(0f, 1f)] public float rumbleVolume = 0.9f;

    public bool Opened { get; private set; }

    GemPickup gem;
    FirstPersonController player;
    bool busy, hinted, leaving;
    float keyTakenAt = -1f;
    Image fade;

    public override bool CanInteract => base.CanInteract && !Opened && !busy && !CaveRockPuzzle.IsOpen;

    void Start()
    {
        gem = FindAnyObjectByType<GemPickup>(FindObjectsInactive.Include);
        player = FindAnyObjectByType<FirstPersonController>();
        if (caveLight) caveLight.intensity = 0f;
        if (beacon) beacon.SetActive(false);
    }

    bool HasLakeKey => !needsLakeKey || gem == null || !gem.gameObject.activeInHierarchy;

    void Update()
    {
        prompt = HasLakeKey ? puzzlePrompt : lockedPrompt;

        if (HasLakeKey && !Opened && beacon && !beacon.activeSelf) beacon.SetActive(true);

        // one hint after the key, once the "Level complete" card is gone
        if (HasLakeKey && needsLakeKey && !hinted && !string.IsNullOrEmpty(keyHintToast))
        {
            if (keyTakenAt < 0f) keyTakenAt = Time.time;
            if (Time.time - keyTakenAt > 4f && !FirstPersonController.InputBlocked && Time.timeScale > 0f)
            {
                hinted = true;
                LevelHUD.Toast(keyHintToast);
            }
        }

        if (Opened && !leaving && player && enterPoint)
        {
            Vector3 d = player.transform.position - enterPoint.position;
            if (new Vector2(d.x, d.z).magnitude < enterRadius * transform.lossyScale.x) StartCoroutine(Enter());
        }
    }

    public override void Interact()
    {
        if (!HasLakeKey) { LevelHUD.Toast(lockedToast); return; }
        CaveRockPuzzle.Show(() => StartCoroutine(OpenRoutine()));
    }

    IEnumerator OpenRoutine()
    {
        busy = true;
        FirstPersonController.InputBlocked = true;
        AudioFX.Play(rumbleSound, rumbleVolume);

        Transform pivot = player ? player.cameraPivot : null;
        Quaternion pivotRot = pivot ? pivot.localRotation : Quaternion.identity;

        Vector3 from = blockingRock ? blockingRock.position : Vector3.zero;
        Quaternion fromRot = blockingRock ? blockingRock.rotation : Quaternion.identity;
        Vector3 to = from + transform.TransformVector(rockSlide);
        Quaternion toRot = fromRot * Quaternion.Euler(rockTurn);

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
                pivot.localRotation = pivotRot * Quaternion.Euler(Random.Range(-s, s), Random.Range(-s, s), Random.Range(-s, s) * 0.5f);
            }
            if (caveLight) caveLight.intensity = Mathf.Lerp(0f, caveLightIntensity, e);
            yield return null;
        }

        if (blockingRock) { blockingRock.position = to; blockingRock.rotation = toRot; }
        if (pivot) pivot.localRotation = pivotRot;
        if (caveLight) caveLight.intensity = caveLightIntensity;
        if (beacon) beacon.SetActive(false);

        Opened = true;
        busy = false;
        FirstPersonController.InputBlocked = false;
        LevelHUD.Toast(openedToast);
        yield return new WaitForSeconds(3.2f);
        if (!leaving) LevelHUD.Toast(enterToast);
    }

    IEnumerator Enter()
    {
        leaving = true;
        if (!Application.CanStreamedLevelBeLoaded(nextScene))
        {
            LevelHUD.Toast(missingSceneToast);
            yield return new WaitForSeconds(3f);
            leaving = false;
            yield break;
        }

        FirstPersonController.InputBlocked = true;
        MakeFade();
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.3f)
        {
            fade.color = new Color(0, 0, 0, t);
            yield return null;
        }
        fade.color = Color.black;
        FirstPersonController.InputBlocked = false;
        SceneManager.LoadScene(nextScene);
    }

    void MakeFade()
    {
        if (fade) return;
        var go = new GameObject("CaveFade");
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 1000;
        var img = new GameObject("Black", typeof(RectTransform)).AddComponent<Image>();
        img.transform.SetParent(go.transform, false);
        var r = img.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        img.color = new Color(0, 0, 0, 0);
        img.raycastTarget = false;
        fade = img;
    }

    void OnDrawGizmosSelected()
    {
        if (!enterPoint) return;
        Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(enterPoint.position, enterRadius * transform.lossyScale.x);
    }
}
