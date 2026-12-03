using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>Renders a top-down picture of the level once at startup. The map window shows it on parchment.</summary>
    public class MapCapture : MonoBehaviour
    {
        public static MapCapture I { get; private set; }
        public Vector3 center = new Vector3(0, 0, 90);
        public Vector2 size = new Vector2(170, 230); // world x, z covered by the map
        public int resolution = 1024;
        public RenderTexture Texture { get; private set; }
        public bool Ready { get; private set; }

        void Awake() { I = this; }

        IEnumerator Start()
        {
            yield return null;
            int w = resolution, h = Mathf.RoundToInt(resolution * size.y / size.x);
            Texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "MapCapture" };
            var go = new GameObject("MapCaptureCamera");
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = size.y * 0.5f;
            cam.aspect = size.x / size.y;
            cam.transform.position = center + Vector3.up * 300f;
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.nearClipPlane = 1f; cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.3f, 0.2f);
            cam.cullingMask = ~((1 << 2) | (1 << 5));
            cam.targetTexture = Texture;
            cam.depth = -50;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            yield return new WaitForEndOfFrame();
            yield return null;
            RenderSettings.fog = fog;
            cam.enabled = false;
            Destroy(go);
            Ready = true;
        }

        /// <summary>World position to 0..1 map coordinates (x right, y up = north).</summary>
        public Vector2 WorldToMap(Vector3 p)
        {
            return new Vector2((p.x - center.x) / size.x + 0.5f, (p.z - center.z) / size.y + 0.5f);
        }
    }
}
