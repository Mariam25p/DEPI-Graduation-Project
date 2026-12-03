using System.Reflection;
using UnityEngine;

// Connects the team's third-person character (CharacterMovement3D + FreeLookCamera)
// to our level systems:
//  - freezes the character and camera while a note / pause / end screen is open
//  - uses the mouse sensitivity from the main-menu Settings
//  - plays footsteps (grass / stone) and a landing sound
//  - lets WaterHazard teleport the character back to shore
[RequireComponent(typeof(Rigidbody))]
public class ThirdPersonBridge : MonoBehaviour
{
    [Tooltip("The character's movement script (CharacterMovement3D).")]
    public MonoBehaviour movement;
    [Tooltip("The FreeLookCamera on the third-person camera.")]
    public MonoBehaviour freeLookCamera;

    [Header("Sensitivity (FreeLookCamera base values x menu setting / 2)")]
    public float baseSensitivityX = 150f;
    public float baseSensitivityY = 120f;

    [Header("Footsteps")]
    public AudioClip[] grassSteps;
    public AudioClip[] stoneSteps;
    public AudioClip landSound;
    [Range(0f, 1f)] public float stepVolume = 0.5f;
    public float walkStepInterval = 0.45f;
    public float sprintStepInterval = 0.3f;
    public float sprintSpeedThreshold = 6.5f;

    Rigidbody rb;
    Animator animator;
    bool wasBlocked;
    bool wasGrounded = true;
    float stepTimer;
    PropertyInfo groundedProp;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        if (movement) groundedProp = movement.GetType().GetProperty("IsGrounded");
    }

    void Start()
    {
        ApplySensitivity();
        FirstPersonController.LockCursor(true);
    }

    void ApplySensitivity()
    {
        if (!freeLookCamera) return;
        float mult = PlayerPrefs.GetFloat(MainMenu.SensitivityKey, 2f) / 2f;
        SetPrivate(freeLookCamera, "sensitivityX", baseSensitivityX * mult);
        SetPrivate(freeLookCamera, "sensitivityY", baseSensitivityY * mult);
    }

    static void SetPrivate(object target, string field, float value)
    {
        var f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f != null && f.FieldType == typeof(float)) f.SetValue(target, value);
    }

    void Update()
    {
        bool blocked = FirstPersonController.InputBlocked;
        if (blocked != wasBlocked)
        {
            if (movement) movement.enabled = !blocked;
            if (freeLookCamera) freeLookCamera.enabled = !blocked;
            if (blocked) Freeze();
            wasBlocked = blocked;
        }
        if (!blocked) Footsteps();
    }

    void Freeze()
    {
        rb.linearVelocity = Vector3.zero;
        if (!animator) return;
        foreach (var p in animator.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Float && (p.name == "Speed" || p.name == "VerticalSpeed")) animator.SetFloat(p.name, 0f);
            if (p.type == AnimatorControllerParameterType.Bool && p.name != "IsGrounded") animator.SetBool(p.name, false);
        }
    }

    bool Grounded => groundedProp != null ? (bool)groundedProp.GetValue(movement) : true;

    void Footsteps()
    {
        bool grounded = Grounded;
        if (grounded && !wasGrounded) { AudioFX.Play(landSound, stepVolume); stepTimer = 0f; }
        wasGrounded = grounded;

        Vector3 v = rb.linearVelocity; v.y = 0f;
        float speed = v.magnitude;
        if (!grounded || speed < 0.6f) { stepTimer = 0f; return; }

        stepTimer -= Time.deltaTime;
        if (stepTimer > 0f) return;
        stepTimer = speed > sprintSpeedThreshold ? sprintStepInterval : walkStepInterval;
        AudioFX.Play(OnTerrain() ? grassSteps : stoneSteps, stepVolume);
    }

    bool OnTerrain()
    {
        return Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)
               && hit.collider is TerrainCollider;
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        rb.linearVelocity = Vector3.zero;
        rb.position = position;
        rb.rotation = rotation;
        transform.SetPositionAndRotation(position, rotation);
    }
}
