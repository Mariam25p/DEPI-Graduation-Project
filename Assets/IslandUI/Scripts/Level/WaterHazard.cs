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
    public Transform respawnPoint;
    public AudioClip splashSound;
    public string message = "The cold water pushes you back to the shore.";

    void Update()
    {
        if (!player || !respawnPoint) return;
        if (player.transform.position.y < waterLevel - tolerance)
        {
            AudioFX.Play(splashSound, 0.9f);
            player.Teleport(respawnPoint.position, respawnPoint.rotation);
            LevelHUD.Toast(message);
        }
    }
}
