using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ForestEscape
{
    /// <summary>
    /// Walk-through gate at the end of the forest trail: flash, fade to black, then load the next scene
    /// (Mariam's lake level). No "level complete" card here — the trail flows straight into Level 2.
    /// </summary>
    public class SceneGate : MonoBehaviour
    {
        public string sceneName = GameManager.LakeScene;
        public string questEvent = "lake_reached";
        public Transform swirl;
        [Tooltip("Also enter when the player is this close to the gate centre or has walked past it (metres, 0 = trigger only).")]
        public float radius = 0f;

        [Header("Locked until a riddle is solved")]
        public bool locked;
        public GameObject portalVisual;
        public Collider blocker;
        bool _entered;
        Transform _player;

        void Start()
        {
            if (locked)
            {
                if (portalVisual) portalVisual.SetActive(false);
                if (blocker) blocker.enabled = true;
            }
        }

        /// <summary>Opens the gate: the doorway lights up and can be walked through.</summary>
        public void Unlock()
        {
            if (!locked) return;
            locked = false;
            if (blocker) blocker.enabled = false;
            AudioManager.I?.PlaySfx("gate");
            if (portalVisual) StartCoroutine(Grow());
        }

        IEnumerator Grow()
        {
            portalVisual.SetActive(true);
            var t = portalVisual.transform;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 1.5f)
            {
                t.localScale = Vector3.one * Mathf.SmoothStep(0.001f, 1f, k);
                yield return null;
            }
            t.localScale = Vector3.one;
        }

        void Update()
        {
            if (swirl) swirl.Rotate(0f, 0f, 70f * Time.deltaTime, Space.Self);
            if (locked || _entered || radius <= 0f) return;
            if (_player == null)
            {
                var p = FindFirstObjectByType<FirstPersonController>();
                if (p == null) return;
                _player = p.transform;
            }
            Vector3 d = _player.position - transform.position;
            // inside the doorway, or already through it (the trail runs north, +Z, into the gate)
            if ((new Vector2(d.x, d.z).magnitude < radius || d.z > 0.6f) && Mathf.Abs(d.y) < 6f)
            {
                _entered = true;
                StartCoroutine(Go());
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (locked || _entered || other.GetComponentInParent<FirstPersonController>() == null) return;
            _entered = true;
            StartCoroutine(Go());
        }

        IEnumerator Go()
        {
            QuestManager.I?.Notify(questEvent);
            GameUI.I?.PortalFlash();
            AudioManager.I?.PlaySfx("whoosh", 1f, 0.8f);
            var gm = GameManager.I;
            if (gm != null) gm.SetState(GameState.Intro); // freeze input during the transition
            if (GameUI.I != null) yield return GameUI.I.FadeTo(1f, 1.1f);
            else yield return new WaitForSeconds(1f);
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded(sceneName)) SceneManager.LoadScene(sceneName);
            else
            {
                Debug.LogWarning($"[SceneGate] Scene '{sceneName}' is not in Build Settings.");
                gm?.QuitToMainMenu();
            }
        }
    }
}
