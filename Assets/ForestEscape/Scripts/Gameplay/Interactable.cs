using UnityEngine;

namespace ForestEscape
{
    /// <summary>Anything the player can press E on. The prompt shows "[E] {verb} {displayName}".</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public string displayName = "Object";
        public string verb = "Interact";
        public virtual bool CanInteract => isActiveAndEnabled;
        public virtual string PromptVerb => verb;
        public abstract void Interact(PlayerInteractor who);
    }
}
