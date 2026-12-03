using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>A camp supply (map, compass, lantern...). Flies into the player's hands when picked up.</summary>
    public class CollectibleItem : Interactable
    {
        public string itemId = "map";
        public GameObject marker; // floating icon above the item
        bool _taken;

        void Reset() { verb = "Pick up"; }

        public override bool CanInteract => !_taken && base.CanInteract;

        public override void Interact(PlayerInteractor who)
        {
            if (_taken) return;
            _taken = true;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (marker) marker.SetActive(false);
            AudioManager.I?.PlaySfx("pickup");
            StartCoroutine(FlyTo(who != null && who.cam != null ? who.cam.transform : null));
            Inventory.I?.Add(itemId);
        }

        IEnumerator FlyTo(Transform cam)
        {
            Vector3 start = transform.position;
            Vector3 startScale = transform.localScale;
            float t = 0f;
            while (t < 0.55f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 0.55f);
                Vector3 end = cam ? cam.position + cam.forward * 0.4f - cam.up * 0.25f : start + Vector3.up;
                transform.position = Vector3.Lerp(start, end, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.4f;
                transform.localScale = Vector3.Lerp(startScale, startScale * 0.05f, k * k);
                transform.Rotate(0f, 540f * Time.deltaTime, 0f, Space.World);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
