using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ForestEscape
{
    public partial class GameUI
    {
        CanvasGroup _gateWin;
        Text _gateQuestion;
        readonly List<Button> _gateButtons = new List<Button>();
        GateRiddle _gateSource;

        void BuildGateRiddleWindow()
        {
            var body = Window("GateRiddle", "The Riddle of the Lake Gate", new Vector2(980, 760), out _gateWin, "Answer correctly to open the gate. A wrong answer costs a heart.");
            _gateQuestion = UIKit.Txt(body, "Question", "", UIRes.Italic, 28, UIRes.Ink, TextAnchor.MiddleCenter);
            _gateQuestion.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(820, 190));
            _gateQuestion.Shadowed(new Color(0, 0, 0, 0.6f), 1.2f);
            var list = UIKit.Rect("Answers", body);
            list.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -220), new Vector2(560, 300));
            var v = UIKit.VList(list, 12, null, TextAnchor.UpperCenter);
            v.childForceExpandWidth = false; v.childControlWidth = false;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                _gateButtons.Add(UIKit.Btn(list, "Answer" + i, () => PickGateAnswer(idx), 560, 62, 26));
            }
        }

        public void OpenGateRiddle(GateRiddle source)
        {
            if (source == null) return;
            _gateSource = source;
            _gateQuestion.text = source.question;
            var titleTxt = _gateWin.transform.Find("Panel/Title");
            if (titleTxt != null && titleTxt.TryGetComponent<Text>(out var tt)) tt.text = source.title;
            for (int i = 0; i < _gateButtons.Count; i++)
            {
                bool has = source.options != null && i < source.options.Length;
                _gateButtons[i].gameObject.SetActive(has);
                if (has) _gateButtons[i].GetComponentInChildren<Text>().text = source.options[i];
            }
            OpenWindow(Win.GateRiddle);
        }

        void PickGateAnswer(int index)
        {
            var src = _gateSource;
            CloseAllWindows();          // back to playing first, so a wrong answer can cost a heart
            if (src != null) src.Answer(index);
        }
    }
}
