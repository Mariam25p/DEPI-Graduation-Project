using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>
    /// The Four Guardians puzzle. Guardians must be awakened in the order given by the inscription:
    /// Wind (0) -> Water (1) -> Earth (2) -> Fire (3). A wrong guardian puts all of them back to sleep.
    /// </summary>
    public class GuardianPuzzle : MonoBehaviour
    {
        public static GuardianPuzzle I { get; private set; }

        public GuardianStatue[] statues;
        public int[] correctOrder = { 0, 1, 2, 3 };
        public Light centerLight;
        public ParticleSystem centerBurst;
        public Transform centerCrystal;
        public LevelKey keyObject;
        public float centerLightIntensity = 12f;

        public bool Solved { get; private set; }
        public int Count => _activated.Count;
        public IReadOnlyList<GuardianStatue> Activated => _activated;

        public event Action<int, int> OnProgress; // count, element
        public event Action OnWrong;
        public event Action OnSolved;

        readonly List<GuardianStatue> _activated = new List<GuardianStatue>();
        bool _busy;
        static readonly float[] Pitches = { 1f, 1.1225f, 1.26f, 1.4983f };

        void Awake() { I = this; }

        void Start()
        {
            if (keyObject) keyObject.gameObject.SetActive(false);
            if (centerLight) centerLight.intensity = 0.4f;
        }

        public void Activate(GuardianStatue s)
        {
            if (Solved || _busy || s == null) return;
            if (_activated.Contains(s))
            {
                GameUI.I?.PuzzleMessage("This guardian is already awake.", false, true);
                return;
            }
            int expected = correctOrder[_activated.Count];
            if (s.element == expected)
            {
                _activated.Add(s);
                s.SetLit(true);
                AudioManager.I?.PlaySfx("chime", 1f, Pitches[Mathf.Clamp(_activated.Count - 1, 0, 3)]);
                QuestManager.I?.Notify("guardian:" + _activated.Count);
                OnProgress?.Invoke(_activated.Count, s.element);
                if (_activated.Count >= correctOrder.Length) StartCoroutine(Solve());
                else GameUI.I?.PuzzleMessage($"The guardian of {UIRes.ElementNames[s.element]} awakens.", false);
            }
            else
            {
                StartCoroutine(Fail(s));
            }
        }

        IEnumerator Fail(GuardianStatue wrong)
        {
            _busy = true;
            wrong.FlashWrong();
            AudioManager.I?.PlaySfx("wrong");
            FindFirstObjectByType<CameraShake>()?.Shake(0.4f, 0.08f);
            GameUI.I?.PuzzleMessage("The guardians reject the order... they fall asleep again.", true);
            OnWrong?.Invoke();
            yield return new WaitForSeconds(0.5f);
            for (int i = _activated.Count - 1; i >= 0; i--)
            {
                _activated[i].SetLit(false);
                yield return new WaitForSeconds(0.15f);
            }
            _activated.Clear();
            QuestManager.I?.Notify("guardian:0");
            OnProgress?.Invoke(0, -1);
            _busy = false;
        }

        IEnumerator Solve()
        {
            Solved = true;
            _busy = true;
            yield return new WaitForSeconds(0.7f);
            AudioManager.I?.PlaySfx("success");
            if (centerBurst) centerBurst.Play();
            FindFirstObjectByType<CameraShake>()?.Shake(1f, 0.05f);
            QuestManager.I?.Notify("puzzle_solved");
            OnSolved?.Invoke();
            GameUI.I?.PuzzleSolvedBanner();
            float t = 0f;
            while (t < 2f)
            {
                t += Time.deltaTime;
                if (centerLight) centerLight.intensity = Mathf.Lerp(0.4f, centerLightIntensity, t / 2f);
                if (centerCrystal) centerCrystal.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
                yield return null;
            }
            if (keyObject) keyObject.gameObject.SetActive(true);
            _busy = false;
        }

        void Update()
        {
            if (Solved && centerCrystal) centerCrystal.Rotate(0f, 12f * Time.deltaTime, 0f, Space.World);
        }
    }
}
