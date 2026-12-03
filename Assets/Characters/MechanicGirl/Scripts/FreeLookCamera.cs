using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MysteryIsland
{
    /// <summary>
    /// Free-look third-person orbital camera controller with smooth mouse/gamepad rotation,
    /// dynamic zoom, pitch clamping, and collision avoidance/occlusion detection.
    /// Compatible with both the new Input System and legacy Input Manager.
    /// </summary>
    [AddComponentMenu("Mystery Island/Free Look Camera")]
    public class FreeLookCamera : MonoBehaviour
    {
        [Header("Target & Framing")]
        [Tooltip("The target transform the camera follows (e.g. Character).")]
        [SerializeField] private Transform target;

        [Tooltip("Offset from the target's position (e.g. eye/shoulder height pivot).")]
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.5f, 0f);

        [Header("Distance & Zoom")]
        [Tooltip("Default starting distance from target.")]
        [SerializeField] private float defaultDistance = 5f;

        [Tooltip("Minimum allowable distance when zooming in.")]
        [SerializeField] private float minDistance = 1.2f;

        [Tooltip("Maximum allowable distance when zooming out.")]
        [SerializeField] private float maxDistance = 10f;

        [Tooltip("Mouse scroll zoom sensitivity.")]
        [SerializeField] private float zoomSpeed = 2f;

        [Tooltip("Smooth time for zoom transitions.")]
        [SerializeField] private float zoomSmoothTime = 0.1f;

        [Header("Orbit & Rotation")]
        [Tooltip("Horizontal mouse sensitivity.")]
        [SerializeField] private float sensitivityX = 150f;

        [Tooltip("Vertical mouse sensitivity.")]
        [SerializeField] private float sensitivityY = 120f;

        [Tooltip("Minimum vertical angle (looking down from below).")]
        [SerializeField] private float minPitchAngle = -30f;

        [Tooltip("Maximum vertical angle (looking down from above).")]
        [SerializeField] private float maxPitchAngle = 75f;

        [Tooltip("Invert vertical look direction.")]
        [SerializeField] private bool invertY = false;

        [Tooltip("Smoothing time for camera rotation dampening.")]
        [SerializeField] private float rotationSmoothTime = 0.03f;

        [Header("Collision & Occlusion")]
        [Tooltip("Enables camera collision sphere cast to prevent clipping through walls and terrain.")]
        [SerializeField] private bool enableCollisionAvoidance = true;

        [Tooltip("Layers the camera should collide with (e.g. Default, Environment, Obstacles).")]
        [SerializeField] private LayerMask collisionLayers = ~0;

        [Tooltip("Radius of the sphere cast used for obstacle detection.")]
        [SerializeField] private float collisionRadius = 0.25f;

        [Tooltip("Minimum distance from obstacle contact point to camera.")]
        [SerializeField] private float collisionOffset = 0.15f;

        [Header("Cursor Settings")]
        [Tooltip("Whether to lock and hide the cursor during gameplay.")]
        [SerializeField] private bool lockCursor = true;

        [Tooltip("If true, Esc locks/unlocks the cursor. Off in our levels because Esc opens the Pause menu.")]
        [SerializeField] private bool escTogglesCursor = false;

        [Tooltip("If true, looking around is only active while holding the right mouse button.")]
        [SerializeField] private bool requireRightClickToRotate = false;

        // Current rotation state
        private float targetYaw;
        private float targetPitch;
        private float currentYaw;
        private float currentPitch;
        private float yawVelocity;
        private float pitchVelocity;

        // Distance / Zoom state
        private float desiredDistance;
        private float currentDistance;
        private float zoomVelocity;
        private float collisionDistanceVelocity;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void Start()
        {
            if (target == null)
            {
                // Try finding object with CharacterMovement3D or Tag 'Player'
                var movement = FindFirstObjectByType<CharacterMovement3D>();
                if (movement != null)
                {
                    target = movement.transform;
                }
                else
                {
                    var playerObj = GameObject.FindWithTag("Player");
                    if (playerObj != null)
                    {
                        target = playerObj.transform;
                    }
                }
            }

            Vector3 angles = transform.eulerAngles;
            targetYaw = angles.y;
            targetPitch = angles.x;
            currentYaw = targetYaw;
            currentPitch = targetPitch;

            desiredDistance = defaultDistance;
            currentDistance = defaultDistance;

            UpdateCursorState();
        }

        private void Update()
        {
            HandleCursorToggle();
            ReadInput(out Vector2 lookInput, out float zoomInput, out bool isRotateAllowed);

            if (isRotateAllowed)
            {
                targetYaw += lookInput.x * sensitivityX * Time.deltaTime;
                targetPitch += (invertY ? lookInput.y : -lookInput.y) * sensitivityY * Time.deltaTime;
                targetPitch = Mathf.Clamp(targetPitch, minPitchAngle, maxPitchAngle);
            }

            if (Mathf.Abs(zoomInput) > 0.001f)
            {
                desiredDistance -= zoomInput * zoomSpeed;
                desiredDistance = Mathf.Clamp(desiredDistance, minDistance, maxDistance);
            }
        }

        private void LateUpdate()
        {
            if (target == null) return;

            // Smooth rotation
            currentYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref yawVelocity, rotationSmoothTime);
            currentPitch = Mathf.SmoothDampAngle(currentPitch, targetPitch, ref pitchVelocity, rotationSmoothTime);

            Quaternion rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);

            Vector3 targetPivot = target.position + targetOffset;
            Vector3 desiredCameraPos = targetPivot - (rotation * Vector3.forward * desiredDistance);

            // Handle Collision Avoidance
            if (enableCollisionAvoidance)
            {
                float occlusionDist = CalculateOcclusionDistance(targetPivot, desiredCameraPos, desiredDistance);
                if (occlusionDist < currentDistance)
                {
                    // Snap instantly when obstructed to prevent dipping underground / clipping into geometry
                    currentDistance = occlusionDist;
                    zoomVelocity = 0f;
                }
                else
                {
                    // Smoothly recover when unobstructed
                    currentDistance = Mathf.SmoothDamp(currentDistance, occlusionDist, ref zoomVelocity, zoomSmoothTime);
                }
            }
            else
            {
                currentDistance = Mathf.SmoothDamp(currentDistance, desiredDistance, ref zoomVelocity, zoomSmoothTime);
            }

            // Compute final position and rotation
            Vector3 finalPosition = targetPivot - (rotation * Vector3.forward * currentDistance);

            transform.rotation = rotation;
            transform.position = finalPosition;
        }

        private float CalculateOcclusionDistance(Vector3 pivot, Vector3 targetCameraPos, float maxCheckDist)
        {
            Vector3 direction = (targetCameraPos - pivot).normalized;
            Ray ray = new Ray(pivot, direction);

            // Ignore target colliders if any
            if (Physics.SphereCast(ray, collisionRadius, out RaycastHit hit, maxCheckDist, collisionLayers, QueryTriggerInteraction.Ignore))
            {
                // Check if hit object is the target itself
                if (hit.transform != target && !hit.transform.IsChildOf(target))
                {
                    float minAllowableDist = Mathf.Max(collisionRadius * 0.5f, 0.1f);
                    float hitDistance = Mathf.Clamp(hit.distance - collisionOffset, minAllowableDist, maxCheckDist);
                    return hitDistance;
                }
            }

            return maxCheckDist;
        }

        private void HandleCursorToggle()
        {
            if (!escTogglesCursor) return;
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                lockCursor = !lockCursor;
                UpdateCursorState();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                lockCursor = !lockCursor;
                UpdateCursorState();
            }
