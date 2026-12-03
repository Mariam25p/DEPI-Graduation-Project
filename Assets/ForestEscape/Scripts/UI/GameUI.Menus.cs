using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ForestEscape
{
    public partial class GameUI
    {
        CanvasGroup _pause, _settings, _controls, _gameOver, _complete;
        Text _pauseObjective, _completeTime, _completeKeys;
        CanvasGroup _subMenu; // settings or controls currently open
        RectTransform _completeGlow;

        void BuildMenus()
        {
            BuildPause();
            BuildSettings();
            BuildControls();
            BuildGameOver();
            BuildLevelComplete();
        }

        // The title screen now lives in its own scene ("MainMenu", made by Mariam).
        // Level 1 starts straight with the wake-up intro, so there is no in-level main menu.
        public void HideMainMenu() { CloseSub(); }

        // ------------------------------------------------------------------ pause
        void BuildPause()
        {
            var root = UIKit.Rect("Pause", _menuLayer).Stretch();
            _pause = root.Group(0f, false);
            var dim = UIKit.Img(root, "Dim", "white", new Color(0.03f, 0.02f, 0.01f, 0.62f), true);
            dim.preserveAspect = false;
            dim.rectTransform.Stretch();
            var panel = UIKit.Panel(root, "Panel");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 760));
            var t = UIKit.Txt(panel.transform, "Title", "Paused", UIRes.Title, 58, UIRes.GoldBright, TextAnchor.MiddleCenter);
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(460, 70));
            t.Shadowed(new Color(0, 0, 0, 0.8f), 3f);
            var div = UIKit.Img(panel.transform, "Div", "divider", Color.white);
            div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -116), new Vector2(380, 24));
            _pauseObjective = UIKit.Txt(panel.transform, "Objective", "", UIRes.Italic, 21, UIRes.Ivory, TextAnchor.MiddleCenter);
            _pauseObjective.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(440, 56));

            var buttons = UIKit.Rect("Buttons", panel.transform);
            buttons.Place(new Vector2(0.5f, 1), new Vector2(0, -210), new Vector2(380, 520));
            var v = UIKit.VList(buttons, 12, null, TextAnchor.UpperCenter);
            v.childForceExpandWidth = false; v.childControlWidth = false;
            UIKit.Btn(buttons, "Resume", () => GameManager.I?.Resume(), 380, 62);
            UIKit.Btn(buttons, "Settings", () => OpenSub(_settings), 380, 62);
            UIKit.Btn(buttons, "Controls", () => OpenSub(_controls), 380, 62);
            UIKit.Btn(buttons, "Restart Level", () => GameManager.I?.RestartLevel(), 380, 62);
            UIKit.Btn(buttons, "Main Menu", () => GameManager.I?.QuitToMainMenu(), 380, 62);
            UIKit.Btn(buttons, "Quit Game", () => GameManager.I?.QuitGame(), 380, 62);
            root.gameObject.SetActive(false);
        }

        void ShowPause(bool on)
        {
            if (on)
            {
                var o = QuestManager.I != null ? QuestManager.I.CurrentObjective : null;
                _pauseObjective.text = o != null ? "◆  " + o.text : "";
                _pause.Show(true);
            }
            else
            {
                _pause.Show(false);
                _pause.gameObject.SetActive(false);
                if (GameManager.I != null && GameManager.I.State != GameState.MainMenu) CloseSub();
            }
        }

        // ------------------------------------------------------------------ settings & controls
        void BuildSettings()
        {
            var root = UIKit.Rect("Settings", _menuLayer).Stretch();
            _settings = root.Group(0f, false);
            var dim = UIKit.Img(root, "Dim", "white", new Color(0.03f, 0.02f, 0.01f, 0.5f), true);
            dim.preserveAspect = false; dim.rectTransform.Stretch();
            var panel = UIKit.Panel(root, "Panel");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780, 800));
            var t = UIKit.Txt(panel.transform, "Title", "Settings", UIRes.Title, 54, UIRes.GoldBright, TextAnchor.MiddleCenter);
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(700, 70));
            t.Shadowed(new Color(0, 0, 0, 0.8f), 3f);
            var div = UIKit.Img(panel.transform, "Div", "divider", Color.white);
            div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(420, 24));

            var list = UIKit.Rect("List", panel.transform);
            list.Place(new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(640, 520));
            UIKit.VList(list, 10);

            UIKit.Txt(list, "Audio", "AUDIO", UIRes.Title, 18, UIRes.Gold).Layout(-1, 26);
            UIKit.Slider(list, "Master Volume", 0, 1, SettingsData.Master, v => { SettingsData.Master = v; SettingsData.Apply(); SettingsData.Save(); }, 640);
            UIKit.Slider(list, "Music Volume", 0, 1, SettingsData.Music, v => { SettingsData.Music = v; AudioManager.I?.RefreshVolumes(); SettingsData.Save(); }, 640);
            UIKit.Slider(list, "Sound Effects", 0, 1, SettingsData.Sfx, v => { SettingsData.Sfx = v; AudioManager.I?.RefreshVolumes(); SettingsData.Save(); }, 640);
            UIKit.Txt(list, "Gameplay", "GAMEPLAY & GRAPHICS", UIRes.Title, 18, UIRes.Gold).Layout(-1, 34);
            UIKit.Slider(list, "Mouse Sensitivity", 0.2f, 3f, SettingsData.Sensitivity, v => { SettingsData.Sensitivity = v; SettingsData.Save(); }, 640);
            UIKit.Select(list, "Graphics Quality", QualitySettings.names, Mathf.Max(0, SettingsData.Quality < 0 ? QualitySettings.GetQualityLevel() : SettingsData.Quality),
                i => { SettingsData.Quality = i; SettingsData.Apply(); SettingsData.Save(); }, 640);
            UIKit.Select(list, "Fullscreen", new[] { "Off", "On" }, SettingsData.Fullscreen ? 1 : 0,
                i => { SettingsData.Fullscreen = i == 1; SettingsData.Apply(); SettingsData.Save(); }, 640);
            var res = SettingsData.Resolutions;
            var names = new string[res.Count];
            for (int i = 0; i < res.Count; i++) names[i] = $"{res[i].x} × {res[i].y}";
            UIKit.Select(list, "Resolution", names, SettingsData.CurrentResolutionIndex(),
                i => { SettingsData.ResolutionIndex = i; SettingsData.Apply(); SettingsData.Save(); }, 640);

            var back = UIKit.Btn(panel.transform, "Back", () => BackFromSubMenu(), 300, 60);
            back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(300, 60));
            root.gameObject.SetActive(false);
        }

        void BuildControls()
        {
            var root = UIKit.Rect("Controls", _menuLayer).Stretch();
            _controls = root.Group(0f, false);
            var dim = UIKit.Img(root, "Dim", "white", new Color(0.03f, 0.02f, 0.01f, 0.5f), true);
            dim.preserveAspect = false; dim.rectTransform.Stretch();
            var panel = UIKit.Panel(root, "Panel");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 840));
            var t = UIKit.Txt(panel.transform, "Title", "Controls", UIRes.Title, 54, UIRes.GoldBright, TextAnchor.MiddleCenter);
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(640, 70));
            t.Shadowed(new Color(0, 0, 0, 0.8f), 3f);
            var div = UIKit.Img(panel.transform, "Div", "divider", Color.white);
            div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(420, 24));
            var list = UIKit.Rect("List", panel.transform);
            list.Place(new Vector2(0.5f, 1), new Vector2(0, -146), new Vector2(560, 580));
            UIKit.VList(list, 6);
            (string key, string action)[] rows =
            {
                ("W A S D", "Move"), ("Mouse", "Look around"), ("Space", "Jump"), ("Shift", "Run"),
                ("E", "Interact"), ("I", "Inventory"), ("M", "Map"), ("J", "Journal"),
                ("R", "Show / hide the inscription"), ("F", "Lantern"), ("Esc", "Pause"),
            };
            foreach (var (key, action) in rows)
            {
                var row = UIKit.Rect("Row", list);
                row.Layout(-1, 46);
                var cap = UIKit.Img(row, "Cap", "slot", Color.white);
                cap.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(150, 44));
                var kt = UIKit.Txt(cap.transform, "K", key, UIRes.Title, 22, UIRes.GoldBright, TextAnchor.MiddleCenter);
                kt.rectTransform.Stretch();
                var at = UIKit.Txt(row, "A", action, UIRes.Body, 24, UIRes.Ivory, TextAnchor.MiddleLeft);
                at.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(180, 0), new Vector2(380, 44));
            }
            var back = UIKit.Btn(panel.transform, "Back", () => BackFromSubMenu(), 300, 60);
            back.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(300, 60));
            root.gameObject.SetActive(false);
        }

        void OpenSub(CanvasGroup g)
        {
            CloseSub();
            _subMenu = g;
            g.transform.SetAsLastSibling();
            g.gameObject.SetActive(true);
            g.alpha = 0f;
            StartCoroutine(UIKit.FadeGroup(g, 1f, 0.15f));
        }

        void CloseSub()
        {
            if (_subMenu == null) return;
            _subMenu.Show(false);
            _subMenu.gameObject.SetActive(false);
            _subMenu = null;
        }

        /// <summary>Closes Settings/Controls if open. Returns true when something was closed.</summary>
        public bool BackFromSubMenu()
        {
            if (_subMenu == null) return false;
            CloseSub();
            AudioManager.I?.PlaySfx("click", 0.5f);
            return true;
        }

        // ------------------------------------------------------------------ game over
        void BuildGameOver()
        {
            var root = UIKit.Rect("GameOver", _menuLayer).Stretch();
            _gameOver = root.Group(0f, false);
            var vig = UIKit.Img(root, "Vignette", "vignette", new Color(0.5f, 0.02f, 0.02f, 1f));
            vig.preserveAspect = false; vig.rectTransform.Stretch(-100, -100, -100, -100);
            var t = UIKit.Txt(root, "Title", "Game Over", UIRes.Title, 96, UIRes.Danger, TextAnchor.MiddleCenter);
            t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1200, 120));
            t.Shadowed(new Color(0, 0, 0, 0.9f), 4f);
            var s = UIKit.Txt(root, "Sub", "Your strength fades... but the forest is not done with you yet.", UIRes.Italic, 28, UIRes.Ivory, TextAnchor.MiddleCenter);
            s.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(1200, 40));
            s.Shadowed(new Color(0, 0, 0, 0.9f));
            var buttons = UIKit.Rect("Buttons", root);
            buttons.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(380, 150));
            var v = UIKit.VList(buttons, 14, null, TextAnchor.UpperCenter);
            v.childForceExpandWidth = false; v.childControlWidth = false;
            UIKit.Btn(buttons, "Restart", () => GameManager.I?.RestartLevel());
            UIKit.Btn(buttons, "Main Menu", () => GameManager.I?.QuitToMainMenu());
            root.gameObject.SetActive(false);
        }

        void ShowGameOver(bool on)
        {
            if (on) StartCoroutine(UIKit.FadeGroup(_gameOver, 1f, 0.8f));
            else { _gameOver.Show(false); _gameOver.gameObject.SetActive(false); }
        }

        // ------------------------------------------------------------------ level complete card
        void BuildLevelComplete()
        {
            var root = UIKit.Rect("LevelComplete", _menuLayer).Stretch();
            _complete = root.Group(0f, false);
            var dim = UIKit.Img(root, "Dim", "vignette", new Color(1, 1, 1, 1f), true);
            dim.preserveAspect = false; dim.rectTransform.Stretch(-150, -150, -150, -150);

            var card = UIKit.Panel(root, "Card", "panel_parchment");
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(860, 860));

            _completeGlow = UIKit.Img(card.transform, "Glow", "sparkle", new Color(1f, 0.86f, 0.5f, 0.9f)).rectTransform;
            _completeGlow.Place(new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(300, 300));
            var halo = UIKit.Img(card.transform, "Halo", "glow", new Color(1f, 0.8f, 0.35f, 0.8f));
            halo.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(260, 260));
            var key = UIKit.Img(card.transform, "Key", "icon_key", Color.white);
            key.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(170, 170));

            var small = UIKit.Txt(card.transform, "Small", "LEVEL 1 COMPLETED", UIRes.Title, 24, UIRes.Gold, TextAnchor.MiddleCenter);
            small.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -292), new Vector2(760, 34));
            var title = UIKit.Txt(card.transform, "Title", "The Guardians' Glade", UIRes.Title, 54, UIRes.Ink, TextAnchor.MiddleCenter);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -334), new Vector2(760, 66));
            var div = UIKit.Img(card.transform, "Div", "divider", UIRes.InkSoft);
            div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -404), new Vector2(440, 24));

            var list = UIKit.Rect("Results", card.transform);
            list.Place(new Vector2(0.5f, 1), new Vector2(0, -440), new Vector2(520, 180));
            UIKit.VList(list, 8);
            foreach (var line in new[] { "Puzzle Solved", "Portal Activated", "Key of the Four Guardians obtained" })
            {
                var row = UIKit.Rect("Row", list);
                UIKit.HList(row, 12);
                row.Layout(-1, 40);
                UIKit.Img(row, "Check", "icon_check", Color.white).Layout(36, 36);
                UIKit.Txt(row, "T", line, UIRes.Body, 26, UIRes.Ink).Layout(460, 36);
            }
            _completeKeys = UIKit.Txt(list, "Keys", "", UIRes.Title, 24, UIRes.Warm);
            _completeKeys.Layout(-1, 36);
            _completeTime = UIKit.Txt(card.transform, "Time", "", UIRes.Italic, 22, UIRes.InkSoft, TextAnchor.MiddleCenter);
            _completeTime.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 128), new Vector2(700, 30));

            var buttons = UIKit.Rect("Buttons", card.transform);
            buttons.Place(new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(640, 64));
            var h = UIKit.HList(buttons, 20, null, TextAnchor.MiddleCenter);
            h.childControlWidth = false; h.childControlHeight = false;
            UIKit.Btn(buttons, "Continue", () => GameManager.I?.ContinueToNextLevel(), 300, 62);
            UIKit.Btn(buttons, "Main Menu", () => GameManager.I?.QuitToMainMenu(), 300, 62);
            root.gameObject.SetActive(false);
        }

        void ShowLevelComplete(bool on)
        {
            if (on)
            {
                float time = GameManager.I != null ? GameManager.I.LevelTime : 0f;
                _completeTime.text = $"Time in the woods   {Mathf.FloorToInt(time / 60f):00}:{Mathf.FloorToInt(time % 60f):00}";
                _completeKeys.text = $"Magic Keys   {Mathf.Max(1, SaveSystem.KeyCount)} / 5";
                StartCoroutine(CompleteRoutine());
            }
            else { _complete.Show(false); _complete.gameObject.SetActive(false); }
        }

        IEnumerator CompleteRoutine()
        {
            yield return new WaitForSecondsRealtime(0.4f);
            _complete.transform.localScale = Vector3.one * 0.92f;
            StartCoroutine(UIKit.FadeGroup(_complete, 1f, 0.6f));
            float t = 0f;
            while (_complete != null && GameManager.I != null && GameManager.I.State == GameState.Completed)
            {
                t += Time.unscaledDeltaTime;
                _complete.transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, Mathf.Clamp01(t / 0.5f));
                if (_completeGlow) _completeGlow.localEulerAngles = new Vector3(0, 0, t * 20f);
                yield return null;
            }
        }
    }
}
