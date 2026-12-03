using UnityEngine;

namespace ForestEscape
{
    /// <summary>The ancient inscription at the entrance of the glade. Opens the riddle window.</summary>
    public class ReadableNote : Interactable
    {
        void Reset() { displayName = "Ancient Inscription"; verb = "Read"; }

        public override void Interact(PlayerInteractor who)
        {
            AudioManager.I?.PlaySfx("whoosh", 0.5f, 1.4f);
            GameUI.I?.OpenRiddle();
            QuestManager.I?.Notify("riddle_read");
        }
    }
}