#endif
        }

        private void UpdateCursorState()
        {
            if (lockCursor && !requireRightClickToRotate)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void ReadInput(out Vector2 lookInput, out float zoomInput, out bool isRotateAllowed)
        {
            lookInput = Vector2.zero;
            zoomInput = 0f;
            isRotateAllowed = !requireRightClickToRotate;

#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            var gamepad = Gamepad.current;

            if (mouse != null)
            {
                if (requireRightClickToRotate)
                {
                    isRotateAllowed = mouse.rightButton.isPressed;
                }

                if (isRotateAllowed)
                {
                    Vector2 mouseDelta = mouse.delta.ReadValue();
                    // Normalizing mouse delta sensitivity across frame rates
                    lookInput += new Vector2(mouseDelta.x * 0.1f, mouseDelta.y * 0.1f);
                }

                Vector2 scroll = mouse.scroll.ReadValue();
                if (Mathf.Abs(scroll.y) > 0.01f)
                {
                    zoomInput += Mathf.Sign(scroll.y);
                }
            }

            if (gamepad != null)
            {
                Vector2 rightStick = gamepad.rightStick.ReadValue();
                if (rightStick.sqrMagnitude > 0.01f)
                {
                    lookInput += rightStick;
                    isRotateAllowed = true;
                }

                if (gamepad.dpad.up.isPressed) zoomInput += 1f * Time.deltaTime * 5f;
                if (gamepad.dpad.down.isPressed) zoomInput -= 1f * Time.deltaTime * 5f;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (requireRightClickToRotate)
            {
                isRotateAllowed = Input.GetMouseButton(1);
            }

            if (isRotateAllowed)
            {
                lookInput = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            }

            zoomInput = Input.GetAxis("Mouse ScrollWheel");
#endif
        }

        /// <summary>
        /// Explicitly set the target transform to follow.
        /// </summary>
        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        /// <summary>
        /// Instantly sets the camera rotation and distance without smoothing.
        /// </summary>
        public void SetRotationAndDistance(float yaw, float pitch, float distance)
        {
            targetYaw = yaw;
            targetPitch = Mathf.Clamp(pitch, minPitchAngle, maxPitchAngle);
            currentYaw = targetYaw;
            currentPitch = targetPitch;
            desiredDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            currentDistance = desiredDistance;
        }

        private void OnDrawGizmosSelected()
        {
            if (target == null) return;

            Vector3 pivot = target.position + targetOffset;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(pivot, 0.15f);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(pivot, transform.position);
            Gizmos.DrawWireSphere(transform.position, collisionRadius);
        }
    }
}
