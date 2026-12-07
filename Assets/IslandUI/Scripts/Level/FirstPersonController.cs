using UnityEngine;

// Simple first-person player: WASD, mouse look, Shift sprint, Space jump.
// Mouse sensitivity comes from the main menu Settings.
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraPivot;
    public float walkSpeed = 4.5f;
    public float sprintSpeed = 7.5f;
    public float jumpHeight = 1.1f;
    public float gravity = -20f;

    [Header("Sounds")]
    public AudioClip[] grassSteps;
    public AudioClip[] stoneSteps;
    public AudioClip landSound;
    public float stepVolume = 0.5f;
    public float walkStepInterval = 0.5f;
    public float sprintStepInterval = 0.34f;

    // Set by the HUD while a note, pause or end screen is open.
    public static bool InputBlocked;

    CharacterController cc;
    float pitch;
    float verticalSpeed;
    float sensitivity;
    float stepTimer;
    bool wasGrounded = true;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        sensitivity = PlayerPrefs.GetFloat(MainMenu.SensitivityKey, 2f);
        InputBlocked = false;
    }

    void Start() => LockCursor(true);

    /// Re-reads the mouse sensitivity (after it was changed in the pause menu's Settings).
    public void RefreshSensitivity() => sensitivity = PlayerPrefs.GetFloat(MainMenu.SensitivityKey, 2f);

    public static void LockCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void Update()
    {
        if (!InputBlocked)
        {
            Vector2 look = GameInput.Look() * sensitivity;
            transform.Rotate(0f, look.x, 0f);
            pitch = Mathf.Clamp(pitch - look.y, -80f, 80f);
            if (cameraPivot) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        Vector2 input = InputBlocked ? Vector2.zero : GameInput.Move();
        Vector3 move = transform.right * input.x + transform.forward * input.y;
        if (move.sqrMagnitude > 1f) move.Normalize();
        float speed = GameInput.Sprint() ? sprintSpeed : walkSpeed;

        if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        if (!InputBlocked && cc.isGrounded && GameInput.Jump())
            verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);
        verticalSpeed += gravity * Time.deltaTime;

        float fallSpeed = verticalSpeed;
        cc.Move((move * speed + Vector3.up * verticalSpeed) * Time.deltaTime);

        // Footsteps: grass on terrain, stone on anything else.
        bool grounded = cc.isGrounded;
        if (grounded && move.sqrMagnitude > 0.01f)
        {
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                stepTimer = GameInput.Sprint() ? sprintStepInterval : walkStepInterval;
                AudioFX.Play(OnTerrain() ? grassSteps : stoneSteps, stepVolume);
            }
        }
        else stepTimer = 0.1f;

        if (grounded && !wasGrounded && fallSpeed < -6f) AudioFX.Play(landSound, stepVolume);
        wasGrounded = grounded;
    }

    bool OnTerrain()
    {
        if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider is TerrainCollider;
        return true;
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        cc.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        verticalSpeed = 0f;
        pitch = 0f;
        if (cameraPivot) cameraPivot.localRotation = Quaternion.identity;
        cc.enabled = true;
    }
}
