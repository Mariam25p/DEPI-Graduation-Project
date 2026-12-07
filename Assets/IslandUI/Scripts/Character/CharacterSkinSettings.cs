using UnityEngine;

// Settings for the third-person character look (Assets/IslandUI/Resources/CharacterSkinSettings.asset).
// Untick "Use Character" to go back to plain first-person in every level.
[CreateAssetMenu(menuName = "Island UI/Character Skin Settings")]
public class CharacterSkinSettings : ScriptableObject
{
    [Tooltip("Turn the character + third-person camera on or off for the whole game.")]
    public bool useCharacter = true;

    [Tooltip("The character prefab (only its model and Animator are used).")]
    public GameObject modelPrefab;

    [Header("Model")]
    public Vector3 modelOffset = Vector3.zero;
    public float turnSpeed = 12f;
    public float sprintSpeedThreshold = 5f;

    [Header("Third-person camera")]
    public float cameraDistance = 3.2f;
    public float shoulderOffset = 0.45f;
    public float cameraHeight = 0.25f;
    public float collisionRadius = 0.25f;
    [Tooltip("Hide the model when the camera gets closer than this (e.g. against a wall).")]
    public float hideModelBelow = 0.7f;

    [Header("Footsteps (used in every level)")]
    [Tooltip("Played when walking on terrain / grass.")]
    public AudioClip[] grassSteps;
    [Tooltip("Played when walking on rocks, wood, cave floors (anything that is not terrain).")]
    public AudioClip[] stoneSteps;
    [Range(0f, 1f)] public float stepVolume = 0.5f;
}
