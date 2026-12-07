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

        Vector3 _startPos;
        Quaternion _startRot;
        Transform _exit;
        bool _exitArmed, _leaving;

        // UI
        RectTransform _hudRoot;
        readonly Image[] _heartImgs = new Image[MaxHearts];
        Text _questTitle, _questObjective, _navDist, _navName, _keyCounter, _promptText, _toastText;
        CanvasGroup _promptGroup, _toastGroup, _complete;
        bool _keySaved;
        LevelBar.Refs _levelBar;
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
                // our Level Complete card (same as Level 1) replaces hers
                if (_hud.completePanel) _hud.completePanel.gameObject.SetActive(false);
                _hud.completePanel = null;
                _hud.completeDelay = 1e6f; // her delayed "complete" (which blocks the player) never fires
                // her prompt and toasts keep working but are drawn by our HUD in the game's style
                if (_hud.promptRoot) _hud.promptRoot.transform.localScale = Vector3.zero;
                if (_hud.toastGroup) _hud.toastGroup.transform.localScale = Vector3.zero;
            }
            if (_gem != null) TurnGemIntoKey();
            if (_player != null) { _startPos = _player.position; _startRot = _player.rotation; }
            BuildUI();
        }

        void Start()
        {
            if (_puzzle != null) _lastAttempts = _puzzle.AttemptsLeft;
            RefreshHearts();
            SetStage(0);
        }

        /// <summary>The reward in the middle of the lake becomes a magic key, like the one in Level 1.</summary>
        void TurnGemIntoKey()
        {
            var prefab = Resources.Load<GameObject>("ForestEscape_Key");
            if (prefab == null) return;
            foreach (var r in _gem.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var key = Instantiate(prefab, _gem.transform, false);
            key.name = "Key of the Lake";
            Vector3 ls = _gem.transform.lossyScale;
            float k = Mathf.Max(0.0001f, Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z)));
            key.transform.localScale = Vector3.one / k;
            _gem.gemName = "Key of the Lake";
            _gem.prompt = "Take the Key of the Lake";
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

            // top-centre: keys of the whole game, top-right: pause
            _keyCounter = KeyCounter.Build(_hudRoot);
            _levelBar = LevelBar.Build(_hudRoot);
            var tr = UIKit.Rect("TopRight", _hudRoot);
            tr.Place(new Vector2(1, 1), new Vector2(-30, -26), new Vector2(68, 96));
            var pause = UIKit.IconBtn(tr, "icon_pause", () => { if (_hud != null) _hud.Pause(); }, 68);
            pause.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), Vector2.zero, new Vector2(68, 68));
            var esc = UIKit.Txt(tr, "Key", "Esc", UIRes.Title, 17, UIRes.Ivory, TextAnchor.MiddleCenter);
            esc.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(68, 22));
            esc.Shadowed(new Color(0, 0, 0, 0.9f));

            // interaction prompt (same as Level 1)
            var prompt = UIKit.Panel(_hudRoot, "Prompt");
            prompt.raycastTarget = false;
            prompt.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(10, 74));
            UIKit.HList(prompt.transform, 14, new RectOffset(16, 28, 10, 10), TextAnchor.MiddleCenter);
            prompt.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var ek = UIKit.Img(prompt.transform, "Key", "slot", Color.white);
            ek.Layout(52, 52);
            UIKit.Txt(ek.transform, "E", "E", UIRes.Title, 28, UIRes.GoldBright, TextAnchor.MiddleCenter).rectTransform.Stretch();
            _promptText = UIKit.Txt(prompt.transform, "Text", "", UIRes.Title, 26, UIRes.Ivory);
            _promptText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _promptGroup = prompt.Group(0f, false);

            // message toast (same panel style as Level 1)
            var toast = UIKit.Panel(_hudRoot, "Toast");
            toast.raycastTarget = false;
            toast.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(640, 76));
            _toastText = UIKit.Txt(toast.transform, "Text", "", UIRes.Body, 24, UIRes.Ivory, TextAnchor.MiddleCenter);
            _toastText.rectTransform.Stretch(24, 8, 24, 8);
            _toastText.Shadowed(new Color(0, 0, 0, 0.6f));
            _toastGroup = toast.Group(0f, false);

            // Mariam: the stone order is NOT shown on screen any more (it gave the answer away).
            // The player has to work it out from the explorer's note.
            // BuildOrderStrip();

            _damage = UIKit.Img(_hudRoot, "DamageFlash", "vignette", new Color(0.8f, 0.05f, 0.05f, 0f));
            _damage.preserveAspect = false;
            _damage.rectTransform.Stretch(-100, -100, -100, -100);

            // fail card above everything
            var top = MakeCanvas("Level2_Fail", 100);
            _failCard = FailCard.Build(top, Retry, MainMenu);
            _complete = BuildCompleteCard(top);
            _black = UIKit.Img(top, "Fade", "white", new Color(0, 0, 0, 0f));
            _black.preserveAspect = false;
            _black.raycastTarget = false;
            _black.rectTransform.Stretch(-10, -10, -10, -10);
        }

        /// <summary>"Level 2 Completed" card, the same design as Level 1's.</summary>
        CanvasGroup BuildCompleteCard(Transform parent)
        {
            var root = UIKit.Rect("LevelComplete", parent).Stretch();
            var group = root.Group(0f, false);
            var dim = UIKit.Img(root, "Dim", "vignette", Color.white, true);
            dim.preserveAspect = false;
            dim.rectTransform.Stretch(-150, -150, -150, -150);
            var card = UIKit.Panel(root, "Card", "panel_parchment");
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(860, 860));
            _completeGlow = UIKit.Img(card.transform, "Glow", "sparkle", new Color(1f, 0.86f, 0.5f, 0.9f)).rectTransform;
            _completeGlow.Place(new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(300, 300));
            UIKit.Img(card.transform, "Halo", "glow", new Color(1f, 0.8f, 0.35f, 0.8f)).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(260, 260));
            UIKit.Img(card.transform, "Key", "icon_key", Color.white).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(170, 170));
            UIKit.Txt(card.transform, "Small", "LEVEL 2 COMPLETED", UIRes.Title, 24, UIRes.Gold, TextAnchor.MiddleCenter).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -292), new Vector2(760, 34));
            UIKit.Txt(card.transform, "Title", "The Lake of Stones", UIRes.Title, 54, UIRes.Ink, TextAnchor.MiddleCenter).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -334), new Vector2(760, 66));
            UIKit.Img(card.transform, "Div", "divider", UIRes.InkSoft).rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -404), new Vector2(440, 24));
            var list = UIKit.Rect("Results", card.transform);
            list.Place(new Vector2(0.5f, 1), new Vector2(0, -440), new Vector2(520, 180));
            UIKit.VList(list, 8);
            foreach (var line in new[] { "Explorer's Note Read", "Stones Awakened", "Key of the Lake obtained" })
            {
                var row = UIKit.Rect("Row", list);
                UIKit.HList(row, 12);
                row.Layout(-1, 40);
                UIKit.Img(row, "Check", "icon_check", Color.white).Layout(36, 36);
                UIKit.Txt(row, "T", line, UIRes.Body, 26, UIRes.Ink).Layout(460, 36);
            }
            var keys = UIKit.Txt(list, "Keys", "", UIRes.Title, 24, UIRes.Warm);
            keys.Layout(-1, 36);
            _completeKeys = keys;
            _completeTime = UIKit.Txt(card.transform, "Time", "", UIRes.Italic, 22, UIRes.InkSoft, TextAnchor.MiddleCenter);
            _completeTime.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 128), new Vector2(700, 30));
            var buttons = UIKit.Rect("Buttons", card.transform);
            buttons.Place(new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(640, 64));
            var h = UIKit.HList(buttons, 20, null, TextAnchor.MiddleCenter);
            h.childControlWidth = false; h.childControlHeight = false;
            UIKit.Btn(buttons, "Continue", CloseComplete, 300, 62);
            UIKit.Btn(buttons, "Main Menu", MainMenu, 300, 62);
            root.gameObject.SetActive(false);
            return group;
        }

        Text _completeKeys, _completeTime;
        RectTransform _completeGlow;

        Image _black;
        bool _completeOpen;

        /// <summary>Taking the key ends Level 2 right away: the card says so and Level 2 gets its tick.</summary>
        IEnumerator ShowComplete()
        {
            float time = Time.timeSinceLevelLoad;
            yield return new WaitForSecondsRealtime(0.9f);
            if (_completeKeys) _completeKeys.text = $"Magic Keys   {SaveSystem.KeyCount} / {SaveSystem.TotalKeys}";
            if (_completeTime) _completeTime.text = $"Time by the lake   {Mathf.FloorToInt(time / 60f):00}:{Mathf.FloorToInt(time % 60f):00}";
            global::FirstPersonController.InputBlocked = true;
            global::FirstPersonController.LockCursor(false);
            if (_hud != null && _hud.victorySound) AudioFX.Play(_hud.victorySound);
            _completeOpen = true;
            // same entrance as Level 1's card: a small pop and the slowly turning star
            _complete.transform.localScale = Vector3.one * 0.92f;
            StartCoroutine(UIKit.FadeGroup(_complete, 1f, 0.6f));
            float t = 0f;
            while (_completeOpen)
            {
                t += Time.unscaledDeltaTime;
                _complete.transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, Mathf.Clamp01(t / 0.5f));
                if (_completeGlow) _completeGlow.localEulerAngles = new Vector3(0, 0, t * 20f);
                yield return null;
            }
        }

        /// <summary>Continue: the card closes and she can walk again; the compass leads back to the forest path.</summary>
        void CloseComplete()
        {
            if (!_completeOpen) return;
            _completeOpen = false;
            _complete.Show(false);
            _complete.gameObject.SetActive(false);
            Time.timeScale = 1f;
            global::FirstPersonController.InputBlocked = false;
            global::FirstPersonController.LockCursor(true);
            // Mariam: after the lake key the player goes straight on to the sealed cave (no camp rest).
            var cave = FindAnyObjectByType<global::CaveEntrance>();
            if (cave != null)
            {
                _cave = cave.enterPoint != null ? cave.enterPoint : cave.transform;
                SetStage(5);
                LevelHUD.Toast("Follow the compass to the sealed cave.");
            }
            else if (Application.CanStreamedLevelBeLoaded(GameManager.Rest2Scene))
            {
                MakeExit();
                SetStage(4);
                LevelHUD.Toast("Follow the compass back to the forest path.");
            }
        }

        /// <summary>A glowing light where she came in: walking into it leads on to the forest (the next rest).</summary>
        void MakeExit()
        {
            if (_exit != null) return;
            var go = new GameObject("ForestPathExit");
            _exit = go.transform;
            Vector3 p = _startPos;
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
            _exit.position = p;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.82f, 0.45f); l.intensity = 6f; l.range = 9f;
            var glow = new GameObject("Glow");
            glow.transform.SetParent(_exit, false);
            glow.transform.localPosition = Vector3.up * 1.4f;
            var sr = glow.AddComponent<SpriteRenderer>();
            sr.sprite = UIRes.Sprite("portal_swirl") ?? UIRes.Sprite("glow");
            sr.color = new Color(1f, 0.85f, 0.5f, 0.9f);
            var sz = sr.sprite != null ? sr.sprite.bounds.size : Vector3.one;
            glow.transform.localScale = new Vector3(2.4f / Mathf.Max(0.01f, sz.x), 2.8f / Mathf.Max(0.01f, sz.y), 1f);
            _exitGlow = glow.transform;
        }

        Transform _exitGlow;
        Transform _cave;

        void UpdateExit()
        {
            if (_exit == null || _player == null || _leaving) return;
            if (_exitGlow != null)
            {
                var cam = Camera.main;
                if (cam != null) _exitGlow.rotation = Quaternion.LookRotation(_exitGlow.position - cam.transform.position);
                _exitGlow.Rotate(0, 0, Time.time * 40f % 360f, Space.Self);
            }
            Vector3 d = _player.position - _exit.position;
            float dist = new Vector2(d.x, d.z).magnitude;
            if (dist > 5f) _exitArmed = true;
            if (_exitArmed && dist < 2.2f) StartCoroutine(Leave());
        }

        IEnumerator Leave()
        {
            _leaving = true;
            global::FirstPersonController.InputBlocked = true;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.2f)
            {
                _black.color = new Color(0, 0, 0, t);
                yield return null;
            }
            _black.color = Color.black;
            global::FirstPersonController.InputBlocked = false;
            SceneManager.LoadScene(GameManager.Rest2Scene);
        }

        // ------------------------------------------------------------------ stone order (from the explorer's note)
        CanvasGroup _orderGroup;
        Image[] _orderGems;
        Image[] _orderChecks;

        void BuildOrderStrip()
        {
            var colors = new System.Collections.Generic.List<(string name, Color col)>();
            if (_note != null && !string.IsNullOrEmpty(_note.body))
            {
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(_note.body, @"<color=(#[0-9A-Fa-f]{6})>\s*(?:<b>)?\s*([A-Za-z]+)"))
                {
                    ColorUtility.TryParseHtmlString(m.Groups[1].Value, out var c);
                    colors.Add((m.Groups[2].Value.ToUpperInvariant(), c));
                }
            }
            if (colors.Count == 0 && _puzzle != null && _puzzle.order != null)
                foreach (var st in _puzzle.order) colors.Add(("STONE", st != null && st.glow ? st.glow.color : Color.white));
            if (colors.Count == 0) return;

            var strip = UIKit.Panel(_hudRoot, "StoneOrder");
            strip.raycastTarget = false;
            strip.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -200), new Vector2(180 + colors.Count * 214, 84));
            var h = UIKit.HList(strip.transform, 10, new RectOffset(22, 22, 8, 8), TextAnchor.MiddleCenter);
            h.childControlWidth = false; h.childControlHeight = false;
            UIKit.Txt(strip.transform, "Label", "STONE ORDER", UIRes.Title, 20, UIRes.Gold, TextAnchor.MiddleCenter).Layout(140, 60).GetComponent<RectTransform>().sizeDelta = new Vector2(140, 60);
            _orderGems = new Image[colors.Count];
            _orderChecks = new Image[colors.Count];
            for (int i = 0; i < colors.Count; i++)
            {
                var cell = UIKit.Rect("Gem" + i, strip.transform);
                cell.sizeDelta = new Vector2(204, 64);
                cell.Layout(204, 64);
                var gem = UIKit.Img(cell, "Gem", "white", colors[i].col);
                gem.preserveAspect = false;
                gem.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(30, 30));
                gem.rectTransform.localEulerAngles = new Vector3(0, 0, 45);
                gem.Outlined(new Color(1f, 0.95f, 0.8f, 0.9f), 2f);
                _orderGems[i] = gem;
                var num = UIKit.Txt(cell, "Text", (i + 1) + ". " + colors[i].name, UIRes.Title, 22, Color.Lerp(colors[i].col, Color.white, 0.45f));
                num.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(56, 0), new Vector2(124, 40));
                num.rectTransform.pivot = new Vector2(0, 0.5f);
                num.Shadowed(new Color(0, 0, 0, 0.8f));
                var chk = UIKit.Img(cell, "Check", "icon_check", Color.white);
                chk.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(30, 0), new Vector2(34, 34));
                chk.gameObject.SetActive(false);
                _orderChecks[i] = chk;
                if (i < colors.Count - 1)
                {
                    var arrow = UIKit.Txt(cell, "Arrow", "›", UIRes.Title, 34, UIRes.Gold, TextAnchor.MiddleCenter);
                    arrow.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-2, 2), new Vector2(20, 50));
                }
            }
            _orderGroup = strip.Group(0f, false);
        }

        void UpdateOrderStrip()
        {
            if (_orderGroup == null) return;
            bool show = (_stage == 0 || _stage == 1) && !_failed;
            _orderGroup.alpha = Mathf.MoveTowards(_orderGroup.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (_puzzle == null || _puzzle.order == null) return;
            for (int i = 0; i < _orderChecks.Length; i++)
            {
                bool lit = i < _puzzle.order.Length && _puzzle.order[i] != null && _puzzle.order[i].IsLit;
                _orderChecks[i].gameObject.SetActive(lit);
                _orderGems[i].enabled = !lit;
            }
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
                    Objective("Press the stones in the order hidden in the note (E)", PuzzleCenter(), "Stone Circle"); break;
                case 2:
                    if (_gem == null) { SetStage(3); return; }
                    Objective("Take the " + _gem.gemName, _gem.transform, _gem.gemName); break;
                case 5:
                    _questTitle.text = "The Sealed Cave";
                    Objective("Open the sealed cave by the lake (solve the rock puzzle)", _cave, "Sealed Cave"); break;
                case 4:
                    _questTitle.text = "Into the Forest";
                    Objective("Walk back to the forest path", _exit, "Forest Path"); break;
                default:
                    _questTitle.text = "Level 2 Complete";
                    Objective("You have the Key of the Lake!", null, ""); break;
            }
        }

        void Objective(string text, Transform target, string name)
        {
            _questObjective.text = string.IsNullOrEmpty(text) ? "" : "◆  " + text;
            global::IslandPauseMenu.Objective = text;   // same objective line in the pause menu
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
#if UNITY_EDITOR
            // editor-only test shortcut: F9 = pretend the key was taken
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f9Key.wasPressedThisFrame && _stage < 3)
            { _stage = 2; if (_gem != null) _gem.gameObject.SetActive(false); }
#endif
            if (_stage == 2 && _gem != null && !_gem.gameObject.activeInHierarchy)
            {
                SetStage(3);
                if (!_keySaved) { _keySaved = true; SaveSystem.SetKey(2); SaveSystem.SetLevelReached(3); StartCoroutine(ShowComplete()); }
            }
            KeyCounter.Set(_keyCounter, SaveSystem.KeyCount);
            LevelBar.Set(_levelBar, 2);

            // mirror Mariam's prompt and toast in the game's style
            if (_hud != null)
            {
                bool p = _hud.promptRoot && _hud.promptRoot.activeInHierarchy && _hud.promptText && !_failed;
                if (p) _promptText.text = _hud.promptText.text.Replace("[E]", "").Replace("E -", "").Trim();
                _promptGroup.alpha = p ? 1f : 0f;
                float ta = _hud.toastGroup ? _hud.toastGroup.alpha : 0f;
                if (ta > 0.01f && _hud.toastText) _toastText.text = _hud.toastText.text;
                _toastGroup.alpha = ta;
            }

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
            UpdateOrderStrip();
            UpdateExit();
            if (_completeOpen && UnityEngine.InputSystem.Keyboard.current != null &&
                (UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame || UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame))
                CloseComplete();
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
