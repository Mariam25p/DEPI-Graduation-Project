using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>One of the four stone guardians. Element: 0 Wind, 1 Water, 2 Earth, 3 Fire.</summary>
    public class GuardianStatue : Interactable
    {
        [Range(0, 3)] public int element;
        [Tooltip("Crystal / rune renderers that glow when the guardian is awake")]
        public Renderer[] glowRenderers;
        public Light glowLight;
        public ParticleSystem sparkles;
        public Transform model;
        public SpriteRenderer floatingRune;
        public float litLightIntensity = 5f;
        public float emission = 4f;

        public bool Lit { get; private set; }
        MaterialPropertyBlock _mpb;
        Coroutine _fade;
        float _level; // 0..1
        Vector3 _modelScale;

        void Reset() { verb = "Activate Guardian"; }

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (model) _modelScale = model.localScale;
        }

        void Start() { Apply(0f, UIRes.ElementColors[element]); }

        public override bool CanInteract => base.CanInteract && (GuardianPuzzle.I == null || !GuardianPuzzle.I.Solved);

        public override void Interact(PlayerInteractor who)
        {
            GuardianPuzzle.I?.Activate(this);
        }

        public void SetLit(bool on)
        {
            Lit = on;
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(Fade(on ? 1f : 0f, UIRes.ElementColors[element], on ? 0.6f : 0.35f));
            if (on)
            {
                if (sparkles) sparkles.Play();
                if (model) StartCoroutine(Nod());
            }
            else if (sparkles) sparkles.Stop();
        }

        public void FlashWrong()
        {
            if (_fade != null) StopCoroutine(_fade);
            _fade = StartCoroutine(WrongFlash());
        }

        IEnumerator WrongFlash()
        {
            Color red = UIRes.Danger;
            float t = 0f;
            while (t < 0.5f) { t += Time.deltaTime; Apply(Mathf.PingPong(t * 6f, 1f) * 0.8f, red); yield return null; }
            Apply(Lit ? 1f : 0f, UIRes.ElementColors[element]);
        }

        IEnumerator Fade(float target, Color c, float dur)
        {
            float start = _level, t = 0f;
            while (t < dur) { t += Time.deltaTime; Apply(Mathf.Lerp(start, target, t / dur), c); yield return null; }
            Apply(target, c);
        }

        IEnumerator Nod()
        {
            float t = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                float s = 1f + Mathf.Sin(t / 0.5f * Mathf.PI) * 0.06f;
                model.localScale = _modelScale * s;
                yield return null;
            }
            model.localScale = _modelScale;
        }

        void Apply(float level, Color c)
        {
            _level = level;
            if (glowLight)
            {
                glowLight.color = c;
                glowLight.intensity = Mathf.Lerp(0.15f, litLightIntensity, level);
                glowLight.enabled = true;
            }
            if (floatingRune)
            {
                Color dim = new Color(c.r, c.g, c.b, 0.6f);
                Color lit = new Color(Mathf.Min(1f, c.r * 1.25f + 0.15f), Mathf.Min(1f, c.g * 1.25f + 0.15f), Mathf.Min(1f, c.b * 1.25f + 0.15f), 1f);
                floatingRune.color = Color.Lerp(dim, lit, level);
            }
            if (glowRenderers == null) return;
            foreach (var r in glowRenderers)
            {
                if (!r) continue;
                r.GetPropertyBlock(_mpb);
                var m = r.sharedMaterial;
                if (m != null && m.HasProperty("_EmissionColor"))
                    _mpb.SetColor("_EmissionColor", c * Mathf.Lerp(0.05f, emission, level));
                if (m != null && m.shader != null && m.shader.name.Contains("Unlit") && m.HasProperty("_BaseColor"))
                {
                    Color b = Color.Lerp(c * 0.35f, c * (1f + emission * 0.6f), level);
                    b.a = Mathf.Lerp(0.55f, 1f, level);
                    _mpb.SetColor("_BaseColor", b);
                }
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
