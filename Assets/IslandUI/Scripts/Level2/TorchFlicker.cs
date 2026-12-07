using UnityEngine;

// Makes a torch light flicker a little, like real fire.
[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    public float baseIntensity = 3f;
    public float amount = 0.8f;
    public float speed = 7f;

    Light l;
    float seed;

    void Awake()
    {
        l = GetComponent<Light>();
        seed = Random.value * 100f;
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(seed, Time.time * speed) - 0.5f;
        l.intensity = Mathf.Max(0f, baseIntensity + n * 2f * amount);
    }
}
