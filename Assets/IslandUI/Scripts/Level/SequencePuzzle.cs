using UnityEngine;
using UnityEngine.Events;

// Stones must be pressed in the right order. A mistake resets the stones and costs one try.
// When the tries run out, onFailed runs (wired to LevelHUD.OnLevelFailed in the Inspector).
public class SequencePuzzle : MonoBehaviour
{
    public PuzzleStone[] order;

    [Header("Tries (0 = unlimited)")]
    public int maxAttempts = 3;

    [Header("Messages ({0} = tries left)")]
    public string correctMessage = "The stone hums softly...";
    public string wrongMessage = "The stones go dark. {0} tries left.";
    public string lastTryMessage = "The stones go dark. Last try!";
    public string solvedMessage = "Something is rising from the lake!";

    [Header("Events")]
    public UnityEvent onSolved = new UnityEvent();
    public UnityEvent onFailed = new UnityEvent();

    [Header("Sounds")]
    public AudioClip correctSound;
    public AudioClip wrongSound;

    public bool Solved { get; private set; }
    public bool Failed { get; private set; }
    public int AttemptsLeft { get; private set; }
    int progress;

    void Start()
    {
        AttemptsLeft = maxAttempts;
        LevelHUD.SetAttempts(AttemptsLeft, maxAttempts);
    }

    public void Press(PuzzleStone stone)
    {
        if (Solved || Failed) return;

        if (order[progress] == stone)
        {
            stone.SetLit(true);
            AudioFX.Play(correctSound, 0.9f);
            progress++;
            if (progress >= order.Length)
            {
                Solved = true;
                LevelHUD.SetAttempts(-1, maxAttempts);   // hide the tries counter
                LevelHUD.Toast(solvedMessage);
                onSolved?.Invoke();
            }
            else LevelHUD.Toast(correctMessage);
            return;
        }

        // Wrong stone
        foreach (var s in order) s.SetLit(false);
        progress = 0;
        AudioFX.Play(wrongSound, 0.9f);

        if (maxAttempts <= 0) { LevelHUD.Toast(string.Format(wrongMessage, "Unlimited")); return; }

        AttemptsLeft--;
        LevelHUD.SetAttempts(AttemptsLeft, maxAttempts);

        if (AttemptsLeft <= 0)
        {
            Failed = true;
            if (onFailed.GetPersistentEventCount() > 0) onFailed.Invoke();
            else LevelHUD.Instance?.OnLevelFailed();
        }
        else LevelHUD.Toast(AttemptsLeft == 1 ? lastTryMessage : string.Format(wrongMessage, AttemptsLeft));
    }
}
