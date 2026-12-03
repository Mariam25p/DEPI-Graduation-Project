using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>Exit portal of the glade. Activated when the key is taken; walking in completes the level.</summary>
    public class FinalPortal : MonoBehaviour
    {
        public Transform visual;
        public Transform swirl;
        public Light portalLight;
        public Collider enterTrigger;
        public Collider blocker;
        public float lightIntensity = 8f;
        public bool Active { get; private set; }
        bool _entered;

        void Start()
        {
            if (visual) visual.gameObject.SetActive(false);
            if (portalLight) portalLight.enabled = false;
            if (enterTrigger) enterTrigger.enabled = false;
        }

        public void Activate()
        {
            if (Active) return;
            Active = true;
            StartCoroutine(Open());
        }

        IEnumerator Open()
        {
            yield return new WaitForSeconds(0.8f);
            AudioManager.I?.PlaySfx("gate");
            GameUI.I?.Toast("Portal Activated", "The way out has opened. Step through it.", "icon_gate");
            if (visual) { visual.gameObject.SetActive(true); visual.localScale = Vector3.zero; }
            if (portalLight) { portalLight.enabled = true; portalLight.intensity = 0f; }
            float t = 0f;
            while (t < 2f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 2f);
                if (visual) visual.localScale = Vector3.one * k;
                if (portalLight) portalLight.intensity = lightIntensity * k;
                yield return null;
            }
            if (blocker) blocker.enabled = false;
            if (enterTrigger) enterTrigger.enabled = true;
        }

        void Update()
        {
            if (Active && swirl) swirl.Rotate(0f, 0f, 90f * Time.deltaTime, Space.Self);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!Active || _entered || other.GetComponentInParent<FirstPersonController>() == null) return;
            _entered = true;
            GameUI.I?.PortalFlash();
            AudioManager.I?.PlaySfx("whoosh", 1f, 0.8f);
            QuestManager.I?.Notify("portal_entered");
            GameManager.I?.CompleteLevelAfter(0.5f);
        }
    }
}
