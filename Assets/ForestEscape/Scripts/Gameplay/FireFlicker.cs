using UnityEngine;

namespace ForestEscape
{
    public class FireFlicker : MonoBehaviour
    {
        public Light fireLight;
        public float baseIntensity = 4f;
        public float amount = 0.35f;
        public float speed = 7f;
        float _seed;

        void Awake() { _seed = Random.value * 100f; if (!fireLight) fireLight = GetComponent<Light>(); }

        void Update()
        {
            if (!fireLight) return;
            float n = Mathf.PerlinNoise(_seed, Time.time * speed);
            fireLight.intensity = baseIntensity * (1f - amount + amount * 2f * n);
        }
    }
}
