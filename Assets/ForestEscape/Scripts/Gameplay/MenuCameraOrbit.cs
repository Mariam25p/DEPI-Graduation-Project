using UnityEngine;

namespace ForestEscape
{
    /// <summary>Slow cinematic orbit used behind the main menu.</summary>
    public class MenuCameraOrbit : MonoBehaviour
    {
        public Vector3 center = new Vector3(10, 0, 40);
        public float radius = 20f;
        public float height = 7f;
        public float speed = 3f;
        public Vector3 lookOffset = new Vector3(0, 1.5f, 0);
        float _angle = 200f;

        void LateUpdate()
        {
            _angle += speed * Time.unscaledDeltaTime;
            float a = _angle * Mathf.Deg2Rad;
            Vector3 pos = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            pos.y = center.y + height + Mathf.Sin(Time.unscaledTime * 0.3f) * 0.6f;
            transform.position = pos;
            transform.LookAt(center + lookOffset);
        }
    }
}
