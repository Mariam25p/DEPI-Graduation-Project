using UnityEngine;

namespace ForestEscape
{
    /// <summary>Mysterious footprints that softly appear as the player gets close, leading to the glade.</summary>
    public class GlowingFootprints : MonoBehaviour
    {
        public Renderer[] prints;
        public Color color = new Color(0.55f, 1f, 0.95f, 1f);
        public float showDistance = 16f;
        public float fullDistance = 7f;
        public float glow = 1.6f;
        MaterialPropertyBlock _mpb;
        Transform _player;

        void Start()
        {
            _mpb = new MaterialPropertyBlock();
            var p = FindFirstObjectByType<FirstPersonController>();
            if (p) _player = p.transform;
            Refresh(true);
        }

        void Update() { Refresh(false); }

        void Refresh(bool force)
        {
            if (prints == null) return;
            Vector3 pp = _player ? _player.position : new Vector3(9999, 0, 9999);
            float t = Time.time;
            for (int i = 0; i < prints.Length; i++)
            {
                var r = prints[i];
                if (!r) continue;
                float d = Vector3.Distance(pp, r.transform.position);
                float a = 1f - Mathf.InverseLerp(fullDistance, showDistance, d);
                a *= 0.75f + 0.25f * Mathf.Sin(t * 2f - i * 0.45f);
                Color c = color * glow;
                c.a = Mathf.Clamp01(a) * 0.9f;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", c);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
