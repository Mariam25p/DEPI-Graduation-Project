using System;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>Player hearts. Damage from falls, thorns or anything that calls Damage().</summary>
    public class Health : MonoBehaviour
    {
        public int maxHearts = 3;
        public float invulnerableTime = 1.2f;
        public int Current { get; private set; }
        public event Action<int, int> OnChanged; // current, max
        float _lastHit = -10f;

        void Awake() { Current = maxHearts; }

        public void Damage(int amount)
        {
            if (amount <= 0 || Current <= 0) return;
            if (Time.time - _lastHit < invulnerableTime) return;
            var gm = GameManager.I;
            if (gm != null && gm.State != GameState.Playing) return;
            _lastHit = Time.time;
            Current = Mathf.Max(0, Current - amount);
            OnChanged?.Invoke(Current, maxHearts);
            AudioManager.I?.PlaySfx("hurt");
            var shake = GetComponentInChildren<CameraShake>();
            if (shake != null) shake.Shake(0.35f, 0.12f);
            GameUI.I?.FlashDamage();
            if (Current <= 0) gm?.TriggerGameOver();
        }

        public void Heal(int amount)
        {
            Current = Mathf.Min(maxHearts, Current + amount);
            OnChanged?.Invoke(Current, maxHearts);
        }
    }
}
