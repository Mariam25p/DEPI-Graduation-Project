using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ForestEscape
{
    /// <summary>
    /// The whole game UI, built from code at startup so nothing has to be wired by hand.
    /// Split in partial files: GameUI (core), GameUI.Hud, GameUI.Windows, GameUI.Menus.
    /// </summary>
    public partial class GameUI : MonoBehaviour
    {
        public static GameUI I { get; private set; }

        Canvas _canvas;
        RectTransform _root, _hudLayer, _windowLayer, _menuLayer, _toastLayer, _fxLayer;
        CanvasGroup _hudGroup;
        Image _fade, _lidTop, _lidBottom, _damage, _introVignette, _flash;

        void Awake()
        {
            I = this;
            SettingsData.Load();
            BuildCanvas();
            BuildHud();
            BuildWindows();
            BuildMenus();
            BuildFx();
        }

        void Start()
        {
            var gm = GameManager.I;
            if (gm != null) { gm.OnStateChanged += OnState; OnState(gm.State); }
            HookGameplayEvents();
        }

        void OnDestroy()
        {
            if (GameManager.I != null) GameManager.I.OnStateChanged -= OnState;
        }

        // ------------------------------------------------------------------ canvas & layers
        void BuildCanvas()
        {
            var go = new GameObject("GameUI_Canvas");
            go.layer = 5;
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            _root = (RectTransform)go.transform;

            _hudLayer = UIKit.Rect("HUD", _root).Stretch();
            _hudGroup = _hudLayer.Group(1f, false);
            _toastLayer = UIKit.Rect("Toasts", _root).Stretch();
            _windowLayer = UIKit.Rect("Windows", _root).Stretch();
            _menuLayer = UIKit.Rect("Menus", _root).Stretch();
            _fxLayer = UIKit.Rect("FX", _root).Stretch();

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }
        }

        void BuildFx()
        {
            _damage = UIKit.Img(_fxLayer, "DamageFlash", "vignette", new Color(0.8f, 0.05f, 0.05f, 0f));
            _damage.preserveAspect = false;
            _damage.rectTransform.Stretch();

            _introVignette = UIKit.Img(_fxLayer, "IntroVignette", "vignette", new Color(0, 0, 0, 0f));
            _introVignette.preserveAspect = false;
            _introVignette.rectTransform.Stretch(-200, -200, -200, -200);

            _lidTop = UIKit.Img(_fxLayer, "EyelidTop", "white", Color.black);
            _lidTop.preserveAspect = false;
            _lidTop.rectTransform.anchorMin = new Vector2(0, 1); _lidTop.rectTransform.anchorMax = new Vector2(1, 1);
            _lidTop.rectTransform.pivot = new Vector2(0.5f, 1f);
            _lidBottom = UIKit.Img(_fxLayer, "EyelidBottom", "white", Color.black);
            _lidBottom.preserveAspect = false;
            _lidBottom.rectTransform.anchorMin = new Vector2(0, 0); _lidBottom.rectTransform.anchorMax = new Vector2(1, 0);
            _lidBottom.rectTransform.pivot = new Vector2(0.5f, 0f);
            SetEyelids(0f);

            _flash = UIKit.Img(_fxLayer, "PortalFlash", "white", new Color(0.85f, 1f, 0.97f, 0f));
            _flash.preserveAspect = false;
            _flash.rectTransform.Stretch();

            _fade = UIKit.Img(_fxLayer, "Fade", "white", new Color(0, 0, 0, 0f));
            _fade.preserveAspect = false;
            _fade.rectTransform.Stretch();
            _fade.raycastTarget = false;
        }

        // ------------------------------------------------------------------ state
        void OnState(GameState s)
        {
            bool hud = s == GameState.Playing || s == GameState.Overlay;
            StopCoroutineSafe(ref _hudFade);
            _hudFade = StartCoroutine(UIKit.FadeGroup(_hudGroup, hud ? 1f : 0f, 0.35f));
            _hudGroup.blocksRaycasts = s == GameState.Playing; // HUD buttons only when playing

            ShowPause(s == GameState.Paused);
            ShowGameOver(s == GameState.GameOver);
            ShowLevelComplete(s == GameState.Completed);
            if (s != GameState.Overlay && s != GameState.Paused) CloseAllWindows(false);
            if (s != GameState.Playing) HidePrompt();
            if (s == GameState.MainMenu || s == GameState.Playing) SetFade(0f);
            if (s == GameState.Playing) EventSystem.current?.SetSelectedGameObject(null);
        }

        Coroutine _hudFade;
        void StopCoroutineSafe(ref Coroutine c) { if (c != null) StopCoroutine(c); c = null; }

        void Update()
        {
            var gm = GameManager.I;
            if (gm == null) return;
            var kb = Keyboard.current;
            if (kb != null && (gm.State == GameState.Playing || gm.State == GameState.Overlay))
            {
                if (kb.iKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame) ToggleWindow(Win.Inventory);
                if (kb.mKey.wasPressedThisFrame) { if (Has("map")) ToggleWindow(Win.Map); else Toast("No map yet", "There must be one somewhere at the camp.", "icon_map"); }
                if (kb.jKey.wasPressedThisFrame) ToggleWindow(Win.Journal);
                if (kb.rKey.wasPressedThisFrame && _riddleKnown) ToggleRiddleSide();
            }
            UpdateHud();
            UpdateToasts();
        }

        static bool Has(string id) => Inventory.I != null && Inventory.I.Has(id);

        // ------------------------------------------------------------------ fades & eyelids
        public void SetFade(float a)
        {
            if (_fade) _fade.color = new Color(0, 0, 0, a);
        }

        public IEnumerator FadeTo(float a, float dur)
        {
            float from = _fade.color.a, t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                SetFade(Mathf.Lerp(from, a, t / dur));
                yield return null;
            }
            SetFade(a);
        }

        /// <summary>0 = eyes open, 1 = eyes closed.</summary>
        public void SetEyelids(float closed)
        {
            float h = 540f * 1.12f * Mathf.Clamp01(closed);
            if (_lidTop) _lidTop.rectTransform.sizeDelta = new Vector2(0, h);
            if (_lidBottom) _lidBottom.rectTransform.sizeDelta = new Vector2(0, h);
            if (_introVignette) _introVignette.color = new Color(0, 0, 0, Mathf.Clamp01(closed * 1.6f));
        }

        /// <summary>Opens the eyes to <paramref name="amount"/>. amount &lt; 1 closes them again; 1 stays open.</summary>
        public IEnumerator Blink(float amount, float dur)
        {
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = t / dur;
                float closed = amount >= 1f ? 1f - Mathf.SmoothStep(0f, 1f, k) : 1f - amount * Mathf.Sin(k * Mathf.PI);
                SetEyelids(closed);
                yield return null;
            }
            SetEyelids(amount >= 1f ? 0f : 1f);
            yield return new WaitForSecondsRealtime(amount >= 1f ? 0f : 0.25f);
        }

        public void FlashDamage() { StartCoroutine(DamageRoutine()); }

        /// <summary>Bright magic flash used when walking through the gate portal.</summary>
        public void PortalFlash() { StartCoroutine(PortalFlashRoutine()); }

        IEnumerator PortalFlashRoutine()
        {
            Color c = new Color(0.85f, 1f, 0.97f, 0f);
            float t = 0f;
            while (t < 0.3f) { t += Time.unscaledDeltaTime; c.a = Mathf.SmoothStep(0f, 0.95f, t / 0.3f); _flash.color = c; yield return null; }
            yield return new WaitForSecondsRealtime(0.15f);
            t = 0f;
            while (t < 1.1f) { t += Time.unscaledDeltaTime; c.a = Mathf.SmoothStep(0.95f, 0f, t / 1.1f); _flash.color = c; yield return null; }
            c.a = 0f; _flash.color = c;
        }

        IEnumerator DamageRoutine()
        {
            float t = 0f;
            while (t < 0.6f)
            {
                t += Time.unscaledDeltaTime;
                _damage.color = new Color(0.8f, 0.05f, 0.05f, Mathf.Sin(t / 0.6f * Mathf.PI) * 0.75f);
                yield return null;
            }
            _damage.color = new Color(0.8f, 0.05f, 0.05f, 0f);
        }

        // ------------------------------------------------------------------ toasts (Notification UI)
        class ToastItem { public RectTransform rt; public CanvasGroup g; public float age; public float life; }
        readonly List<ToastItem> _toasts = new List<ToastItem>();
        RectTransform _toastColumn;

        void EnsureToastColumn()
        {
            if (_toastColumn) return;
            _toastColumn = UIKit.Rect("ToastColumn", _toastLayer);
            _toastColumn.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-36, -128), new Vector2(440, 600));
            var v = UIKit.VList(_toastColumn, 10, null, TextAnchor.UpperRight);
            v.childForceExpandWidth = false;
        }

        public void Toast(string title, string subtitle, string icon = null, float life = 3.8f)
        {
            EnsureToastColumn();
            var panel = UIKit.Panel(_toastColumn, "Toast", "panel_dark", 1f);
            panel.raycastTarget = false;
            var rt = panel.rectTransform;
            rt.Layout(440, -1);
            var h = UIKit.HList(rt, 14, new RectOffset(18, 22, 14, 14));
            h.childAlignment = TextAnchor.MiddleLeft;
            if (!string.IsNullOrEmpty(icon))
            {
                var ic = UIKit.Img(rt, "Icon", icon, Color.white);
                ic.Layout(56, 56);
            }
            var col = UIKit.Rect("Text", rt);
            UIKit.VList(col, 2);
            col.Layout(330, -1, 1);
            var t1 = UIKit.Txt(col, "Title", title, UIRes.Title, 23, UIRes.GoldBright);
            t1.Shadowed(new Color(0, 0, 0, 0.6f));
            if (!string.IsNullOrEmpty(subtitle)) UIKit.Txt(col, "Sub", subtitle, UIRes.Body, 19, UIRes.Ivory);
            var g = rt.Group(0f, false);
            _toasts.Add(new ToastItem { rt = rt, g = g, age = 0f, life = life });
            AudioManager.I?.PlaySfx("notify", 0.5f);
            while (_toasts.Count > 4) { Destroy(_toasts[0].rt.gameObject); _toasts.RemoveAt(0); }
        }

        void UpdateToasts()
        {
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var t = _toasts[i];
                t.age += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(t.age / 0.25f) * Mathf.Clamp01((t.life - t.age) / 0.5f);
                t.g.alpha = a;
                t.rt.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, Mathf.Clamp01(t.age / 0.25f));
                if (t.age >= t.life) { Destroy(t.rt.gameObject); _toasts.RemoveAt(i); }
            }
        }

        // ------------------------------------------------------------------ area announcement
        CanvasGroup _areaGroup;
        Text _areaName, _areaSmall;
        Coroutine _areaCo;

        public void AnnounceArea(string name, string small = "New Area Discovered")
        {
            if (_areaGroup == null)
            {
                var rt = UIKit.Rect("AreaBanner", _toastLayer);
                rt.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -210), new Vector2(1100, 170));
                _areaGroup = rt.Group(0f, false);
                _areaSmall = UIKit.Txt(rt, "Small", "", UIRes.Title, 24, UIRes.Gold, TextAnchor.MiddleCenter);
                _areaSmall.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1100, 36));
                _areaSmall.Shadowed(new Color(0, 0, 0, 0.8f));
                _areaName = UIKit.Txt(rt, "Name", "", UIRes.Title, 64, UIRes.GoldBright, TextAnchor.MiddleCenter);
                _areaName.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -34), new Vector2(1100, 84));
                _areaName.Shadowed(new Color(0, 0, 0, 0.85f), 3f);
                var div = UIKit.Img(rt, "Divider", "divider", Color.white);
                div.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -124), new Vector2(560, 52));
            }
            _areaSmall.text = small.ToUpperInvariant();
            _areaName.text = name;
            if (_areaCo != null) StopCoroutine(_areaCo);
            _areaCo = StartCoroutine(AreaRoutine());
            AudioManager.I?.PlaySfx("whoosh", 0.6f);
        }

        IEnumerator AreaRoutine()
        {
            yield return UIKit.FadeGroup(_areaGroup, 1f, 0.6f);
            yield return new WaitForSecondsRealtime(2.8f);
            yield return UIKit.FadeGroup(_areaGroup, 0f, 1f);
        }
    }
}
