using System.Collections;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>
    /// The rest between two levels. After a short walk the evening comes; the girl talks to herself and uses what
    /// she packed at the camp: the lantern for the dark, the map to find a safe spot, the tent and a campfire to
    /// sleep until morning. Sleeping refills the hearts and the day comes back; then the way to the next level opens.
    /// </summary>
    public class RestSequence : MonoBehaviour
    {
        public DayNight dayNight;
        [Tooltip("Seconds of walking before the evening starts.")]
        public float walkBeforeDusk = 10f;
        [Tooltip("How long the sky takes to get dark.")]
        public float duskDuration = 8f;
        public Transform campSpot;
        public float campRadius = 6.5f;
        public GameObject tent;          // hidden until pitched
        public GameObject campfireFire;  // fire light + flames, hidden until lit
        [Tooltip("Opened at dawn when there is no riddle (e.g. the gate to Level 3).")]
        public SceneGate gateToOpenAtDawn;

        public bool Done { get; private set; }

        int _pick;
        bool _waiting;

        void Start()
        {
            if (tent) tent.SetActive(false);
            if (campfireFire) campfireFire.SetActive(false);
            StartCoroutine(Run());
        }

        static bool Playing => GameManager.I != null && GameManager.I.State == GameState.Playing;

        IEnumerator Choice(string text, params string[] options)
        {
            while (!Playing) yield return null;
            _waiting = true;
            GameUI.I.ShowChoice(text, options, i => { _pick = i; _waiting = false; });
            while (_waiting) yield return null;
            yield return new WaitForSeconds(0.25f);
        }

        IEnumerator WaitWhileOverlay()
        {
            yield return null;
            while (GameManager.I != null && GameManager.I.State == GameState.Overlay) yield return null;
        }

        IEnumerator Run()
        {
            var gm = GameManager.I;
            while (gm == null || gm.player == null) { gm = GameManager.I; yield return null; }
            var player = gm.player.transform;

            // 1) a short walk in daylight, with a warning and a countdown to the night
            while (!Playing) yield return null;
            GameUI.I?.Toast("Night is coming", "Find a safe place to camp before it gets dark.", "icon_tent");
            float walked = 0f;
            bool warned = false;
            while (walked < walkBeforeDusk)
            {
                if (Playing) walked += Time.deltaTime; // menus and windows do not count
                if (!warned && walked > 1.5f) { warned = true; GameUI.I?.ShowThought("The sun is setting... night will fall soon.", 4f); }
                GameUI.I?.SetTimer($"Night falls in  {Mathf.CeilToInt(walkBeforeDusk - walked)}s", 1f - walked / walkBeforeDusk, false);
                yield return null;
            }

            // 2) evening falls: the countdown shows how long until it is fully dark
            GameUI.I?.ShowThought("It's getting dark...", 3f);
            if (dayNight) dayNight.StartDusk(duskDuration);
            for (float t = 0f; t < duskDuration; t += Time.unscaledDeltaTime)
            {
                GameUI.I?.SetTimer($"Getting dark...  {Mathf.CeilToInt(duskDuration - t)}s", 1f - t / duskDuration, true);
                yield return null;
            }
            GameUI.I?.SetTimer("Night has fallen", 0f, true);
            yield return new WaitForSeconds(1.2f);
            GameUI.I?.HideTimer();

            // 3) what she carries from the camp
            while (!Playing) yield return null;
            _waiting = true;
            GameUI.I.ShowSupplies(() => _waiting = false);
            while (_waiting) yield return null;
            yield return new WaitForSeconds(0.4f);

            // 4) the lantern
            var lantern = gm.player.GetComponent<PlayerLantern>();
            yield return Choice("It's getting so dark... I can hardly see the path.\nShould I light the lantern I took from the camp?",
                "Light the lantern", "I'll manage");
            if (_pick == 0 && lantern) lantern.SetOn(true);
            else GameUI.I?.ShowThought("I can light it any time with F.", 3.5f);

            // 5) the map
            yield return new WaitForSeconds(1.2f);
            yield return Choice("Where am I? I need a safe place to spend the night.\nMaybe the map can help me.",
                "Check the map", "Not now");
            if (_pick == 0)
            {
                GameUI.I?.OpenMap();
                yield return WaitWhileOverlay();
            }
            GameUI.I?.ShowThought("There's a clearing nearby. The compass will lead me there.", 4f);
            QuestManager.I?.Notify("night_fell");

            // 6) reach the camp spot
            while (campSpot != null)
            {
                Vector3 d = player.position - campSpot.position;
                if (Playing && new Vector2(d.x, d.z).magnitude < campRadius) break;
                yield return null;
            }
            QuestManager.I?.Notify("camp_reached");

            yield return Choice("This clearing looks safe. I'll set up camp here.", "Pitch the tent");
            AudioManager.I?.PlaySfx("pickup");
            if (tent) yield return Grow(tent, 0.8f);

            yield return Choice("Brrr... it's cold. A little fire will keep me warm.", "Light the campfire");
            AudioManager.I?.PlaySfx("whoosh", 0.6f, 0.7f);
            if (campfireFire) campfireFire.SetActive(true);
            yield return new WaitForSeconds(1.2f);

            yield return Choice("I'm so tired after today... I'll sleep until morning.", "Sleep until morning");

            // 7) the night passes
            gm.SetState(GameState.Intro);
            if (GameUI.I != null) yield return GameUI.I.FadeTo(1f, 1.4f);
            if (lantern) lantern.SetOn(false);
            if (GameUI.I != null) yield return GameUI.I.FadeCaption("The night passes...", 1.6f);
            if (gm.player.TryGetComponent<Health>(out var hp)) hp.Heal(hp.maxHearts);
            if (dayNight) dayNight.StartDawn(0.05f);
            if (campfireFire) campfireFire.SetActive(false);
            yield return new WaitForSecondsRealtime(0.3f);
            if (GameUI.I != null) yield return GameUI.I.FadeTo(0f, 1.6f);
            gm.SetState(GameState.Playing);
            Done = true;
            QuestManager.I?.Notify("camp_slept");
            GameUI.I?.ShowThought("Good morning! I feel rested. Time to keep going.", 4f);
            GameUI.I?.Toast("Fully Rested", "Your hearts are full again.", "heart_full");

            if (gateToOpenAtDawn != null)
            {
                yield return new WaitForSeconds(1.5f);
                if (Application.CanStreamedLevelBeLoaded(gateToOpenAtDawn.sceneName)) gateToOpenAtDawn.Unlock();
                else GameUI.I?.Toast("The Next Gate", "The path to the next level opens soon...", "icon_gate");
            }
        }

        static IEnumerator Grow(GameObject go, float seconds)
        {
            var target = go.transform.localScale;
            go.transform.localScale = target * 0.01f;
            go.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                go.transform.localScale = target * Mathf.SmoothStep(0.01f, 1f, t);
                yield return null;
            }
            go.transform.localScale = target;
        }
    }
}
