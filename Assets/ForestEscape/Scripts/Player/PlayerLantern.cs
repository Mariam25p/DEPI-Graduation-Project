using UnityEngine;
using UnityEngine.InputSystem;

namespace ForestEscape
{
    /// <summary>The lantern found at the camp. Press F to toggle once collected.</summary>
    public class PlayerLantern : MonoBehaviour
    {
        public Light lanternLight;
        public float intensity = 6f;
        bool _on;

        void Start()
        {
            if (lanternLight) lanternLight.enabled = false;
            if (Inventory.I != null) Inventory.I.OnItemAdded += item => { if (item.id == "lantern") SetOn(true); };
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame && GameManager.I != null && GameManager.I.State == GameState.Playing)
                Toggle();
            if (_on && lanternLight)
                lanternLight.intensity = intensity * (0.93f + 0.07f * Mathf.PerlinNoise(Time.time * 3f, 0.3f));
        }

        public void Toggle()
        {
            if (Inventory.I == null || !Inventory.I.Has("lantern")) { GameUI.I?.Toast("Too dark?", "Maybe there is a lantern at the camp.", "icon_lantern"); return; }
            SetOn(!_on);
        }

        public void SetOn(bool on)
        {
            _on = on;
            if (lanternLight) lanternLight.enabled = on;
            AudioManager.I?.PlaySfx("click", 0.6f);
        }
    }
}
