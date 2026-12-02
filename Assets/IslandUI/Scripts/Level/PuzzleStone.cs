using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// One of the standing stones. Pressing it tells the puzzle.
public class PuzzleStone : Interactable
{
    public SequencePuzzle puzzle;
    public Light glow;
    public Transform gem;
    public bool IsLit { get; private set; }

    Vector3 gemBase;

    void Awake()
    {
        if (gem) gemBase = gem.localPosition;
        SetLit(false);
    }

    public override bool CanInteract => base.CanInteract && !IsLit && puzzle && !puzzle.Solved;

    public override void Interact() => puzzle.Press(this);

    public void SetLit(bool lit)
    {
        IsLit = lit;
        if (glow) glow.enabled = lit;
        if (gem && !lit) gem.localPosition = gemBase;
    }

    void Update()
    {
        if (IsLit && gem)
        {
            gem.localPosition = gemBase + Vector3.up * (0.15f + Mathf.Sin(Time.time * 2f) * 0.08f);
            gem.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
        }
    }
}
