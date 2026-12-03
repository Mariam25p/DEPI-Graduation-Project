using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>The stone gate. Sealed until every camp supply has been gathered, then opens a magic portal.</summary>
    public class AncientGate : Interactable
    {
        public Transform portalVisual;   // swirl quad + particles, scaled from 0 to 1 when opening
        public Transform swirl;          // spins
        public Light portalLight;
        public Collider blocker;         // invisible wall while sealed
        public GameObject passTrigger;   // AreaTrigger that fires gate_passed
        public ParticleSystem openBurst;
        public float lightIntensity = 6f;

        public bool Opened { get; private set; }

        void Reset() { displayName = "Ancient Gate"; verb = "Open"; }

        void Start()
        {
            if (portalVisual) portalVisual.localScale = Vector3.one * 0.001f;
            if (portalLight) portalLight.intensity = lightIntensity * 0.12f;
            if (passTrigger) passTrigger.SetActive(false);
        }

        public override bool CanInteract => !Opened && base.CanInteract;

        public override string PromptVerb
        {
            get
            {
                var inv = Inventory.I;
                return inv != null && inv.AllSuppliesCollected ? "Open Door" : "Examine";
            }
        }

        public override void Interact(PlayerInteractor who)
        {
            if (Opened) return;
            var inv = Inventory.I;
            if (inv == null || !inv.AllSuppliesCollected)
            {
                int have = inv != null ? inv.SuppliesCollected : 0;
                AudioManager.I?.PlaySfx("wrong", 0.4f, 1.4f);
                GameUI.I?.Toast("The gate is sealed", $"Its runes stay dark. Gather all supplies first ({have}/{ItemDB.SupplyCount}).", "icon_gate");
                return;
            }
            StartCoroutine(Open());
        }

        IEnumerator Open()
        {
            Opened = true;
            AudioManager.I?.PlaySfx("gate");
            GameUI.I?.Toast("Portal Activated", "The Ancient Gate awakens. Step through it.", "icon_gate");
            if (openBurst) openBurst.Play();
            FindFirstObjectByType<CameraShake>()?.Shake(1.2f, 0.05f);
            QuestManager.I?.Notify("gate_opened");
            float t = 0f;
            while (t < 2.2f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 2.2f);
                float pop = k < 0.85f ? Mathf.Lerp(0.001f, 1.08f, k / 0.85f) : Mathf.Lerp(1.08f, 1f, (k - 0.85f) / 0.15f);
                if (portalVisual) portalVisual.localScale = Vector3.one * pop;
                if (portalLight) portalLight.intensity = Mathf.Lerp(lightIntensity * 0.12f, lightIntensity, k);
                yield return null;
            }
            if (blocker) blocker.enabled = false;
            if (passTrigger) passTrigger.SetActive(true);
        }

        void Update()
        {
            if (swirl) swirl.Rotate(0f, 0f, 90f * Time.deltaTime, Space.Self);
        }
    }
}
