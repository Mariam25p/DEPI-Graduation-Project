using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>The reward key. Rises out of the central crystal when the puzzle is solved.</summary>
    public class LevelKey : Interactable
    {
        public FinalPortal portal;
        public float riseHeight = 1.6f;
        Vector3 _target;
        bool _ready, _taken;

        void Reset() { displayName = "Key of the Four Guardians"; verb = "Take"; }

        void OnEnable()
        {
            _target = transform.position;
            StartCoroutine(Rise());
        }

        IEnumerator Rise()
        {
            _ready = false;
            Vector3 from = _target - Vector3.up * riseHeight;
            float t = 0f;
            while (t < 2f)
            {
                t += Time.deltaTime;
                transform.position = Vector3.Lerp(from, _target, Mathf.SmoothStep(0f, 1f, t / 2f));
                transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
                yield return null;
            }
            _ready = true;
        }

        void Update()
        {
            if (!_ready || _taken) return;
            transform.Rotate(0f, 45f * Time.deltaTime, 0f, Space.World);
            transform.position = _target + Vector3.up * Mathf.Sin(Time.time * 2f) * 0.08f;
        }

        public override bool CanInteract => _ready && !_taken && base.CanInteract;

        public override void Interact(PlayerInteractor who)
        {
            if (_taken) return;
            _taken = true;
            AudioManager.I?.PlaySfx("pickup", 1f, 0.8f);
            Inventory.I?.Add("key");
            QuestManager.I?.Notify("key_taken");
            if (portal) portal.Activate();
            StartCoroutine(Vanish(who != null ? who.cam.transform : null));
        }

        IEnumerator Vanish(Transform cam)
        {
            Vector3 s = transform.localScale, p = transform.position;
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                float k = t / 0.6f;
                if (cam) transform.position = Vector3.Lerp(p, cam.position + cam.forward * 0.5f, k);
                transform.localScale = Vector3.Lerp(s, Vector3.zero, k * k);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
