using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>
    /// Smooth day -> night -> day for the rest areas between levels. Night is dark blue but never black:
    /// the "night objects" (fireflies, path lanterns, campfire glow) switch on so the forest stays visible.
    /// Only this scene's lighting is changed.
    /// </summary>
    public class DayNight : MonoBehaviour
    {
        public Light sun;
        [Tooltip("Turned on when night falls, off again in the morning (fireflies, lantern lights...).")]
        public GameObject[] nightObjects = new GameObject[0];

        [Header("Night look")]
        public float nightSunIntensity = 0.4f;
        public Color nightSunColor = new Color(0.55f, 0.65f, 1f);
        public Color nightSky = new Color(0.32f, 0.38f, 0.6f);
        public Color nightEquator = new Color(0.22f, 0.26f, 0.4f);
        public Color nightGround = new Color(0.1f, 0.1f, 0.15f);
        public Color nightFog = new Color(0.12f, 0.15f, 0.26f);
        public float nightFogDensity = 0.008f;
        public float nightSkyExposure = 0.4f;

        public bool IsNight { get; private set; }
        public float Amount { get; private set; } // 0 = day, 1 = night

        float _daySun; Color _daySunColor, _daySky, _dayEq, _dayGround, _dayFog; float _dayFogDensity, _daySkyExposure = 1f; Color _dayTint = Color.gray;
        Material _sky;
        Coroutine _co;

        void Start()
        {
            if (sun == null) sun = RenderSettings.sun;
            if (sun) { _daySun = sun.intensity; _daySunColor = sun.color; }
            _daySky = RenderSettings.ambientSkyColor;
            _dayEq = RenderSettings.ambientEquatorColor;
            _dayGround = RenderSettings.ambientGroundColor;
            _dayFog = RenderSettings.fogColor;
            _dayFogDensity = RenderSettings.fogDensity;
            if (RenderSettings.skybox != null)
            {
                _sky = new Material(RenderSettings.skybox); // a copy, so the skybox asset is never changed
                RenderSettings.skybox = _sky;
                if (_sky.HasProperty("_Exposure")) _daySkyExposure = _sky.GetFloat("_Exposure");
                if (_sky.HasProperty("_Tint")) _dayTint = _sky.GetColor("_Tint");
            }
            foreach (var o in nightObjects) if (o) o.SetActive(false);
            Apply(0f);
        }

        public void StartDusk(float seconds) => Run(1f, seconds);
        public void StartDawn(float seconds) => Run(0f, seconds);

        void Run(float target, float seconds)
        {
            if (_co != null) StopCoroutine(_co);
            _co = StartCoroutine(Blend(target, seconds));
        }

        IEnumerator Blend(float target, float seconds)
        {
            if (target > 0.5f) foreach (var o in nightObjects) if (o) o.SetActive(true);
            float from = Amount;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds))
            {
                Apply(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t)));
                yield return null;
            }
            Apply(target);
            IsNight = target > 0.5f;
            if (!IsNight) foreach (var o in nightObjects) if (o) o.SetActive(false);
            _co = null;
        }

        void Apply(float k)
        {
            Amount = k;
            if (sun)
            {
                sun.intensity = Mathf.Lerp(_daySun, nightSunIntensity, k);
                sun.color = Color.Lerp(_daySunColor, nightSunColor, k);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(_daySky, nightSky, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(_dayEq, nightEquator, k);
            RenderSettings.ambientGroundColor = Color.Lerp(_dayGround, nightGround, k);
            RenderSettings.fogColor = Color.Lerp(_dayFog, nightFog, k);
            RenderSettings.fogDensity = Mathf.Lerp(_dayFogDensity, nightFogDensity, k);
            if (_sky != null)
            {
                if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", Mathf.Lerp(_daySkyExposure, nightSkyExposure, k));
                if (_sky.HasProperty("_Tint")) _sky.SetColor("_Tint", Color.Lerp(_dayTint, new Color(0.22f, 0.26f, 0.42f), k));
            }
            DynamicGI.UpdateEnvironment();
        }
    }
}
