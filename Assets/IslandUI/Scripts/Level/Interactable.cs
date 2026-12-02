using UnityEngine;

// Anything the player can look at and press E on.
public abstract class Interactable : MonoBehaviour
{
    public string prompt = "Interact";
    public virtual bool CanInteract => isActiveAndEnabled;
    public abstract void Interact();
}
