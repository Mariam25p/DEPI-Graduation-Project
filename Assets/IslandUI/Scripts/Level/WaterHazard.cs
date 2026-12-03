using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Sends the player back to shore if they walk into the lake.
public class WaterHazard : MonoBehaviour
{
    public float waterLevel;
    public float tolerance = 0.4f;
    public FirstPersonController player;
    [Tooltip("Used instead of 'Player' when the team's third-person character is the player.")]
    public ThirdPersonBridge character;
    public Transform respawnPoint;
    public AudioClip splashSound;
    public string message = "The cold water pushes you back to the shore.";

    void Update()
    {
        if (!respawnPoint) return;
        bool useChar = character && character.isActiveAndEnabled;
        Transform who = useChar ? character.transform : (player && player.isActiveAndEnabled ? player.transform : null);
        if (!who) return;
        if (who.position.y < waterLevel - tolerance)
        {
            AudioFX.Play(splashSound, 0.9f);
            if (useChar) character.Teleport(respawnPoint.position, respawnPoint.rotation);
            else player.Teleport(respawnPoint.position, respawnPoint.rotation);
            LevelHUD.Toast(message);
        }
    }
}
