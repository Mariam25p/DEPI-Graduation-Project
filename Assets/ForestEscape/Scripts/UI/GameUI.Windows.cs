using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ForestEscape
{
    public partial class GameUI
    {
        public enum Win { None, Inventory, Map, Journal, Riddle, GateRiddle, Dialogue, Supplies }
        Win _open = Win.None;
        bool _invOpen => _open == Win.Inventory;
        bool _journalOpen => _open == Win.Journal;

        CanvasGroup _invWin, _mapWin, _journalWin, _riddleWin;

        // inventory
        readonly List<Image> _invSlotIcons = new List<Image>();
        readonly List<Text> _invSlotNames = new List<Text>();
        readonly List<Button> _invSlotBtns = new List<Button>();
        Image _invDetailIcon;
        Text _invDetailName, _invDetailDesc, _invKeys;
        Button _invUseBtn;
        string _invSelected;

        // map
        RawImage _mapImage;
        RectTransform _mapMarkers, _mapPlayer;
        Text _mapWaiting;
        readonly List<(Transform t, RectTransform rt, CollectibleItem item)> _mapPins = new List<(Transform, RectTransform, CollectibleItem)>();
        RectTransform _mapTargetRing;

        // journal
        Text _jTitle, _jDesc, _jProgress;
        RectTransform _jObjectives, _jCompleted;

        void BuildWindows()
        {
            BuildInventoryWindow();
            BuildMapWindow();
            BuildJournalWindow();
            BuildRiddleWindow();
            BuildGateRiddleWindow();
            BuildDialogueWindows();
        }

        RectTransform Window(string id, string title, Vector2 size, out CanvasGroup group, string subtitle = null)
        {
            var root = UIKit.Rect("Win_" + id, _windowLayer).Stretch();
            var dim = UIKit.Img(root, "Backdrop", "white", new Color(0.04f, 0.03f, 0.02f, 0.6f), true);
            dim.preserveAspect = false;
            dim.rectTransform.Stretch();
            var panel = UIKit.Panel(root, "Panel", "panel_parchment");
            panel.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var t = UIKit.Txt(panel.transform, "Title", title, UIRes.Title, 46, UIRes.Ink, TextAnchor.MiddleCenter);
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(size.x - 160, 60));
            float y = -96;
            if (!string.IsNullOrEmpty(subtitle))
            {
                var st = UIKit.Txt(panel.transform, "Subtitle", subtitle, UIRes.Italic, 22, UIRes.InkSoft, TextAnchor.MiddleCenter);
                st.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -98), new Vector2(size.x - 160, 30));
                y = -126;
            }
            var div = UIKit.Img(panel.transform, "Divider", "divider", UIRes.InkSoft);
            div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(420, 22));
            var close = UIKit.IconBtn(panel.transform, "icon_close", () => CloseAllWindows(), 58);
            close.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(-34, -34), new Vector2(58, 58));
            group = root.Group(0f, false);
            root.gameObject.SetActive(false);
            var body = UIKit.Rect("Body", panel.transform).Stretch(56, -y + 24, 56, 50);
            return body;
        }

        // ------------------------------------------------------------------ open / close
        public void ToggleWindow(Win w)
        {
            if (_open == w) { CloseAllWindows(); return; }
            OpenWindow(w);
        }

        public void OpenWindow(Win w)
        {
            var gm = GameManager.I;
            if (gm == null || (gm.State != GameState.Playing && gm.State != GameState.Overlay)) return;
            CloseAllWindows(false);
            _open = w;
            var g = GroupFor(w);
            if (g == null) return;
            g.gameObject.SetActive(true);
            g.alpha = 0f;
            StartCoroutine(UIKit.FadeGroup(g, 1f, 0.18f));
            gm.OpenOverlay();
            HidePrompt();
            AudioManager.I?.PlaySfx("whoosh", 0.35f, 1.6f);
            if (w == Win.Inventory) RefreshInventory();
            if (w == Win.Journal) RefreshJournal();
            if (w == Win.Map) RefreshMap();
        }

        public void OpenMap() => OpenWindow(Win.Map);
        public void OpenRiddle() => OpenWindow(Win.Riddle);

        public void CloseAllWindows() => CloseAllWindows(true);

        public void CloseAllWindows(bool resumeGame)
        {
            foreach (var g in new[] { _invWin, _mapWin, _journalWin, _riddleWin, _gateWin, _dlgWin, _suppliesWin })
            {
                if (g == null) continue;
                g.alpha = 0f; g.interactable = g.blocksRaycasts = false;
                g.gameObject.SetActive(false);
            }
            bool wasOpen = _open != Win.None;
            _open = Win.None;
            if (resumeGame && wasOpen) GameManager.I?.CloseOverlay();
            var cb = _onWindowClosed; // story windows report back when they close
            _onWindowClosed = null;
            cb?.Invoke();
        }

        CanvasGroup GroupFor(Win w)
        {
            switch (w)
            {
                case Win.Inventory: return _invWin;
                case Win.Map: return _mapWin;
                case Win.Journal: return _journalWin;
                case Win.Riddle: return _riddleWin;
                case Win.GateRiddle: return _gateWin;
                case Win.Dialogue: return _dlgWin;
                case Win.Supplies: return _suppliesWin;
            }
            return null;
        }

        void LateUpdate()
        {
            if (_open == Win.Map) UpdateMap();
        }

        // ------------------------------------------------------------------ inventory window
        void BuildInventoryWindow()
        {
            var body = Window("Inventory", "Satchel", new Vector2(1080, 680), out _invWin, "Everything you carry on your journey");

            var grid = UIKit.Rect("Grid", body);
            grid.Place(new Vector2(0, 1), new Vector2(0, 0), new Vector2(470, 340));
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(140, 160);
            gl.spacing = new Vector2(12, 12);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 3;
            for (int i = 0; i < 6; i++)
            {
                var cell = UIKit.Rect("Cell" + i, grid);
                var slot = UIKit.Img(cell, "Slot", "slot", Color.white, true);
                slot.rectTransform.Place(new Vector2(0.5f, 1), Vector2.zero, new Vector2(128, 128));
                var btn = slot.gameObject.AddComponent<Button>();
                btn.targetGraphic = slot;
                var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
                var ic = UIKit.Img(slot.transform, "Icon", "icon_map", Color.white);
                ic.rectTransform.Stretch(16, 16, 16, 16);
                var nm = UIKit.Txt(cell, "Name", "", UIRes.Body, 17, UIRes.Ink, TextAnchor.UpperCenter);
                nm.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(140, 30));
                _invSlotIcons.Add(ic); _invSlotNames.Add(nm); _invSlotBtns.Add(btn);
            }

            var detail = UIKit.Img(body, "Detail", "slot", new Color(1f, 1f, 1f, 0.9f));
            detail.rectTransform.Place(new Vector2(1, 1), new Vector2(0, 0), new Vector2(470, 440));
            _invDetailIcon = UIKit.Img(detail.transform, "Icon", "icon_backpack", Color.white);
            _invDetailIcon.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(150, 150));
            _invDetailName = UIKit.Txt(detail.transform, "Name", "", UIRes.Title, 32, UIRes.GoldBright, TextAnchor.MiddleCenter);
            _invDetailName.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -186), new Vector2(430, 44));
            _invDetailName.Shadowed(new Color(0, 0, 0, 0.7f));
            _invDetailDesc = UIKit.Txt(detail.transform, "Desc", "", UIRes.Body, 21, UIRes.Ivory, TextAnchor.UpperCenter);
            _invDetailDesc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -236), new Vector2(420, 130));
            _invDetailDesc.Shadowed(new Color(0, 0, 0, 0.5f), 1f);
            _invUseBtn = UIKit.Btn(detail.transform, "Use Item", () => { if (_invSelected != null) { var id = _invSelected; Inventory.I?.Use(id); if (id == "map") return; RefreshInventory(); } }, 220, 56, 24);
            _invUseBtn.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(220, 56));

            _invKeys = UIKit.Txt(body, "Keys", "", UIRes.Title, 22, UIRes.Ink, TextAnchor.MiddleLeft);
            _invKeys.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 50), new Vector2(470, 34));
            var hint = UIKit.Txt(body, "Hint", "Click an item to inspect it   ·   I  close", UIRes.Italic, 19, UIRes.InkSoft, TextAnchor.MiddleLeft);
            hint.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 10), new Vector2(600, 30));
        }

        void RefreshInventory()
        {
            var items = Inventory.I != null ? Inventory.I.Items : new List<string>();
            for (int i = 0; i < _invSlotIcons.Count; i++)
            {
                bool has = i < items.Count;
                var data = has ? ItemDB.Get(items[i]) : null;
                _invSlotIcons[i].gameObject.SetActive(has);
                if (has) _invSlotIcons[i].sprite = UIRes.Sprite(data.icon);
                _invSlotNames[i].text = has ? data.name : "";
                _invSlotBtns[i].onClick.RemoveAllListeners();
                if (has)
                {
                    string id = data.id;
                    _invSlotBtns[i].onClick.AddListener(() => { AudioManager.I?.PlaySfx("click", 0.5f); _invSelected = id; RefreshInventory(); });
                }
                _invSlotBtns[i].targetGraphic.color = has && data.id == _invSelected ? new Color(1f, 0.86f, 0.55f) : Color.white;
            }
            if (_invSelected == null && items.Count > 0) _invSelected = items[items.Count - 1];
            var sel = _invSelected != null ? ItemDB.Get(_invSelected) : null;
            _invDetailIcon.gameObject.SetActive(sel != null);
            if (sel != null)
            {
                _invDetailIcon.sprite = UIRes.Sprite(sel.icon);
                _invDetailName.text = sel.name;
                _invDetailDesc.text = sel.description;
                _invUseBtn.gameObject.SetActive(sel.usable);
            }
            else
            {
                _invDetailName.text = "Empty";
                _invDetailDesc.text = "Your satchel is empty. Look around the camp.";
                _invUseBtn.gameObject.SetActive(false);
            }
            int keys = Mathf.Max(SaveSystem.KeyCount, Inventory.I != null && Inventory.I.Has("key") ? 1 : 0);
            _invKeys.text = $"Magic Keys   <color=#ffd98a>{keys} / {SaveSystem.TotalKeys}</color>";
        }

        // ------------------------------------------------------------------ map window
        void BuildMapWindow()
        {
            var body = Window("Map", "Ancient Map", new Vector2(980, 1000), out _mapWin);
            var frame = UIKit.Img(body, "Frame", "panel_dark", Color.white);
            frame.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(620, 760));
            _mapImage = UIKit.Rect("Image", frame.transform).Stretch(14, 14, 14, 14).gameObject.AddComponent<RawImage>();
            _mapImage.color = new Color(1f, 0.9f, 0.72f);
            _mapImage.raycastTarget = false;
            _mapMarkers = UIKit.Rect("Markers", _mapImage.transform).Stretch();
            _mapWaiting = UIKit.Txt(frame.transform, "Waiting", "The ink is still drying...", UIRes.Italic, 26, UIRes.Ivory, TextAnchor.MiddleCenter);
            _mapWaiting.rectTransform.Stretch();

            _mapTargetRing = UIKit.Img(_mapMarkers, "TargetRing", "glow", new Color(1f, 0.85f, 0.45f, 0.95f)).rectTransform;
            _mapTargetRing.sizeDelta = new Vector2(70, 70);
            _mapPlayer = UIKit.Img(_mapMarkers, "Player", "icon_player", Color.white).rectTransform;
            _mapPlayer.sizeDelta = new Vector2(34, 34);

            var legend = UIKit.Rect("Legend", body);
            legend.Place(new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(860, 48));
            UIKit.HList(legend, 10, null, TextAnchor.MiddleCenter);
            void Legend(string icon, string label)
            {
                var i = UIKit.Img(legend, "L_" + icon, icon, Color.white); i.Layout(38, 38);
                var t = UIKit.Txt(legend, "T_" + icon, label, UIRes.Body, 20, UIRes.Ink); t.horizontalOverflow = HorizontalWrapMode.Overflow; t.Layout(-1, 38);
                var sp = UIKit.Rect("Space", legend); sp.Layout(18, 10);
            }
            Legend("icon_player", "You");
            Legend("icon_camp", "Camp");
            Legend("marker", "Supplies");
            Legend("icon_gate", "Ancient Gate");
            Legend("icon_plaza", "Guardians' Glade");
        }

        RectTransform MapPin(string icon, float size)
        {
            var rt = UIKit.Img(_mapMarkers, "Pin_" + icon, icon, Color.white).rectTransform;
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        bool _mapPinsBuilt;
        void RefreshMap()
        {
            var mc = MapCapture.I;
            bool ready = mc != null && mc.Ready && mc.Texture != null;
            _mapImage.texture = ready ? mc.Texture : null;
            _mapImage.enabled = ready;
            _mapWaiting.gameObject.SetActive(!ready);
            if (!_mapPinsBuilt && ready)
            {
                _mapPinsBuilt = true;
                var q = QuestManager.I;
                if (q != null)
                {
                    if (q.campTarget) _mapPins.Add((q.campTarget, MapPin("icon_camp", 48), null));
                    if (q.gateTarget) _mapPins.Add((q.gateTarget, MapPin("icon_gate", 48), null));
                    if (q.plazaTarget) _mapPins.Add((q.plazaTarget, MapPin("icon_plaza", 52), null));
                }
                foreach (var c in FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    _mapPins.Add((c.transform, MapPin("marker", 26), c));
                _mapTargetRing.SetAsLastSibling();
                _mapPlayer.SetAsLastSibling();
            }
            UpdateMap();
        }

        void UpdateMap()
        {
            var mc = MapCapture.I;
            if (mc == null || !mc.Ready) return;
            var rect = _mapMarkers.rect;
            Vector2 ToLocal(Vector3 world)
            {
                var uv = mc.WorldToMap(world);
                return new Vector2((uv.x - 0.5f) * rect.width, (uv.y - 0.5f) * rect.height);
            }
            foreach (var (t, rt, item) in _mapPins)
            {
                bool vis = t != null && (item == null || item.gameObject.activeInHierarchy);
                rt.gameObject.SetActive(vis);
                if (vis) rt.anchoredPosition = ToLocal(t.position);
            }
            var p = GameManager.I != null ? GameManager.I.player : null;
            if (p != null)
            {
                _mapPlayer.anchoredPosition = ToLocal(p.transform.position);
                _mapPlayer.localEulerAngles = new Vector3(0, 0, -p.transform.eulerAngles.y);
            }
            var target = QuestManager.I != null ? QuestManager.I.CurrentTarget : null;
            _mapTargetRing.gameObject.SetActive(target != null);
            if (target != null)
            {
                _mapTargetRing.anchoredPosition = ToLocal(target.position);
                float s = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.2f;
                _mapTargetRing.localScale = Vector3.one * s;
            }
        }

        // ------------------------------------------------------------------ journal (Quest UI)
        void BuildJournalWindow()
        {
            var body = Window("Journal", "Journal", new Vector2(1040, 700), out _journalWin, "Current mission and completed quests");
            var left = UIKit.Rect("Left", body);
            left.Place(new Vector2(0, 1), new Vector2(0, 0), new Vector2(560, 470));
            UIKit.VList(left, 8);
            var cm = UIKit.Txt(left, "CM", "CURRENT MISSION", UIRes.Title, 18, UIRes.InkSoft); cm.Layout(-1, 24);
            _jTitle = UIKit.Txt(left, "Title", "", UIRes.Title, 34, UIRes.Ink);
            _jDesc = UIKit.Txt(left, "Desc", "", UIRes.Body, 21, UIRes.InkSoft);
            var ob = UIKit.Txt(left, "OB", "OBJECTIVES", UIRes.Title, 18, UIRes.InkSoft); ob.Layout(-1, 34);
            _jObjectives = UIKit.Rect("Objectives", left);
            UIKit.VList(_jObjectives, 6);
            _jProgress = UIKit.Txt(left, "Progress", "", UIRes.Title, 21, UIRes.Gold);

            var right = UIKit.Img(body, "Right", "slot", new Color(1f, 1f, 1f, 0.9f));
            right.rectTransform.Place(new Vector2(1, 1), new Vector2(0, 0), new Vector2(330, 470));
            var ct = UIKit.Txt(right.transform, "CT", "COMPLETED", UIRes.Title, 18, UIRes.Ivory, TextAnchor.MiddleCenter);
            ct.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(300, 28));
            _jCompleted = UIKit.Rect("Completed", right.transform);
            _jCompleted.Place(new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(290, 390));
            UIKit.VList(_jCompleted, 8);

            var hint = UIKit.Txt(body, "Hint", "J  close", UIRes.Italic, 19, UIRes.InkSoft, TextAnchor.MiddleLeft);
            hint.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 6), new Vector2(400, 30));
        }

        void RefreshJournal()
        {
            if (_jObjectives == null) return;
            foreach (Transform c in _jObjectives) Destroy(c.gameObject);
            foreach (Transform c in _jCompleted) Destroy(c.gameObject);
            var q = QuestManager.I;
            var cur = q != null ? q.Current : null;
            _jTitle.text = cur != null ? cur.title : "All quests complete";
            _jDesc.text = cur != null ? cur.description : "The glade is quiet now.";
            if (cur != null)
            {
                foreach (var o in cur.objectives)
                {
                    var row = UIKit.Rect("Obj", _jObjectives);
                    UIKit.HList(row, 10);
                    row.Layout(-1, 34);
                    var ic = UIKit.Img(row, "Icon", o.done ? "icon_check" : "rune_frame", Color.white);
                    ic.Layout(28, 28);
                    var t = UIKit.Txt(row, "Text", o.text + (o.required > 1 ? $" ({o.progress}/{o.required})" : ""), UIRes.Body, 22, o.done ? new Color(UIRes.InkSoft.r, UIRes.InkSoft.g, UIRes.InkSoft.b, 0.55f) : UIRes.Ink);
                    t.Layout(480, 30);
                }
                _jProgress.text = $"Quest Progress   {cur.DoneCount} / {cur.objectives.Count}";
            }
            else _jProgress.text = "";
            if (q != null)
            {
                foreach (var cq in q.Completed)
                {
                    var row = UIKit.Rect("Done", _jCompleted);
                    UIKit.HList(row, 8);
                    row.Layout(-1, 30);
                    var ic = UIKit.Img(row, "Icon", "icon_check", Color.white); ic.Layout(26, 26);
                    var t = UIKit.Txt(row, "T", cq.title, UIRes.Body, 21, UIRes.Ivory); t.Layout(240, 28);
                }
            }
        }

        // ------------------------------------------------------------------ riddle (Ancient Note)
        void BuildRiddleWindow()
        {
            var body = Window("Riddle", RiddleTitle, new Vector2(980, 960), out _riddleWin, "An ancient inscription glows on the stone");
            var rows = UIKit.Rect("Verses", body);
            rows.Place(new Vector2(0.5f, 1), new Vector2(0, -4), new Vector2(840, 476));
            UIKit.VList(rows, 6);
            for (int i = 0; i < 4; i++) VerseRow(rows, i, 112f, 104f, 25, 840f);
            var foot = UIKit.Txt(body, "Footer", RiddleFooter, UIRes.Title, 24, UIRes.Gold, TextAnchor.MiddleCenter);
            foot.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -486), new Vector2(820, 34));

            var box = UIKit.Img(body, "HowTo", "slot", new Color(1f, 1f, 1f, 0.95f));
            box.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(840, 220));
            var how = UIKit.Txt(box.transform, "Title", "HOW TO SOLVE", UIRes.Title, 19, UIRes.Warm, TextAnchor.MiddleCenter);
            how.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(800, 26));
            var ins = UIKit.Txt(box.transform, "Text", RiddleHowTo + "\nWalk up to a guardian and press <b>E</b>. A wrong guardian puts them all back to sleep.",
                UIRes.Body, 21, UIRes.Ivory, TextAnchor.UpperCenter);
            ins.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(800, 96));
            for (int i = 0; i < 4; i++)
            {
                int el = RuneDisplayOrder[i];
                var fr = UIKit.Img(box.transform, "Rune" + i, "rune_frame", Color.white);
                fr.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(-300 + i * 200, 16), new Vector2(50, 50));
                var s = UIKit.Img(fr.transform, "S", null, Color.white);
                s.sprite = StatueSprite(el); s.preserveAspect = true;
                s.rectTransform.Stretch(4, 4, 4, 4);
                var n = UIKit.Txt(box.transform, "N" + i, GuardianLabel(el), UIRes.Body, 17, UIRes.Ivory, TextAnchor.MiddleLeft);
                n.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 0.5f), new Vector2(-270 + i * 200, 41), new Vector2(150, 40));
                n.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            var close = UIKit.Txt(body, "Close", "R  reopen anytime", UIRes.Italic, 17, UIRes.InkSoft, TextAnchor.MiddleRight);
            close.rectTransform.Place(new Vector2(1, 0), new Vector2(0, -36), new Vector2(300, 26));
        }

        /// <summary>Statue name + element, as written on each pedestal.</summary>
        public static string GuardianLabel(int element)
        {
            switch (element)
            {
                case 0: return "<b>Griffin</b>\nWind";
                case 1: return "<b>River Mother</b>\nWater";
                case 2: return "<b>Stone Face</b>\nEarth";
                default: return "<b>Lion</b>\nFire";
            }
        }
    }
}
