using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// The level reward. Spins, bobs, and is collected with E.
public class GemPickup : Interactable
{
    public string gemId = "lake";
    public string gemName = "Lake Gem";
    public AudioClip collectSound;

    [Tooltip("What happens when the gem is picked up (gets the gem name).")]
    public UnityEvent<string> onCollected = new UnityEvent<string>();

    Vector3 basePos;
    bool collected;

    void Start() => basePos = transform.position;

    public override bool CanInteract => base.CanInteract && !collected;

    void Update()
    {
        transform.position = basePos + Vector3.up * Mathf.Sin(Time.time * 1.6f) * 0.12f;
        transform.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
    }

    public override void Interact()
    {
        collected = true;
        AudioFX.Play(collectSound);
        if (onCollected.GetPersistentEventCount() > 0) onCollected.Invoke(gemName);
        else LevelHUD.Instance?.OnGemCollected(gemName);
        gameObject.SetActive(false);
    }
}
