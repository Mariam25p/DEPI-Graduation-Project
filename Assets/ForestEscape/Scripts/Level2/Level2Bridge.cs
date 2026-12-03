using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ForestEscape
{
    /// <summary>
    /// Gives Mariam's lake level (scene "Level2") the same HUD as the rest of the game, without editing her scene:
    /// hearts instead of "Tries", the quest card, the compass with the distance ring, and the red Fail card.
    ///  - a wrong stone in the puzzle costs one heart (same as her tries);
    ///  - falling into the lake costs one heart (her script still pushes the player back to the shore);
    ///  - no hearts left -> red Fail card; Retry reloads Level 2 only.
    /// It is added automatically when Level2 loads.
    /// </summary>
    public class Level2Bridge : MonoBehaviour
    {
        const int MaxHearts = 3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameManager.LakeScene) return;
            if (FindAnyObjectByType<Level2Bridge>() != null) return;
            new GameObject("ForestEscape_Level2Bridge").AddComponent<Level2Bridge>();
        }

        // Mariam's level
        LevelHUD _hud;
        SequencePuzzle _puzzle;
        WaterHazard _water;
        GemPickup _gem;
        NoteInteractable _note;
        Transform _player;

        // state
        int _hearts = MaxHearts;
        int _lastAttempts = -1;
        float _lastWaterHit = -10f;
        bool _failed, _noteRead;
        int _stage = -1;
        Transform _target;
        string _targetName;
        float _targetStart = 1f;

        // UI
        RectTransform _hudRoot;
        readonly Image[] _heartImgs = new Image[MaxHearts];
        Text _questTitle, _questObjective, _navDist, _navName;
        Image _navRing, _damage;
        RectTransform _dial, _needleRoot;
        CanvasGroup _hudGroup, _failCard;

        void Awake()
        {
            _hud = FindAnyObjectByType<LevelHUD>(FindObjectsInactive.Include);
            _puzzle = FindAnyObjectByType<SequencePuzzle>(FindObjectsInactive.Include);
            _water = FindAnyObjectByType<WaterHazard>(FindObjectsInactive.Include);
            _gem = FindAnyObjectByType<GemPickup>(FindObjectsInactive.Include);
            _note = FindAnyObjectByType<NoteInteractable>(FindObjectsInactive.Include);
            var fpc = FindAnyObjectByType<global::FirstPersonController>();
            if (fpc != null) _player = fpc.transform;

            if (_hud != null)
            {
                // hearts replace the "Tries x / 3" counter, and our red card replaces her lose panel
                if (_hud.attemptsRoot) _hud.attemptsRoot.SetActive(false);
                _hud.attemptsRoot = null;
                if (_hud.losePanel) _hud.losePanel.gameObject.SetActive(false);
                _hud.losePanel = null;
            }
            BuildUI();
        }

        void Start()
        {
            if (_puzzle != null) _lastAttempts = _puzzle.AttemptsLeft;
            RefreshHearts();
            SetStage(0);
        }

        // ------------------------------------------------------------------ UI
        void BuildUI()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            // HUD canvas sits under Mariam's panels (note, pause, level complete)
            _hudRoot = MakeCanvas("Level2_HUD", -1);
            _hudGroup = _hudRoot.Group(1f, false);

            var tl = UIKit.Rect("TopLeft", _hudRoot);
            tl.Place(new Vector2(0, 1), new Vector2(36, -30), new Vector2(520, 600));
            UIKit.VList(tl, 12);
            var hearts = UIKit.Rect("Hearts", tl);
            UIKit.HList(hearts, 6);
            hearts.Layout(-1, 54);
            for (int i = 0; i < MaxHearts; i++)
            {
                _heartImgs[i] = UIKit.Img(hearts, "Heart" + i, "heart_full", Color.white);
                _heartImgs[i].Layout(54, 54);
            }
            var card = UIKit.Panel(tl, "QuestCard");
            card.raycastTarget = false;
            UIKit.VList(card.transform, 4, new RectOffset(26, 26, 20, 22), TextAnchor.UpperLeft, false);
            UIKit.Txt(card.transform, "Label", "CURRENT QUEST", UIRes.Title, 16, new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.75f)).Layout(-1, 22);
            _questTitle = UIKit.Txt(card.transform, "Title", "", UIRes.Title, 30, UIRes.GoldBright);
            _questTitle.Shadowed(new Color(0, 0, 0, 0.6f));
            var div = UIKit.Img(card.transform, "Divider", "divider", Color.white);
            div.preserveAspect = false;
            div.Layout(360, 18);
            _questObjective = UIKit.Txt(card.transform, "Objective", "", UIRes.Body, 23, UIRes.Ivory);

            // compass medallion with distance ring (same as Level 1)
            var med = UIKit.Rect("CompassMedallion", _hudRoot);
            med.Place(new Vector2(0, 0), new Vector2(36, 34), new Vector2(210, 250));
            var dial = UIKit.Img(med, "Dial", "compass_dial", Color.white);
            dial.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(196, 196));
            _dial = dial.rectTransform;
            var nTxt = UIKit.Txt(_dial, "N", "N", UIRes.Title, 26, UIRes.Warm, TextAnchor.MiddleCenter);
            nTxt.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 66), new Vector2(40, 40));
            var track = UIKit.Img(med, "RingTrack", "ring", new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.18f));
            track.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(214, 214));
            _navRing = UIKit.Img(med, "Ring", "ring", new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.95f));
            _navRing.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(214, 214));
            _navRing.type = Image.Type.Filled;
            _navRing.fillMethod = Image.FillMethod.Radial360;
            _navRing.fillOrigin = (int)Image.Origin360.Top;
            _navRing.fillAmount = 0f;
            _navRing.preserveAspect = true;
            _needleRoot = UIKit.Rect("NeedleRoot", med);
            _needleRoot.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(10, 10));
            var needle = UIKit.Img(_needleRoot, "Needle", "needle", Color.white);
            needle.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(34, 34));
            _navDist = UIKit.Txt(med, "Distance", "", UIRes.Title, 28, UIRes.GoldBright, TextAnchor.MiddleCenter);
            _navDist.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -104), new Vector2(150, 40));
            _navDist.Shadowed(new Color(0, 0, 0, 0.9f), 2f);
            _navName = UIKit.Txt(med, "Target", "", UIRes.Italic, 21, UIRes.Ivory, TextAnchor.MiddleCenter);
            _navName.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(320, 34));
            _navName.horizontalOverflow = HorizontalWrapMode.Overflow;
            _navName.Shadowed(new Color(0, 0, 0, 0.9f), 2f);

            _damage = UIKit.Img(_hudRoot, "DamageFlash", "vignette", new Color(0.8f, 0.05f, 0.05f, 0f));
            _damage.preserveAspect = false;
            _damage.rectTransform.Stretch(-100, -100, -100, -100);

            // fail card above everything
            var top = MakeCanvas("Level2_Fail", 100);
            _failCard = FailCard.Build(top, Retry, MainMenu);
        }

        RectTransform MakeCanvas(string name, int order)
        {
            var go = new GameObject(name);
            go.layer = 5;
            go.transform.SetParent(transform, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        void RefreshHearts()
        {
            for (int i = 0; i < MaxHearts; i++)
                _heartImgs[i].sprite = UIRes.Sprite(i < _hearts ? "heart_full" : "heart_empty");
        }

        // ------------------------------------------------------------------ quest
        void SetStage(int stage)
        {
            _stage = stage;
            _questTitle.text = "The Lake of Stones";
            switch (stage)
            {
                case 0:
                    if (_note == null) { SetStage(1); return; }
                    Objective("Read the old note", _note.transform, "Old Note"); break;
                case 1:
                    if (_puzzle == null) { SetStage(2); return; }
                    Objective("Press the stones in the right order", PuzzleCenter(), "Stone Circle"); break;
                case 2:
                    if (_gem == null) { SetStage(3); return; }
                    Objective("Take the lake gem", _gem.transform, _gem.gemName); break;
                default:
                    _questTitle.text = "Chapter Complete";
                    Objective("", null, ""); break;
            }
        }

        void Objective(string text, Transform target, string name)
        {
            _questObjective.text = string.IsNullOrEmpty(text) ? "" : "◆  " + text;
            _target = target;
            _targetName = name;
            _targetStart = target != null && _player != null ? Mathf.Max(1f, Vector3.Distance(_player.position, target.position)) : 1f;
            _navRing.fillAmount = 0f;
        }

        Transform PuzzleCenter()
        {
            if (_puzzle.order == null || _puzzle.order.Length == 0) return _puzzle.transform;
            var c = new GameObject("PuzzleCenter").transform;
            c.SetParent(transform, false);
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (var s in _puzzle.order) if (s != null) { sum += s.transform.position; n++; }
            c.position = n > 0 ? sum / n : _puzzle.transform.position;
            return c;
        }

        // ------------------------------------------------------------------ per frame
        void Update()
        {
            if (_hud != null && !_noteRead && _hud.notePanel != null && _hud.notePanel.gameObject.activeSelf) _noteRead = true;
            if (_stage == 0 && _noteRead) SetStage(1);
            if (_stage == 1 && _puzzle != null && _puzzle.Solved) SetStage(2);
            if (_stage == 2 && _gem != null && !_gem.gameObject.activeInHierarchy) SetStage(3);

            if (!_failed)
            {
                // a wrong stone = one heart (her puzzle counts the same tries)
                if (_puzzle != null && _lastAttempts >= 0 && _puzzle.AttemptsLeft < _lastAttempts)
                {
                    LoseHeart(_lastAttempts - _puzzle.AttemptsLeft);
                    _lastAttempts = _puzzle.AttemptsLeft;
                }
                if (_puzzle != null && _puzzle.Failed) Fail();
            }

            UpdateNav();
            bool panelOpen = _hud != null && ((_hud.pausePanel && _hud.pausePanel.gameObject.activeSelf) ||
                                              (_hud.completePanel && _hud.completePanel.gameObject.activeSelf));
            _hudGroup.alpha = Mathf.MoveTowards(_hudGroup.alpha, panelOpen || _failed ? 0f : 1f, Time.unscaledDeltaTime * 4f);
        }

        // Falling into the lake = one heart. Mariam's WaterHazard moves the player back to the shore in the same
        // frame, so the fall is recognised by that jump back to her respawn point.
        Vector3 _lastPos;
        bool _hasLast;

        void LateUpdate()
        {
            if (_water == null || _water.player == null) return;
            Vector3 pos = _water.player.transform.position;
            if (!_failed && _hasLast && _water.respawnPoint != null && (pos - _lastPos).sqrMagnitude > 4f &&
                Vector3.Distance(pos, _water.respawnPoint.position) < 1.5f && Time.time - _lastWaterHit > 1f)
            {
                _lastWaterHit = Time.time;
                LoseHeart(1);
            }
            _lastPos = pos;
            _hasLast = true;
        }

        void UpdateNav()
        {
            if (_player == null) return;
            float yaw = _player.eulerAngles.y;
            _dial.localEulerAngles = new Vector3(0, 0, yaw);
            if (_target == null || !_target.gameObject.activeInHierarchy)
            {
                _navDist.text = ""; _navName.text = "";
                _needleRoot.gameObject.SetActive(false);
                return;
            }
            Vector3 dir = _target.position - _player.position;
            float dist = new Vector2(dir.x, dir.z).magnitude;
            float bearing = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            _needleRoot.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(_needleRoot.localEulerAngles.z, yaw - bearing, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime)));
            _navRing.fillAmount = Mathf.Lerp(_navRing.fillAmount, Mathf.Clamp01(1f - dist / _targetStart), 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
            _navDist.text = dist < 6f ? "<size=20>here</size>" : $"{dist:0}<size=17> m</size>";
            _navName.text = _targetName;
            _needleRoot.gameObject.SetActive(dist >= 6f);
        }

        // ------------------------------------------------------------------ hearts & failing
        void LoseHeart(int amount)
        {
            if (amount <= 0) return;
            _hearts = Mathf.Max(0, _hearts - amount);
            RefreshHearts();
            StartCoroutine(Flash());
            if (_hearts <= 0) Fail();
        }

        IEnumerator Flash()
        {
            for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                _damage.color = new Color(0.8f, 0.05f, 0.05f, Mathf.Sin(t / 0.6f * Mathf.PI) * 0.75f);
                yield return null;
            }
            _damage.color = new Color(0.8f, 0.05f, 0.05f, 0f);
        }

        void Fail()
        {
            if (_failed) return;
            _failed = true;
            if (_hud != null) _hud.OnLevelFailed(); // blocks her input & pause menu (her own panel is replaced)
            StartCoroutine(ShowFail());
        }

        IEnumerator ShowFail()
        {
            yield return new WaitForSecondsRealtime(1.2f);
            global::FirstPersonController.InputBlocked = true;
            global::FirstPersonController.LockCursor(false);
            yield return UIKit.FadeGroup(_failCard, 1f, 0.6f);
        }

        void Retry()
        {
            Time.timeScale = 1f;
            global::FirstPersonController.InputBlocked = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); // only this level, not the whole game
        }

        void MainMenu()
        {
            Time.timeScale = 1f;
            global::FirstPersonController.InputBlocked = false;
            if (Application.CanStreamedLevelBeLoaded(GameManager.MenuScene)) SceneManager.LoadScene(GameManager.MenuScene);
            else SceneManager.LoadScene(0);
        }
    }
}
