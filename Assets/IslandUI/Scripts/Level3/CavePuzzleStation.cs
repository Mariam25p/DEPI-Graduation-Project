using UnityEngine;

// The box in the cave. Press E to open the card-matching puzzle (Level3_Puzzle) on top of the cave.
public class CavePuzzleStation : Interactable
{
    public CaveLevelManager manager;

    void Reset() { prompt = "Solve the Cave Puzzle"; }

    public override bool CanInteract => base.CanInteract && manager && !manager.Solved && !manager.PuzzleOpen;

    public override void Interact()
    {
        if (manager) manager.OpenPuzzle();
    }
}
