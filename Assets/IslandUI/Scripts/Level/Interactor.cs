using UnityEngine;

// Put on the player camera: finds the Interactable in front of you and shows "[E] ..." in the HUD.
public class Interactor : MonoBehaviour
{
    public float range = 3.2f;
    public string promptPrefix = "[E]  ";

    void Update()
    {
        if (FirstPersonController.InputBlocked)
        {
            LevelHUD.SetPrompt(null);
            return;
        }

        Interactable target = null;
        if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, range, ~0, QueryTriggerInteraction.Collide))
            target = hit.collider.GetComponentInParent<Interactable>();
        if (target != null && !target.CanInteract) target = null;

        LevelHUD.SetPrompt(target != null ? promptPrefix + target.prompt : null);

        if (target != null && GameInput.Interact() && Time.frameCount != LevelHUD.LastUnblockFrame)
            target.Interact();
    }
}
