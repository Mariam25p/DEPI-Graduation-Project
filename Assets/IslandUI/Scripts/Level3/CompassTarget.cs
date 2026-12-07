using UnityEngine;

// Put on anything the compass should lead to (e.g. the temple).
// On start the compass points here; when the player arrives, a message shows once.
public class CompassTarget : MonoBehaviour
{
    public string label = "Ancient Temple";
    public bool showOnStart = true;
    [Tooltip("Seconds to wait before pointing here (lets the welcome messages show first).")]
    public float startDelay = 0.5f;
    [Tooltip("How close (metres) counts as arrived.")]
    public float arriveRadius = 10f;
    [TextArea] public string arriveToast = "You found the ancient temple!";
    public bool hideCompassOnArrive = false;

    Transform player;
    bool arrived;

    void Start()
    {
        if (showOnStart) Invoke(nameof(Point), startDelay);
    }

    public void Point() => IslandCompass.Show(transform, label);

    void Update()
    {
        if (arrived) return;
        if (!player)
        {
            var fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc) player = fpc.transform; else return;
        }
        Vector3 d = player.position - transform.position;
        if (new Vector2(d.x, d.z).magnitude > arriveRadius) return;
        arrived = true;
        if (!string.IsNullOrEmpty(arriveToast)) LevelHUD.Toast(arriveToast);
        if (hideCompassOnArrive) IslandCompass.Hide();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.4f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, arriveRadius);
    }
}
