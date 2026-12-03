using UnityEngine;

namespace ForestEscape
{
    /// <summary>Adds a short positional shake on top of the camera's local position. Put it on the camera.</summary>
    public class CameraShake : MonoBehaviour
    {
        float _time, _duration, _magnitude;
        Vector3 _offset;

        public void Shake(float duration, float magnitude)
        {
            _duration = duration; _time = duration; _magnitude = magnitude;
        }

        void LateUpdate()
        {
            transform.localPosition -= _offset;
            _offset = Vector3.zero;
            if (_time > 0f)
            {
                _time -= Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(_time / Mathf.Max(0.01f, _duration));
                _offset = Random.insideUnitSphere * _magnitude * k;
                transform.localPosition += _offset;
            }
        }
    }
}
