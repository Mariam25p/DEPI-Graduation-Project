using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// A paper with a clue. Opens the Note panel in the HUD.
public class NoteInteractable : Interactable
{
    public string title = "Old Note";
    [TextArea(4, 10)] public string body;

    public override void Interact() => LevelHUD.Instance?.ShowNote(title, body);
}
