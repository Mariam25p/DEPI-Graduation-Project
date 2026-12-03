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
        bool _entered;

        void Update()
        {
            if (swirl) swirl.Rotate(0f, 0f, 70f * Time.deltaTime, Space.Self);
        }

        void OnTriggerEnter(Collider other)
        {
            if (_entered || other.GetComponentInParent<FirstPersonController>() == null) return;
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
