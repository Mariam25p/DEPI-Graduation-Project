using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MysteryIsland
{
    /// <summary>
    /// Controls 3D character movement, jumping, sprinting, gravity, and rotation relative to the camera
    /// using Rigidbody and CapsuleCollider physics.
    /// Compatible with both the new Input System and legacy Input Manager.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    [AddComponentMenu("Mystery Island/Character Movement 3D")]
    public class CharacterMovement3D : MonoBehaviour
    {
        [Header("Movement Settings")]
        [Tooltip("Standard walking speed in units per second.")]
        [SerializeField] private float walkSpeed = 5f;

        [Tooltip("Running speed in units per second when sprint input is active.")]
        [SerializeField] private float sprintSpeed = 8.5f;

        [Tooltip("How quickly the character accelerates to target speed.")]
        [SerializeField] private float acceleration = 15f;

        [Tooltip("How quickly the character decelerates when no input is provided.")]
        [SerializeField] private float deceleration = 20f;

        [Tooltip("How quickly the character turns to face the movement direction (degrees per second).")]
        [SerializeField] private float rotationSpeed = 720f;

        [Header("Jump & Gravity")]
        [Tooltip("Peak jump height in units.")]
        [SerializeField] private float jumpHeight = 1.5f;

        [Tooltip("Custom downward gravity acceleration.")]
        [SerializeField] private float gravity = -20f;

        [Tooltip("Downward velocity applied when grounded to keep the character snapped to slopes and stairs.")]
        [SerializeField] private float groundedStickForce = -2f;

        [Tooltip("Maximum downward falling velocity.")]
        [SerializeField] private float terminalVelocity = -50f;

        [Tooltip("Grace period (in seconds) allowing jumping shortly after walking off a ledge.")]
        [SerializeField] private float coyoteTime = 0.15f;

        [Tooltip("Grace period (in seconds) to queue a jump before hitting the ground.")]
        [SerializeField] private float jumpBufferTime = 0.15f;

        [Header("Ground Detection")]
        [Tooltip("Layers recognized as solid ground.")]
        [SerializeField] private LayerMask groundLayers = ~0;

        [Tooltip("Extra distance below the capsule to check for ground contact.")]
        [SerializeField] private float groundCheckDistance = 0.15f;

        [Header("References & Animation")]
        [Tooltip("Reference to the camera transform used for camera-relative movement. Defaults to Camera.main if unassigned.")]
        [SerializeField] private Transform cameraTransform;

        [Tooltip("Optional Animator reference. Will auto-set parameters like 'Speed', 'IsMoving', 'IsWalking', 'IsGrounded', 'IsSprinting', and 'VerticalSpeed' if present.")]
        [SerializeField] private Animator animator;

        [Tooltip("Movement speed threshold to trigger walking/moving animation state.")]
        [SerializeField] private float movementAnimationThreshold = 0.1f;

        // Component References
        private Rigidbody rb;
        private CapsuleCollider capsuleCollider;

        // State variables
        private Vector2 moveInput;
        private bool isSprinting;
        private Vector3 currentHorizontalVelocity;
        private float verticalVelocity;
        private float currentSpeed;
        private float coyoteTimeCounter;
        private float jumpBufferCounter;
        private bool isGrounded;

        // Non-alloc buffer for ground sphere cast
        private readonly RaycastHit[] groundHits = new RaycastHit[8];

        // Animator Hash Constants (optional support)
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int IsSprintingHash = Animator.StringToHash("IsSprinting");
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int JumpHash = Animator.StringToHash("Jump");
        private static readonly int LandHash = Animator.StringToHash("Land");
        private static readonly int IsJumpingHash = Animator.StringToHash("IsJumping");

        public bool IsGrounded => isGrounded;
        public float CurrentSpeed => currentSpeed;
        public float VerticalVelocity => verticalVelocity;
        public bool CanJump => coyoteTimeCounter > 0f;
        public float JumpHeight { get => jumpHeight; set => jumpHeight = value; }
        public float Gravity { get => gravity; set => gravity = value; }
        public Animator Animator => animator;

        public Vector3 Velocity
        {
            get
            {
#if UNITY_6000_0_OR_NEWER
                return rb != null ? rb.linearVelocity : Vector3.zero;
#else
                return rb != null ? rb.velocity : Vector3.zero;
#endif
            }
        }

        public Rigidbody Rigidbody => rb;
        public CapsuleCollider CapsuleCollider => capsuleCollider;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            capsuleCollider = GetComponent<CapsuleCollider>();

            if (rb != null)
            {
                // Freeze rotations so physics forces don't topple the character
                rb.freezeRotation = true;
                rb.useGravity = false; // We use custom gravity for tight, predictable control
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }

            if (capsuleCollider == null)
            {
                capsuleCollider = gameObject.AddComponent<CapsuleCollider>();
                capsuleCollider.height = 2f;
                capsuleCollider.radius = 0.5f;
                capsuleCollider.center = new Vector3(0f, 1f, 0f);
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        private void Update()
        {
            // Fallback camera check if main camera was spawned/enabled after Awake
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            ReadInput(out moveInput, out isSprinting, out bool jumpPressed);
            HandleJumpBuffer(jumpPressed);
            UpdateAnimator(moveInput, isSprinting);
        }

        private void FixedUpdate()
        {
            HandleGroundedCheck();
            HandleMovement();
            HandleGravityAndJump();
            ApplyVelocity();
        }

        private void HandleGroundedCheck()
        {
            bool wasGrounded = isGrounded;
            isGrounded = CheckGrounded();

            if (isGrounded)
            {
                coyoteTimeCounter = coyoteTime;
                if (verticalVelocity < 0f)
                {
                    verticalVelocity = groundedStickForce;
                }

                if (!wasGrounded && animator != null && animator.isInitialized)
                {
                    animator.SetTrigger(LandHash);
                }
            }
            else
            {
                coyoteTimeCounter -= Time.fixedDeltaTime;
            }
        }

        private bool CheckGrounded()
        {
            if (capsuleCollider == null) return false;

            // Compute bottom hemisphere center of the capsule in world space
            Vector3 worldCenter = transform.TransformPoint(capsuleCollider.center);
            float halfHeight = Mathf.Max(capsuleCollider.height * 0.5f, capsuleCollider.radius);
            Vector3 bottomCenter = worldCenter - Vector3.up * (halfHeight - capsuleCollider.radius);

            // Cast downwards from slightly above the bottom sphere
            float radius = capsuleCollider.radius * 0.9f;
            Vector3 castOrigin = bottomCenter + Vector3.up * radius;
            float castDistance = radius + groundCheckDistance;

            int hitCount = Physics.SphereCastNonAlloc(
                castOrigin,
                radius,
                Vector3.down,
                groundHits,
                castDistance,
                groundLayers,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = groundHits[i].collider;
                if (col != null && col != capsuleCollider && !col.transform.IsChildOf(transform))
                {
                    return true;
                }
            }

            return false;
        }

        private void HandleJumpBuffer(bool jumpPressed)
        {
            if (jumpPressed)
            {
                jumpBufferCounter = jumpBufferTime;
            }
            else
            {
                jumpBufferCounter -= Time.deltaTime;
            }
        }

        private void HandleMovement()
        {
            Vector3 moveDirection = Vector3.zero;

            if (moveInput.sqrMagnitude > 0.001f)
            {
                if (cameraTransform != null)
                {
                    Vector3 camForward = cameraTransform.forward;
                    Vector3 camRight = cameraTransform.right;

                    camForward.y = 0f;
                    camRight.y = 0f;
                    camForward.Normalize();
                    camRight.Normalize();

                    moveDirection = (camForward * moveInput.y + camRight * moveInput.x).normalized;
                }
                else
                {
                    moveDirection = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
                }

                // Smoothly rotate character towards movement direction
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                Quaternion newRotation = Quaternion.RotateTowards(rb.rotation, targetRotation, rotationSpeed * Time.fixedDeltaTime);
                rb.MoveRotation(newRotation);
            }

            // Determine target speed
            float targetSpeed = 0f;
            if (moveInput.sqrMagnitude > 0.001f)
            {
                targetSpeed = isSprinting ? sprintSpeed : walkSpeed;
            }

            Vector3 targetHorizontalVelocity = moveDirection * targetSpeed;
            float rate = (targetSpeed > 0.001f) ? acceleration : deceleration;

            currentHorizontalVelocity = Vector3.MoveTowards(
                currentHorizontalVelocity,
                targetHorizontalVelocity,
                rate * Time.fixedDeltaTime
            );

            currentSpeed = currentHorizontalVelocity.magnitude;
        }

        private void HandleGravityAndJump()
        {
            // Check for jump execution
            if (jumpBufferCounter > 0f && coyoteTimeCounter > 0f)
            {
                // Calculate jump velocity: v = sqrt(2 * g * h)
                verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
                jumpBufferCounter = 0f;
                coyoteTimeCounter = 0f;

                if (animator != null && animator.isInitialized)
                {
                    animator.SetTrigger(JumpHash);
                }
            }

            // Apply gravity when not grounded or moving upwards
            if (!isGrounded || verticalVelocity > 0f)
            {
                verticalVelocity += gravity * Time.fixedDeltaTime;
                if (verticalVelocity < terminalVelocity)
                {
                    verticalVelocity = terminalVelocity;
                }
            }
        }

        private void ApplyVelocity()
        {
            if (rb == null) return;

            Vector3 targetVelocity = new Vector3(
                currentHorizontalVelocity.x,
                verticalVelocity,
                currentHorizontalVelocity.z
            );

#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = targetVelocity;
#else
            rb.velocity = targetVelocity;
#endif
        }

        private void UpdateAnimator(Vector2 input, bool sprinting)
        {
            if (animator == null) return;

            if (animator.isInitialized)
            {
                bool isMoving = currentSpeed > movementAnimationThreshold || input.sqrMagnitude > 0.001f;

                animator.SetFloat(SpeedHash, currentSpeed);
                animator.SetBool(IsMovingHash, isMoving);
                animator.SetBool(IsWalkingHash, isMoving && !sprinting);
                animator.SetBool(IsGroundedHash, isGrounded);
                animator.SetBool(IsSprintingHash, isMoving && sprinting);
                animator.SetFloat(VerticalSpeedHash, verticalVelocity);
                animator.SetBool(IsJumpingHash, !isGrounded && verticalVelocity > 0f);
            }
        }

        /// <summary>
        /// Reads input across Unity's Input System and legacy Input Manager.
        /// </summary>
        private void ReadInput(out Vector2 input, out bool sprinting, out bool jumpPressed)
        {
            input = Vector2.zero;
            sprinting = false;
            jumpPressed = false;

#if ENABLE_INPUT_SYSTEM
            // New Input System
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;

            if (keyboard != null)
            {
                float x = 0f;
                float y = 0f;

                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;

                input += new Vector2(x, y);

                if (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
                {
                    sprinting = true;
                }

                if (keyboard.spaceKey.wasPressedThisFrame)
                {
                    jumpPressed = true;
                }
            }

            if (gamepad != null)
            {
                Vector2 stickInput = gamepad.leftStick.ReadValue();
                if (stickInput.sqrMagnitude > 0.01f)
                {
                    input += stickInput;
                }

                if (gamepad.leftStickButton.isPressed || gamepad.rightTrigger.isPressed)
                {
                    sprinting = true;
                }

                if (gamepad.buttonSouth.wasPressedThisFrame)
                {
                    jumpPressed = true;
                }
            }

            if (input.sqrMagnitude > 1f)
            {
                input.Normalize();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager
            float x = Input.GetAxisRaw("Horizontal");
            float y = Input.GetAxisRaw("Vertical");
            input = new Vector2(x, y);
            if (input.sqrMagnitude > 1f)
            {
                input.Normalize();
            }

            sprinting = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            jumpPressed = Input.GetButtonDown("Jump") || Input.GetKeyDown(KeyCode.Space);
#endif
        }

        /// <summary>
        /// Requests a jump execution. Can be triggered by input, UI buttons, or external events.
        /// </summary>
        public void Jump()
        {
            jumpBufferCounter = jumpBufferTime;
        }

        /// <summary>
        /// Manually triggers the landing animation on the Animator if present.
        /// </summary>
        public void Land()
        {
            if (animator != null && animator.isInitialized)
            {
                animator.SetTrigger(LandHash);
            }
        }

        /// <summary>
        /// Sets a custom camera transform if dynamically switched.
        /// </summary>
        public void SetCameraTransform(Transform newCameraTransform)
        {
            cameraTransform = newCameraTransform;
        }

        /// <summary>
        /// Sets or updates the Animator reference dynamically.
        /// </summary>
        public void SetAnimator(Animator newAnimator)
        {
            animator = newAnimator;
        }
    }
}
