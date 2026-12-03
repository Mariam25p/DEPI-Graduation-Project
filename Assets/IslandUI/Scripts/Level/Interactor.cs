using UnityEngine;

// Put on the player camera: finds the Interactable in front of you and shows "[E] ..." in the HUD.
public class Interactor : MonoBehaviour
{
    public float range = 3.2f;
    public string promptPrefix = "[E]  ";
    [Tooltip("Third-person: the character. The reach is measured from the character, not the camera.")]
    public Transform player;

    void Update()
    {
        if (FirstPersonController.InputBlocked)
        {
            LevelHUD.SetPrompt(null);
            return;
        }

        Interactable target = null;
        float reach = range;
        if (player) reach += Vector3.Dot(player.position + Vector3.up * 1.2f - transform.position, transform.forward);
        var hits = Physics.RaycastAll(transform.position, transform.forward, Mathf.Max(reach, range), ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            if (player && h.collider.transform.IsChildOf(player)) continue;   // skip the character itself
            target = h.collider.GetComponentInParent<Interactable>();
            break;
        }
        if (target != null && !target.CanInteract) target = null;

        LevelHUD.SetPrompt(target != null ? promptPrefix + target.prompt : null);

        if (target != null && GameInput.Interact() && Time.frameCount != LevelHUD.LastUnblockFrame)
            target.Interact();
    }
}
