using UnityEngine;

namespace ForestEscape
{
    /// <summary>Bobbing, camera-facing icon used above items and quest locations.</summary>
    public class FloatingMarker : MonoBehaviour
    {
        public float bobHeight = 0.12f;
        public float bobSpeed = 2.2f;
        public float pulse = 0.08f;
        public float hideWhenCloserThan = 0f;
        public float maxVisibleDistance = 80f;
        Vector3 _base;
        Vector3 _scale;
        float _phase;
        Renderer[] _renderers;

        void Start()
        {
            _base = transform.localPosition;
            _scale = transform.localScale;
            _phase = Random.value * 10f;
            _renderers = GetComponentsInChildren<Renderer>();
        }

        void LateUpdate()
        {
            float t = Time.time * bobSpeed + _phase;
            transform.localPosition = _base + Vector3.up * Mathf.Sin(t) * bobHeight;
            transform.localScale = _scale * (1f + Mathf.Sin(t * 1.7f) * pulse);
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 fwd = transform.position - cam.transform.position;
            if (fwd.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            float d = fwd.magnitude;
            bool vis = d > hideWhenCloserThan && d < maxVisibleDistance;
            foreach (var r in _renderers) if (r) r.enabled = vis;
        }
    }
}
