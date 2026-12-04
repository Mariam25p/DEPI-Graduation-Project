using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ForestEscape
{
    /// <summary>
    /// Story moments in the rest areas: the girl talking to herself with answer buttons,
    /// short thoughts at the bottom of the screen, the "camp supplies" card and a caption on the black screen.
    /// </summary>
    public partial class GameUI
    {
        CanvasGroup _dlgWin, _suppliesWin, _thoughtGroup;
        Text _dlgText, _thoughtText, _fadeCaption;
        readonly List<Button> _dlgButtons = new List<Button>();
        int _dlgPick = -1;
        Action _onWindowClosed;
        Coroutine _thoughtCo;

        void BuildDialogueWindows()
        {
            // ---- inner monologue with choices (bottom of the screen)
            var root = UIKit.Rect("Win_Dialogue", _windowLayer).Stretch();
            _dlgWin = root.Group(0f, false);
            var panel = UIKit.Panel(root, "Panel", "panel_dark");
            panel.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1040, 300));
            var who = UIKit.Txt(panel.transform, "Who", "YOU (THINKING)", UIRes.Title, 18, UIRes.Gold);
            who.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -26), new Vector2(400, 26));
            _dlgText = UIKit.Txt(panel.transform, "Text", "", UIRes.Italic, 30, UIRes.Ivory, TextAnchor.UpperLeft);
            _dlgText.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -62), new Vector2(950, 120));
            _dlgText.Shadowed(new Color(0, 0, 0, 0.7f));
            var row = UIKit.Rect("Answers", panel.transform);
            row.Place(new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(960, 64));
            var h = UIKit.HList(row, 18, null, TextAnchor.MiddleCenter);
            h.childControlWidth = false; h.childControlHeight = false;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                _dlgButtons.Add(UIKit.Btn(row, "Answer" + i, () => PickDialogue(idx), 300, 60, 24));
            }
            root.gameObject.SetActive(false);

            // ---- camp supplies card
            var body = Window("Supplies", "Your Camp Supplies", new Vector2(1000, 800), out _suppliesWin, "You packed these at the camp. They will help you tonight.");
            var list = UIKit.Rect("List", body);
            list.Stretch(0, 0, 0, 90);
            UIKit.VList(list, 10);
            void Row(string icon, string name, string hint)
            {
                var r = UIKit.Rect("Row_" + name, list);
                r.Layout(-1, 78);
                UIKit.HList(r, 18, new RectOffset(10, 10, 4, 4));
                UIKit.Img(r, "Icon", icon, Color.white).Layout(66, 66);
                var col = UIKit.Rect("Col", r);
                col.Layout(720, 70);
                UIKit.VList(col, 2);
                UIKit.Txt(col, "Name", name, UIRes.Title, 26, UIRes.GoldBright).Layout(-1, 32);
                UIKit.Txt(col, "Hint", hint, UIRes.Body, 22, UIRes.Ink).Layout(-1, 30);
            }
            Row("icon_lantern", "Lantern", "Press F to light the dark forest at night.");
            Row("icon_map", "Map", "Press M to see where you are and where to camp.");
            Row("icon_compass", "Compass", "Always points to your next goal.");
            Row("icon_tent", "Tent", "Pitch it at a safe spot and sleep until morning.");
            Row("icon_backpack", "Backpack", "Press I to look at everything you carry.");
            var ok = UIKit.Btn(body, "Got it", () => CloseAllWindows(), 300, 62);
            ok.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(300, 62));

            // ---- short thoughts (subtitle, does not stop the game)
            var th = UIKit.Panel(_hudLayer, "Thought");
            th.raycastTarget = false;
            th.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(980, 84));
            _thoughtText = UIKit.Txt(th.transform, "Text", "", UIRes.Italic, 27, UIRes.Ivory, TextAnchor.MiddleCenter);
            _thoughtText.rectTransform.Stretch(28, 8, 28, 8);
            _thoughtText.Shadowed(new Color(0, 0, 0, 0.7f));
            _thoughtGroup = th.Group(0f, false);

            // ---- "night falls in ..." timer (top centre)
            var tp = UIKit.Panel(_hudLayer, "NightTimer");
            tp.raycastTarget = false;
            tp.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(520, 72));
            _timerIcon = UIKit.Img(tp.transform, "Icon", "glow", new Color(1f, 0.75f, 0.35f));
            _timerIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(48, 0), new Vector2(54, 54));
            _timerText = UIKit.Txt(tp.transform, "Text", "", UIRes.Title, 28, UIRes.GoldBright, TextAnchor.MiddleCenter);
            _timerText.rectTransform.Stretch(80, 4, 20, 4);
            _timerText.Shadowed(new Color(0, 0, 0, 0.7f));
            _timerFill = UIKit.Img(tp.transform, "Fill", "white", new Color(1f, 0.78f, 0.4f, 0.85f));
            _timerFill.preserveAspect = false;
            _timerFill.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(440, 5));
            _timerGroup = tp.Group(0f, false);
        }

        CanvasGroup _timerGroup;
        Text _timerText;
        Image _timerIcon, _timerFill;

        /// <summary>Shows the countdown pill. k = 0..1 how much time is left; night = moon colours.</summary>
        public void SetTimer(string text, float k, bool night)
        {
            if (_timerGroup == null) return;
            _timerGroup.alpha = Mathf.MoveTowards(_timerGroup.alpha, 1f, Time.unscaledDeltaTime * 4f);
            _timerText.text = text;
            Color c = night ? new Color(0.62f, 0.75f, 1f) : new Color(1f, 0.75f, 0.35f);
            _timerIcon.color = c;
            _timerFill.color = new Color(c.r, c.g, c.b, 0.85f);
            _timerFill.rectTransform.sizeDelta = new Vector2(440f * Mathf.Clamp01(k), 5f);
        }

        public void HideTimer()
        {
            if (_timerGroup != null) StartCoroutine(UIKit.FadeGroup(_timerGroup, 0f, 0.5f));
        }

        /// <summary>The girl thinks out loud and the player picks what she does.</summary>
        public void ShowChoice(string text, string[] options, Action<int> onPick)
        {
            if (options == null || options.Length == 0) options = new[] { "Continue" };
            _dlgText.text = text;
            for (int i = 0; i < _dlgButtons.Count; i++)
            {
                bool has = i < options.Length;
                _dlgButtons[i].gameObject.SetActive(has);
                if (has) _dlgButtons[i].GetComponentInChildren<Text>().text = options[i];
            }
            _dlgPick = -1;
            OpenWindow(Win.Dialogue);
            _onWindowClosed = () => onPick?.Invoke(_dlgPick);
        }

        void PickDialogue(int i)
        {
            _dlgPick = i;
            CloseAllWindows();
        }

        public void ShowSupplies(Action onClose)
        {
            OpenWindow(Win.Supplies);
            _onWindowClosed = onClose;
        }

        /// <summary>A short thought at the bottom of the screen; the game keeps running.</summary>
        public void ShowThought(string text, float seconds = 4f)
        {
            if (_thoughtCo != null) StopCoroutine(_thoughtCo);
            _thoughtCo = StartCoroutine(Thought(text, seconds));
        }

        IEnumerator Thought(string text, float seconds)
        {
            _thoughtText.text = text;
            yield return UIKit.FadeGroup(_thoughtGroup, 1f, 0.3f);
            yield return new WaitForSecondsRealtime(seconds);
            yield return UIKit.FadeGroup(_thoughtGroup, 0f, 0.4f);
        }

        /// <summary>Text shown in the middle of the black screen (e.g. "The night passes...").</summary>
        public IEnumerator FadeCaption(string text, float hold)
        {
            if (_fadeCaption == null)
            {
                _fadeCaption = UIKit.Txt(_fxLayer, "FadeCaption", "", UIRes.Italic, 44, UIRes.GoldBright, TextAnchor.MiddleCenter);
                _fadeCaption.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 120));
                _fadeCaption.raycastTarget = false;
            }
            _fadeCaption.transform.SetAsLastSibling();
            _fadeCaption.text = text;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.8f) { _fadeCaption.color = new Color(UIRes.GoldBright.r, UIRes.GoldBright.g, UIRes.GoldBright.b, t); yield return null; }
            yield return new WaitForSecondsRealtime(hold);
            for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.8f) { _fadeCaption.color = new Color(UIRes.GoldBright.r, UIRes.GoldBright.g, UIRes.GoldBright.b, t); yield return null; }
            _fadeCaption.color = Color.clear;
        }
    }
}
