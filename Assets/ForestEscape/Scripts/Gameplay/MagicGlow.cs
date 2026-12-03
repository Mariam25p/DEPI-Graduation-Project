using UnityEngine;

namespace ForestEscape
{
    /// <summary>Soft breathing glow for mushrooms, crystals and runes.</summary>
    public class MagicGlow : MonoBehaviour
    {
        public Light glowLight;
        public Renderer[] renderers;
        public Color color = new Color(0.4f, 1f, 0.95f);
        public float lightIntensity = 1.5f;
        public float emission = 2.5f;
        public string colorProperty = "_EmissionColor";
        public float speed = 1.2f;
        public float depth = 0.35f;
        MaterialPropertyBlock _mpb;
        float _phase;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            _phase = Random.value * 10f;
        }

        void Update()
        {
            float k = 1f - depth + depth * (0.5f + 0.5f * Mathf.Sin(Time.time * speed + _phase));
            if (glowLight) glowLight.intensity = lightIntensity * k;
            if (renderers == null) return;
            foreach (var r in renderers)
            {
                if (!r || !r.isVisible) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(colorProperty, color * (emission * k));
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
