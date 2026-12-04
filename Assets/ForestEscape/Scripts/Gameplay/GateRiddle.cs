using UnityEngine;

namespace ForestEscape
{
    /// <summary>
    /// Riddle stone in front of the lake gate. Press E to read the riddle and pick an answer:
    /// the right answer wakes the gate (the doorway starts to glow and you can walk through);
    /// a wrong answer costs one heart.
    /// </summary>
    public class GateRiddle : Interactable
    {
        public string title = "The Riddle of the Lake Gate";
        [TextArea(3, 8)]
        public string question =
            "I hold the whole sky, yet I never fly.\n" +
            "The moon sleeps on me and the fish call me home,\n" +
            "and the green hills hold me like a cup.\n" +
            "What am I?";
        public string[] options = { "A mirror", "A lake", "A cloud", "The night" };
        public int correctIndex = 1;
        public SceneGate gate;
        [Tooltip("The riddle can only be read after the night's rest.")]
        public RestSequence requiresRest;
        public string questEvent = "gate_riddle";
        public bool Solved { get; private set; }

        public override bool CanInteract => base.CanInteract && !Solved && (requiresRest == null || requiresRest.Done);

        public override void Interact(PlayerInteractor who)
        {
            GameUI.I?.OpenGateRiddle(this);
        }

        /// <summary>Called by the riddle window after it closes (the game is running again).</summary>
        public void Answer(int index)
        {
            if (Solved) return;
            if (index == correctIndex)
            {
                Solved = true;
                AudioManager.I?.PlaySfx("success");
                GameUI.I?.Toast("The Gate Awakens", "The right answer! The doorway to the lake is open.", "icon_gate");
                if (gate != null) gate.Unlock();
                QuestManager.I?.Notify(questEvent);
            }
            else
            {
                AudioManager.I?.PlaySfx("wrong");
                GameUI.I?.Toast("Wrong Answer", "The runes grow cold. Read the riddle again.", "icon_close");
                var gm = GameManager.I;
                if (gm != null && gm.player != null && gm.player.TryGetComponent<Health>(out var hp)) hp.Damage(1);
            }
        }
    }
}
