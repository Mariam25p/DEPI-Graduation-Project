using UnityEngine;
using UnityEngine.InputSystem;

namespace ForestEscape
{
    /// <summary>
    /// Lets the player press E on things. No precise aiming needed: anything within reach
    /// (nearRadius) counts, preferring what is in front of the camera. Aiming still wins if you look straight at something.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public Camera cam;
        public float range = 4f;          // look-at distance
        public float nearRadius = 2.8f;   // "close enough" distance
        public float radius = 0.25f;
        public LayerMask mask = ~(1 << 2); // everything except Ignore Raycast

        public Interactable Current { get; private set; }
        readonly Collider[] _hits = new Collider[48];

        void Awake()
        {
            if (cam == null) cam = GetComponentInChildren<Camera>(true);
        }

        void Update()
        {
            var gm = GameManager.I;
            if (gm != null && gm.State != GameState.Playing || cam == null || !cam.isActiveAndEnabled)
            {
                SetCurrent(null);
                return;
            }

            Interactable found = null;
            Vector3 eye = cam.transform.position;

            // 1) whatever you look at
            var ray = new Ray(eye, cam.transform.forward);
            if (Physics.SphereCast(ray, radius, out var hit, range, mask, QueryTriggerInteraction.Ignore))
            {
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null && it.CanInteract) found = it;
            }

            // 2) otherwise the best thing within reach around you
            if (found == null)
            {
                Vector3 flatFwd = cam.transform.forward; flatFwd.y = 0f;
                int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.9f, nearRadius, _hits, mask, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var c = _hits[i];
                    var it = c.GetComponentInParent<Interactable>();
                    if (it == null || !it.CanInteract) continue;
                    Vector3 cp = c.bounds.ClosestPoint(eye);
                    float d = Vector3.Distance(new Vector3(eye.x, 0, eye.z), new Vector3(cp.x, 0, cp.z));
                    Vector3 to = c.bounds.center - eye; to.y = 0f;
                    float ang = to.sqrMagnitude > 0.0001f && flatFwd.sqrMagnitude > 0.0001f ? Vector3.Angle(flatFwd, to) : 0f;
                    if (ang > 110f && d > 1.3f) continue;
                    float score = d + ang / 45f;
                    if (score < best) { best = score; found = it; }
                }
            }
            SetCurrent(found);

            bool pressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                        || (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
            if (pressed && Current != null) Current.Interact(this);
        }

        void SetCurrent(Interactable i)
        {
            if (Current == i) { if (i != null) GameUI.I?.ShowPrompt(i.PromptVerb, i.displayName); return; }
            Current = i;
            if (i == null) GameUI.I?.HidePrompt();
            else GameUI.I?.ShowPrompt(i.PromptVerb, i.displayName);
        }
    }
}
