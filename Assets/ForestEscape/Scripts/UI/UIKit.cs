using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ForestEscape
{
    /// <summary>Small factory for building the uGUI hierarchy from code with the game's look.</summary>
    public static class UIKit
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float l = 0, float t = 0, float r = 0, float b = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        /// <summary>Anchor + pivot at the same normalized point, then position and size.</summary>
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Img(Transform parent, string name, string sprite, Color color, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UIRes.Sprite(sprite);
            img.color = color;
            img.raycastTarget = raycast;
            if (img.sprite != null && UIRes.Borders.ContainsKey(sprite))
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            else img.preserveAspect = true;
            return img;
        }

        public static Image Panel(Transform parent, string name, string sprite = "panel_dark", float alpha = 1f)
        {
            var img = Img(parent, name, sprite, new Color(1, 1, 1, alpha), true);
            return img;
        }

        public static Text Txt(Transform parent, string name, string text, Font font, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            if (font != null)
            {
                if (font.name.EndsWith("-Bold")) t.fontStyle = FontStyle.Bold;
                else if (font.name.EndsWith("-Italic")) t.fontStyle = FontStyle.Italic;
            }
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.lineSpacing = 1.05f;
            return t;
        }

        public static T Shadowed<T>(this T g, Color c, float dist = 2f) where T : Graphic
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = c;
            s.effectDistance = new Vector2(dist, -dist);
            return g;
        }

        public static T Outlined<T>(this T g, Color c, float dist = 1.5f) where T : Graphic
        {
            var s = g.gameObject.AddComponent<Outline>();
            s.effectColor = c;
            s.effectDistance = new Vector2(dist, -dist);
            return g;
        }

        public static LayoutElement Layout(this Component c, float prefW = -1, float prefH = -1, float flexW = -1, float flexH = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = prefW; le.preferredHeight = prefH;
            le.flexibleWidth = flexW; le.flexibleHeight = flexH;
            return le;
        }

        public static VerticalLayoutGroup VList(Transform t, float spacing, RectOffset pad = null, TextAnchor align = TextAnchor.UpperLeft, bool fit = false)
        {
            var v = t.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = pad ?? new RectOffset(0, 0, 0, 0);
            v.childAlignment = align;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            if (fit)
            {
                var f = t.gameObject.AddComponent<ContentSizeFitter>();
                f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            return v;
        }

        public static HorizontalLayoutGroup HList(Transform t, float spacing, RectOffset pad = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var h = t.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = pad ?? new RectOffset(0, 0, 0, 0);
            h.childAlignment = align;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return h;
        }

        public static Button Btn(Transform parent, string label, UnityAction onClick, float w = 380, float h = 64, int fontSize = 28)
        {
            // Same look as Mariam's menu buttons: brown body that lightens on hover, gold rim.
            // The body sprite is the hover colour; the tints below bring it to normal / pressed.
            var img = Img(parent, "Btn_" + label, "button_fill", Color.white, true);
            img.rectTransform.sizeDelta = new Vector2(w, h);
            var rim = Img(img.transform, "Rim", "button_rim", Color.white, true);
            rim.rectTransform.Stretch();
            rim.raycastTarget = false;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Tint(UIRes.ButtonNormal, UIRes.ButtonHover);
            cb.highlightedColor = Color.white;
            cb.selectedColor = Tint(UIRes.ButtonNormal, UIRes.ButtonHover);
            cb.pressedColor = Tint(UIRes.ButtonPressed, UIRes.ButtonHover);
            cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            var t = Txt(img.transform, "Label", label, UIRes.Title, fontSize, UIRes.Ivory, TextAnchor.MiddleCenter);
            t.rectTransform.Stretch(12, 4, 12, 4);
            t.Shadowed(new Color(0, 0, 0, 0.6f));
            b.onClick.AddListener(() => AudioManager.I?.PlaySfx("click", 0.6f));
            if (onClick != null) b.onClick.AddListener(onClick);
            img.gameObject.AddComponent<ButtonHoverFx>();
            img.Layout(w, h);
            return b;
        }

        /// <summary>Tint that turns a sprite painted in <paramref name="baseCol"/> into <paramref name="target"/>.</summary>
        static Color Tint(Color target, Color baseCol)
        {
            return new Color(Mathf.Clamp01(target.r / baseCol.r), Mathf.Clamp01(target.g / baseCol.g), Mathf.Clamp01(target.b / baseCol.b), target.a);
        }

        public static Button IconBtn(Transform parent, string icon, UnityAction onClick, float size = 68)
        {
            var img = Img(parent, "IconBtn_" + icon, icon, Color.white, true);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.highlightedColor = new Color(1f, 0.93f, 0.78f);
            cb.pressedColor = new Color(0.75f, 0.62f, 0.45f);
            b.colors = cb;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            b.onClick.AddListener(() => AudioManager.I?.PlaySfx("click", 0.6f));
            if (onClick != null) b.onClick.AddListener(onClick);
            img.gameObject.AddComponent<ButtonHoverFx>();
            return b;
        }

        public static Slider Slider(Transform parent, string label, float min, float max, float value, UnityAction<float> onChange, float width = 620)
        {
            var row = Rect("Row_" + label, parent);
            row.Layout(width, 58);
            var lt = Txt(row, "Label", label, UIRes.Body, 24, UIRes.Ivory);
            lt.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(260, 40));

            var root = Rect("Slider", row);
            root.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(width - 280, 26));
            var bg = Img(root, "Bg", "bar_bg", Color.white, true);
            bg.rectTransform.Stretch();
            var fillArea = Rect("Fill Area", root).Stretch(5, 5, 5, 5);
            var fill = Img(fillArea, "Fill", "bar_fill", new Color(0.95f, 0.78f, 0.42f, 0.95f));
            fill.rectTransform.anchorMin = new Vector2(0, 0); fill.rectTransform.anchorMax = new Vector2(0, 1);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Rect("Handle Area", root).Stretch(12, 0, 12, 0);
            var handle = Img(handleArea, "Handle", "rune_frame", Color.white, true);
            handle.rectTransform.anchorMin = new Vector2(0, 0.5f); handle.rectTransform.anchorMax = new Vector2(0, 0.5f);
            handle.rectTransform.sizeDelta = new Vector2(36, 36);

            var s = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max;
            s.value = value;
            var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
            if (onChange != null) s.onValueChanged.AddListener(onChange);
            return s;
        }

        public class Selector
        {
            public Text value;
            public string[] options;
            public int index;
            public Action<int> onChange;
            public void Set(int i)
            {
                if (options == null || options.Length == 0) return;
                index = (i % options.Length + options.Length) % options.Length;
                value.text = options[index];
            }
            public void Step(int d) { Set(index + d); onChange?.Invoke(index); AudioManager.I?.PlaySfx("click", 0.5f); }
        }

        public static Selector Select(Transform parent, string label, string[] options, int index, Action<int> onChange, float width = 620)
        {
            var row = Rect("Row_" + label, parent);
            row.Layout(width, 58);
            var lt = Txt(row, "Label", label, UIRes.Body, 24, UIRes.Ivory);
            lt.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(260, 40));
            var sel = new Selector { options = options, onChange = onChange };

            var box = Img(row, "Box", "slot", Color.white);
            box.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(width - 280, 50));
            sel.value = Txt(box.transform, "Value", "", UIRes.Title, 24, UIRes.GoldBright, TextAnchor.MiddleCenter);
            sel.value.rectTransform.Stretch(56, 0, 56, 0);

            var left = Txt(box.transform, "Prev", "‹", UIRes.Title, 40, UIRes.Gold, TextAnchor.MiddleCenter);
            left.raycastTarget = true;
            left.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6, 2), new Vector2(46, 46));
            var lb = left.gameObject.AddComponent<Button>(); lb.targetGraphic = left;
            lb.onClick.AddListener(() => sel.Step(-1));
            var right = Txt(box.transform, "Next", "›", UIRes.Title, 40, UIRes.Gold, TextAnchor.MiddleCenter);
            right.raycastTarget = true;
            right.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-6, 2), new Vector2(46, 46));
            var rb = right.gameObject.AddComponent<Button>(); rb.targetGraphic = right;
            rb.onClick.AddListener(() => sel.Step(1));
            sel.Set(index);
            return sel;
        }

        public static CanvasGroup Group(this Component c, float alpha = 1f, bool interactive = true)
        {
            if (!c.TryGetComponent<CanvasGroup>(out var g)) g = c.gameObject.AddComponent<CanvasGroup>();
            g.alpha = alpha; g.interactable = interactive; g.blocksRaycasts = interactive;
            return g;
        }

        public static void Show(this CanvasGroup g, bool on)
        {
            if (g == null) return;
            g.gameObject.SetActive(true);
            g.alpha = on ? 1f : 0f;
            g.interactable = on; g.blocksRaycasts = on;
        }

        public static IEnumerator FadeGroup(CanvasGroup g, float to, float dur)
        {
            if (g == null) yield break;
            float from = g.alpha, t = 0f;
            if (to > 0f) { g.gameObject.SetActive(true); }
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                g.alpha = Mathf.Lerp(from, to, t / dur);
                yield return null;
            }
            g.alpha = to;
            g.interactable = g.blocksRaycasts = to > 0.5f;
        }
    }

    /// <summary>Gentle scale-up on hover for menu buttons.</summary>
    public class ButtonHoverFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        Vector3 _target = Vector3.one;
        public void OnPointerEnter(PointerEventData e)
        {
            var b = GetComponent<Selectable>();
            if (b != null && !b.interactable) return;
            _target = Vector3.one * 1.04f;
        }
        public void OnPointerExit(PointerEventData e) { _target = Vector3.one; }
        void OnDisable() { _target = Vector3.one; transform.localScale = Vector3.one; }
        void Update()
        {
            transform.localScale = Vector3.Lerp(transform.localScale, _target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }
    }
}
