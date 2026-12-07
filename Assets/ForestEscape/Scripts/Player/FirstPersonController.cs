using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ForestEscape
{
    /// <summary>First-person movement: WASD, Shift run, Space jump, mouse look, head bob, footsteps, fall damage.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        public Transform cameraRoot;
        public Camera playerCamera;

        [Header("Movement")]
        public float walkSpeed = 3.4f;
        public float runSpeed = 6.2f;
        public float jumpHeight = 1.1f;
        public float gravity = -19f;
        public float acceleration = 12f;

        [Header("Look")]
        public float baseSensitivity = 0.12f;
        public float maxPitch = 85f;

        [Header("Feel")]
        public float eyeHeight = 1.62f;
        public float bobAmount = 0.045f;
        public float bobSpeed = 9f;
        public float stepDistance = 2.1f;
        public float fallDamageHeight = 5f;
        public float killY = -25f;

        CharacterController _cc;
        Vector3 _velocity;
        Vector3 _planar;
        float _yaw, _pitch, _bobT, _stepAcc;
        bool _wasGrounded = true;
        float _airStartY;
        Vector3 _lastSafePos;
        float _safeTimer;
        bool _wakingUp;

        public bool IsMoving => _planar.sqrMagnitude > 0.2f;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
            if (cameraRoot == null && playerCamera != null) cameraRoot = playerCamera.transform;
            _yaw = transform.eulerAngles.y;
            _lastSafePos = transform.position;
        }

        public void SetCameraActive(bool on)
        {
            if (playerCamera != null) playerCamera.gameObject.SetActive(on);
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            _cc.enabled = false;
            transform.position = pos;
            _cc.enabled = true;
            _yaw = yaw; _pitch = 0f;
            _velocity = Vector3.zero; _planar = Vector3.zero;
            _lastSafePos = pos;
            _airStartY = pos.y;
            ApplyLook();
        }

        // ---------------------------------------------------------------- wake-up intro
        public void BeginWakeUp()
        {
            _wakingUp = true;
            _pitch = -70f;
            if (cameraRoot) cameraRoot.localPosition = new Vector3(0f, 0.35f, 0f);
            ApplyLook();
        }

        public IEnumerator WakeUpRoutine(float duration)
        {
            float t = 0f;
            float startPitch = _pitch;
            float roll = 12f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                _pitch = Mathf.Lerp(startPitch, 4f, k);
                if (cameraRoot)
                {
                    cameraRoot.localPosition = new Vector3(0f, Mathf.Lerp(0.35f, eyeHeight, k), 0f);
                    cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, Mathf.Lerp(roll, 0f, k));
                }
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                yield return null;
            }
            _wakingUp = false;
            ApplyLook();
        }

        // ---------------------------------------------------------------- update
        void Update()
        {
            var gm = GameManager.I;
            bool canControl = gm == null || gm.State == GameState.Playing;
            if (_wakingUp) return;

            Vector2 move = Vector2.zero;
            bool run = false, jump = false;
            if (canControl)
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                if (kb != null)
                {
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1;
                    run = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                    jump = kb.spaceKey.wasPressedThisFrame;
                }
                if (mouse != null)
                {
                    Vector2 d = mouse.delta.ReadValue() * baseSensitivity * SettingsData.Sensitivity;
                    _yaw += d.x;
                    _pitch = Mathf.Clamp(_pitch - d.y, -maxPitch, maxPitch);
                }
                var pad = Gamepad.current;
                if (pad != null)
                {
                    move += pad.leftStick.ReadValue();
                    Vector2 r = pad.rightStick.ReadValue() * 160f * Time.deltaTime * SettingsData.Sensitivity;
                    _yaw += r.x; _pitch = Mathf.Clamp(_pitch - r.y, -maxPitch, maxPitch);
                    run |= pad.leftStickButton.isPressed;
                    jump |= pad.buttonSouth.wasPressedThisFrame;
                }
            }
            move = Vector2.ClampMagnitude(move, 1f);

            bool grounded = _cc.isGrounded;
            float speed = run ? runSpeed : walkSpeed;
            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * speed;
            _planar = Vector3.Lerp(_planar, wish, 1f - Mathf.Exp(-acceleration * Time.deltaTime));

            if (grounded)
            {
                if (_velocity.y < 0f) _velocity.y = -2f;
                if (jump) _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            _velocity.y += gravity * Time.deltaTime;

            _cc.Move((_planar + Vector3.up * _velocity.y) * Time.deltaTime);
            ApplyLook();
            HandleLanding(grounded);
            HandleBobAndSteps(grounded);

            if (transform.position.y < killY) Respawn();
        }

        void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraRoot) cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        void HandleLanding(bool groundedBefore)
        {
            bool grounded = _cc.isGrounded;
            if (!grounded && _wasGrounded) _airStartY = transform.position.y;
            if (!grounded) _airStartY = Mathf.Max(_airStartY, transform.position.y);
            if (grounded && !_wasGrounded)
            {
                float fall = _airStartY - transform.position.y;
                if (fall > fallDamageHeight)
                {
                    int dmg = 1 + Mathf.FloorToInt((fall - fallDamageHeight) / 5f);
                    if (TryGetComponent<Health>(out var hp)) hp.Damage(dmg);
                }
                if (fall > 1.2f) AudioManager.I?.PlaySfx("step", 0.9f, 0.7f);
            }
            if (grounded)
            {
                _safeTimer += Time.deltaTime;
                if (_safeTimer > 1f) { _safeTimer = 0f; _lastSafePos = transform.position; }
            }
            _wasGrounded = grounded;
        }

        void HandleBobAndSteps(bool grounded)
        {
            if (!cameraRoot) return;
            float planarSpeed = new Vector3(_planar.x, 0f, _planar.z).magnitude;
            Vector3 basePos = new Vector3(0f, eyeHeight, 0f);
            if (grounded && planarSpeed > 0.5f)
            {
                _bobT += Time.deltaTime * bobSpeed * (planarSpeed / walkSpeed);
                basePos.y += Mathf.Sin(_bobT) * bobAmount;
                basePos.x += Mathf.Cos(_bobT * 0.5f) * bobAmount * 0.6f;
                _stepAcc += planarSpeed * Time.deltaTime;
                if (_stepAcc > stepDistance)
                {
                    _stepAcc = 0f;
                    // Mariam: use the team footstep clips (Resources/CharacterSkinSettings); fall back to the synth step.
                    if (!global::IslandFootsteps.Play(transform.position))
                        AudioManager.I?.PlaySfx("step", 0.35f, Random.Range(0.85f, 1.15f));
                }
            }
            cameraRoot.localPosition = Vector3.Lerp(cameraRoot.localPosition, basePos, 1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        void Respawn()
        {
            if (TryGetComponent<Health>(out var hp)) hp.Damage(1);
            Teleport(_lastSafePos + Vector3.up * 0.5f, _yaw);
        }
    }
}
