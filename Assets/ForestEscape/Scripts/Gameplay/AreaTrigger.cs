using UnityEngine;
using UnityEngine.Events;

namespace ForestEscape
{
    /// <summary>Invisible zone: announces a new area and/or sends a quest event when the player walks in.</summary>
    public class AreaTrigger : MonoBehaviour
    {
        public string areaName;
        public string questEvent;
        public bool once = true;
        [Tooltip("Bright magic flash when walking through (used by the gate portal)")]
        public bool portalFlash;
        public UnityEvent onEnter;
        bool _done;

        void OnTriggerEnter(Collider other)
        {
            if (_done && once) return;
            if (other.GetComponentInParent<FirstPersonController>() == null) return;
            var gm = GameManager.I;
            if (gm != null && gm.State == GameState.MainMenu) return;
            _done = true;
            if (portalFlash) { GameUI.I?.PortalFlash(); AudioManager.I?.PlaySfx("whoosh", 1f, 0.8f); }
            if (!string.IsNullOrEmpty(areaName)) GameUI.I?.AnnounceArea(areaName);
            if (!string.IsNullOrEmpty(questEvent)) QuestManager.I?.Notify(questEvent);
            onEnter?.Invoke();
        }
    }
}
