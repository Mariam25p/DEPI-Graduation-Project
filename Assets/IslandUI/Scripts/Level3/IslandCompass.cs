using UnityEngine;
using UnityEngine.UI;
using ForestEscape;

// The navigation compass (same look as Aisha's Level 1/2 compass) for Mariam's levels (Level 3, IslandOutside...).
// Bottom-left medallion: the needle points to the current target, the ring fills as you get closer,
// distance in metres and the target's name underneath.
// Use from code:  IslandCompass.Show(target, "Way Out");   IslandCompass.Hide();
public class IslandCompass : MonoBehaviour
{
    static IslandCompass instance;

    RectTransform root, dial, needleRoot;
    Image ring;
    Text distText, nameText;
    CanvasGroup group;

    Transform target, player;
    string targetName = "";
    float startDist = 1f;

    public static void Show(Transform t, string name)
    {
        var c = Get();
        c.target = t;
        c.targetName = name;
        c.FindPlayer();
        c.startDist = (t && c.player) ? Mathf.Max(1f, Vector3.Distance(c.player.position, t.position)) : 1f;
        if (c.ring) c.ring.fillAmount = 0f;
    }

    /// Name of what the compass points at right now ("" when hidden).
    public static string CurrentTarget => instance && instance.target ? instance.targetName : "";

    public static void Hide()
    {
        if (instance) { instance.target = null; instance.targetName = ""; }
    }

    static IslandCompass Get()
    {
        if (instance) return instance;
        instance = new GameObject("Island Compass").AddComponent<IslandCompass>();
        instance.Build();
        return instance;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void FindPlayer()
    {
        if (player) return;
        var fpc = FindAnyObjectByType<FirstPersonController>();
        if (fpc) player = fpc.transform;
    }

    void Build()
    {
        var go = new GameObject("CompassCanvas");
        go.layer = 5;
        go.transform.SetParent(transform, false);
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 15;                       // under the Level HUD (20) panels
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)go.transform;
        group = go.AddComponent<CanvasGroup>();
        group.interactable = false; group.blocksRaycasts = false;

        var med = UIKit.Rect("CompassMedallion", root);
        med.Place(new Vector2(0, 0), new Vector2(36, 34), new Vector2(210, 250));
        var d = UIKit.Img(med, "Dial", "compass_dial", Color.white);
        d.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(196, 196));
        dial = d.rectTransform;
        var n = UIKit.Txt(dial, "N", "N", UIRes.Title, 26, UIRes.Warm, TextAnchor.MiddleCenter);
        n.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 66), new Vector2(40, 40));
        var track = UIKit.Img(med, "RingTrack", "ring", new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.18f));
        track.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(214, 214));
        ring = UIKit.Img(med, "Ring", "ring", new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.95f));
        ring.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(214, 214));
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillAmount = 0f;
        ring.preserveAspect = true;
        needleRoot = UIKit.Rect("NeedleRoot", med);
        needleRoot.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(10, 10));
        var needle = UIKit.Img(needleRoot, "Needle", "needle", Color.white);
        needle.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(34, 34));
        distText = UIKit.Txt(med, "Distance", "", UIRes.Title, 28, UIRes.GoldBright, TextAnchor.MiddleCenter);
        distText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -104), new Vector2(150, 40));
        distText.Shadowed(new Color(0, 0, 0, 0.9f), 2f);
        nameText = UIKit.Txt(med, "Target", "", UIRes.Italic, 21, UIRes.Ivory, TextAnchor.MiddleCenter);
        nameText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(320, 34));
        nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
        nameText.Shadowed(new Color(0, 0, 0, 0.9f), 2f);
    }

    void LateUpdate()
    {
        FindPlayer();
        // hide while a full-screen puzzle is open (the Level HUD is hidden then) or the game is paused
        bool hudVisible = LevelHUD.Instance == null || LevelHUD.Instance.gameObject.activeInHierarchy;
        group.alpha = (hudVisible && player && !CaveRockPuzzle.IsOpen) ? 1f : 0f;
        if (!player) return;

        float yaw = player.eulerAngles.y;
        dial.localEulerAngles = new Vector3(0, 0, yaw);
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            distText.text = ""; nameText.text = "";
            needleRoot.gameObject.SetActive(false);
            return;
        }
        Vector3 dir = target.position - player.position;
        float dist = new Vector2(dir.x, dir.z).magnitude;
        float bearing = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        needleRoot.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(needleRoot.localEulerAngles.z, yaw - bearing, k));
        ring.fillAmount = Mathf.Lerp(ring.fillAmount, Mathf.Clamp01(1f - dist / startDist), 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        distText.text = dist < 4f ? "<size=20>here</size>" : $"{dist:0}<size=17> m</size>";
        nameText.text = targetName;
        needleRoot.gameObject.SetActive(dist >= 4f);
    }
}
