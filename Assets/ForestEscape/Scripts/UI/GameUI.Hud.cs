using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ForestEscape
{
    public partial class GameUI
    {
        public const string RiddleTitle = "The Four Guardians";
        public const string RiddleText =
            "<color=#f2c76b><b>I.</b></color>  First, wake the <b>winged one</b> of sky and stone,\n" +
            "who rides the <b>breath</b> no eye has known.\n\n" +
            "<color=#f2c76b><b>II.</b></color>  Then call the <b>mother of the river</b> deep,\n" +
            "who drinks the <b>rain</b> the dark clouds weep.\n\n" +
            "<color=#f2c76b><b>III.</b></color>  Third, greet the <b>face of stone</b> the earth has grown,\n" +
            "where ancient <b>roots</b> embrace the stone.\n\n" +
            "<color=#f2c76b><b>IV.</b></color>  Last, rouse the <b>king with a mane of flame</b>,\n" +
            "whose <b>fire</b> keeps the endless night tame.";
        public static readonly string[] Verses =
        {
            "First, wake the <b>winged one</b> of sky and stone,\nwho rides the <b>breath</b> no eye has known.",
            "Then call the <b>mother of the river</b> deep,\nwho drinks the <b>rain</b> the dark clouds weep.",
            "Third, greet the <b>face of stone</b> the earth has grown,\nwhere ancient <b>roots</b> embrace the stone.",
            "Last, rouse the <b>king with a mane of flame</b>,\nwhose <b>fire</b> keeps the endless night tame.",
        };
        public static readonly string[] Numerals = { "I", "II", "III", "IV" };

        /// <summary>Picture of the guardian statue (rendered by the editor), falling back to its element rune.</summary>
        public static Sprite StatueSprite(int element)
        {
            var s = UIRes.Sprite("statue_" + element);
            return s != null ? s : UIRes.Sprite(UIRes.ElementRunes[element]);
        }

        /// <summary>One riddle line: numeral, statue picture with its element badge, and the verse.</summary>
        public static void VerseRow(Transform parent, int i, float height, float icon, int fontSize, float width)
        {
            var row = UIKit.Rect("Verse" + i, parent);
            row.Layout(width, height);
            var num = UIKit.Txt(row, "Num", Numerals[i], UIRes.Title, Mathf.RoundToInt(fontSize * 1.2f), UIRes.Gold, TextAnchor.MiddleCenter);
            num.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(44, height));
            num.Shadowed(new Color(0, 0, 0, 0.7f));
            var frame = UIKit.Img(row, "Frame", "slot", Color.white);
            frame.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(48, 0), new Vector2(icon, icon));
            bool hasPic = UIRes.Sprite("statue_" + i) != null;
            var pic = UIKit.Img(frame.transform, "Statue", null, hasPic ? Color.white : UIRes.ElementColors[i]);
            pic.sprite = StatueSprite(i);
            pic.preserveAspect = true;
            pic.rectTransform.Stretch(4, 4, 4, 4);
            var badgeBg = UIKit.Img(frame.transform, "Badge", "rune_frame", Color.white);
            float bs = icon * 0.38f;
            badgeBg.rectTransform.Place(new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-4, 4), new Vector2(bs, bs));
            var badge = UIKit.Img(badgeBg.transform, "Rune", UIRes.ElementRunes[i], UIRes.ElementColors[i]);
            badge.rectTransform.Stretch(bs * 0.18f, bs * 0.18f, bs * 0.18f, bs * 0.18f);
            var t = UIKit.Txt(row, "Text", Verses[i], UIRes.Italic, fontSize, UIRes.Ink, TextAnchor.MiddleLeft);
            t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(48 + icon + 16, 0), new Vector2(width - 48 - icon - 16, height));
            t.Shadowed(new Color(0, 0, 0, 0.6f), 1.2f);
        }

        public const string RiddleHowTo =
            "Each verse speaks of one guardian.\nAwaken them in the order of the verses: I, then II, then III, then IV.";
        public const string RiddleFooter = "Only those who understand nature shall pass.";

        // hearts
        readonly List<Image> _hearts = new List<Image>();
        // quest card
        Text _questTitle, _questObjective, _questHint;
        RectTransform _suppliesRow;
        readonly Dictionary<string, Image> _supplyIcons = new Dictionary<string, Image>();
        readonly Dictionary<string, Image> _supplyChecks = new Dictionary<string, Image>();
        // compass medallion (bottom-left): dial = compass item, needle/ring/distance = map item
        CanvasGroup _compassGroup, _navGroup;
        RectTransform _dial, _needleRoot;
        readonly List<Text> _dialLetters = new List<Text>();
        Image _navRing;
        Text _navDist, _navName;
        bool _compassOn = true;
        // keys collected in the whole game (top centre)
        Text _keyCounter;
        LevelBar.Refs _levelBar;
        // markers
        Image _screenMarker;
        Text _screenMarkerDist;
        // buttons
        Button _mapBtn;
        // crosshair & prompt
        Image _crosshair;
        CanvasGroup _promptGroup;
        Text _promptVerb, _promptName;
        bool _promptVisible;
        // puzzle
        CanvasGroup _puzzleGroup, _riddleSideGroup, _puzzleMsgGroup, _solvedGroup;
        Text _puzzleProgress, _puzzleMsg;
        readonly Image[] _puzzleRunes = new Image[4];
        readonly Image[] _orderSlots = new Image[4];
        bool _riddleKnown, _riddleSideOn = true, _puzzlePhase;
        Coroutine _puzzleMsgCo;

        static readonly int[] RuneDisplayOrder = { 3, 2, 0, 1 }; // shuffled so the HUD never spoils the answer

        void BuildHud()
        {
            // ---------------- top-left: hearts + quest card
            var tl = UIKit.Rect("TopLeft", _hudLayer);
            tl.Place(new Vector2(0, 1), new Vector2(36, -30), new Vector2(520, 600));
            UIKit.VList(tl, 12);

            var hearts = UIKit.Rect("Hearts", tl);
            UIKit.HList(hearts, 6);
            hearts.Layout(-1, 54);
            for (int i = 0; i < 3; i++)
            {
                var h = UIKit.Img(hearts, "Heart" + i, "heart_full", Color.white);
                h.Layout(54, 54);
                _hearts.Add(h);
            }

            var card = UIKit.Panel(tl, "QuestCard");
            card.raycastTarget = false;
            UIKit.VList(card.transform, 4, new RectOffset(26, 26, 20, 22), TextAnchor.UpperLeft, false);
            var small = UIKit.Txt(card.transform, "Label", "CURRENT QUEST", UIRes.Title, 16, new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.75f));
            small.Layout(-1, 22);
            _questTitle = UIKit.Txt(card.transform, "Title", "", UIRes.Title, 30, UIRes.GoldBright);
            _questTitle.Shadowed(new Color(0, 0, 0, 0.6f));
            var div = UIKit.Img(card.transform, "Divider", "divider", Color.white);
            div.preserveAspect = false;
            div.Layout(360, 18);
            _questObjective = UIKit.Txt(card.transform, "Objective", "", UIRes.Body, 23, UIRes.Ivory);
            _questHint = UIKit.Txt(card.transform, "Hint", "J  Journal", UIRes.Italic, 17, new Color(1, 1, 1, 0.55f));

            _suppliesRow = UIKit.Rect("Supplies", tl);
            UIKit.HList(_suppliesRow, 8);
            _suppliesRow.Layout(-1, 70);
            foreach (var item in ItemDB.All)
            {
                if (!item.supply) continue;
                var slot = UIKit.Img(_suppliesRow, "Slot_" + item.id, "slot", Color.white);
                slot.Layout(68, 68);
                var ic = UIKit.Img(slot.transform, "Icon", item.icon, new Color(0.35f, 0.35f, 0.35f, 0.75f));
                ic.rectTransform.Stretch(9, 9, 9, 9);
                var chk = UIKit.Img(slot.transform, "Check", "icon_check", Color.white);
                chk.rectTransform.Place(new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-8, 8), new Vector2(32, 32));
                chk.gameObject.SetActive(false);
                _supplyIcons[item.id] = ic;
                _supplyChecks[item.id] = chk;
            }
            _suppliesRow.gameObject.SetActive(false);

            // ---------------- bottom-left: round glass compass with distance ring
            var med = UIKit.Rect("CompassMedallion", _hudLayer);
            med.Place(new Vector2(0, 0), new Vector2(36, 34), new Vector2(210, 250));
            var dialHolder = UIKit.Rect("DialHolder", med);
            dialHolder.Place(new Vector2(0.5f, 1), Vector2.zero, new Vector2(200, 200));
            _compassGroup = dialHolder.Group(0f, false);
            var dial = UIKit.Img(dialHolder, "Dial", "compass_dial", Color.white);
            dial.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(196, 196));
            _dial = dial.rectTransform;
            string[] nesw = { "N", "E", "S", "W" };
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                var t = UIKit.Txt(_dial, nesw[i], nesw[i], UIRes.Title, i == 0 ? 26 : 20, i == 0 ? UIRes.Warm : UIRes.Ivory, TextAnchor.MiddleCenter);
                t.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 66f, new Vector2(40, 40));
                t.Shadowed(new Color(0, 0, 0, 0.8f));
                _dialLetters.Add(t);
            }

            var navHolder = UIKit.Rect("NavHolder", med);
            navHolder.Place(new Vector2(0.5f, 1), Vector2.zero, new Vector2(200, 250));
            _navGroup = navHolder.Group(0f, false);
            var track = UIKit.Img(navHolder, "RingTrack", "ring", new Color(0.95f, 0.78f, 0.42f, 0.18f));
            track.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(214, 214));
            _navRing = UIKit.Img(navHolder, "Ring", "ring", new Color(0.95f, 0.78f, 0.42f, 0.95f));
            _navRing.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(214, 214));
            _navRing.type = Image.Type.Filled;
            _navRing.fillMethod = Image.FillMethod.Radial360;
            _navRing.fillOrigin = (int)Image.Origin360.Top;
            _navRing.fillClockwise = true;
            _navRing.fillAmount = 0f;
            _navRing.preserveAspect = true;
            _needleRoot = UIKit.Rect("NeedleRoot", navHolder);
            _needleRoot.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(10, 10));
            var needle = UIKit.Img(_needleRoot, "Needle", "needle", Color.white);
            needle.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(34, 34));
            _navDist = UIKit.Txt(navHolder, "Distance", "", UIRes.Title, 28, UIRes.GoldBright, TextAnchor.MiddleCenter);
            _navDist.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -104), new Vector2(150, 40));
            _navDist.Shadowed(new Color(0, 0, 0, 0.9f), 2f);
            _navName = UIKit.Txt(navHolder, "Target", "", UIRes.Italic, 21, UIRes.Ivory, TextAnchor.MiddleCenter);
            _navName.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(320, 34));
            _navName.horizontalOverflow = HorizontalWrapMode.Overflow;
            _navName.Shadowed(new Color(0, 0, 0, 0.9f), 2f);

            // ---------------- top-right buttons
            var tr = UIKit.Rect("TopRight", _hudLayer);
            tr.Place(new Vector2(1, 1), new Vector2(-30, -26), new Vector2(300, 96));
            UIKit.HList(tr, 14, null, TextAnchor.UpperRight);
            _mapBtn = HudButton(tr, "icon_map", "M", () => ToggleWindow(Win.Map));
            _mapBtn.transform.parent.gameObject.SetActive(false);
            HudButton(tr, "icon_inventory", "I", () => ToggleWindow(Win.Inventory));
            HudButton(tr, "icon_pause", "Esc", () => GameManager.I?.Pause());

            // ---------------- top-centre: magic keys collected (x / 3)
            _keyCounter = KeyCounter.Build(_hudLayer);
            _levelBar = LevelBar.Build(_hudLayer);

            // ---------------- screen-space quest marker
            _screenMarker = UIKit.Img(_hudLayer, "QuestMarker", "marker", Color.white);
            _screenMarker.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            _screenMarkerDist = UIKit.Txt(_screenMarker.transform, "Dist", "", UIRes.Title, 18, UIRes.Ivory, TextAnchor.UpperCenter);
            _screenMarkerDist.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(120, 26));
            _screenMarkerDist.Shadowed(new Color(0, 0, 0, 0.9f));
            _screenMarker.gameObject.SetActive(false);

            // ---------------- crosshair + interaction prompt
            _crosshair = UIKit.Img(_hudLayer, "Crosshair", "glow", new Color(1, 1, 1, 0.7f));
            _crosshair.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 14));

            var prompt = UIKit.Panel(_hudLayer, "Prompt");
            prompt.raycastTarget = false;
            prompt.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(10, 74));
            var ph = UIKit.HList(prompt.transform, 14, new RectOffset(16, 28, 10, 10), TextAnchor.MiddleCenter);
            var pfit = prompt.gameObject.AddComponent<ContentSizeFitter>();
            pfit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var key = UIKit.Img(prompt.transform, "Key", "slot", Color.white);
            key.Layout(52, 52);
            var keyT = UIKit.Txt(key.transform, "E", "E", UIRes.Title, 28, UIRes.GoldBright, TextAnchor.MiddleCenter);
            keyT.rectTransform.Stretch();
            _promptVerb = UIKit.Txt(prompt.transform, "Verb", "", UIRes.Body, 26, UIRes.Ivory);
            _promptVerb.horizontalOverflow = HorizontalWrapMode.Overflow;
            _promptName = UIKit.Txt(prompt.transform, "Name", "", UIRes.Title, 26, UIRes.GoldBright);
            _promptName.horizontalOverflow = HorizontalWrapMode.Overflow;
            _promptGroup = prompt.Group(0f, false);

            // ---------------- puzzle tracker (right)
            var pz = UIKit.Panel(_hudLayer, "PuzzleTracker");
            pz.raycastTarget = false;
            pz.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(-30, -20), new Vector2(330, 380));
            _puzzleGroup = pz.Group(0f, false);
            var pzt = UIKit.Txt(pz.transform, "Title", RiddleTitle, UIRes.Title, 26, UIRes.GoldBright, TextAnchor.MiddleCenter);
            pzt.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -22), new Vector2(300, 36));
            var pzd = UIKit.Img(pz.transform, "Div", "divider", Color.white);
            pzd.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(260, 18));
            var l1 = UIKit.Txt(pz.transform, "ElemLabel", "Guardians", UIRes.Italic, 18, new Color(1, 1, 1, 0.65f), TextAnchor.MiddleCenter);
            l1.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -88), new Vector2(300, 24));
            for (int i = 0; i < 4; i++)
            {
                int el = RuneDisplayOrder[i];
                var fr = UIKit.Img(pz.transform, "Rune" + i, "rune_frame", Color.white);
                fr.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(-108 + i * 72, -142), new Vector2(62, 62));
                var sym = UIKit.Img(fr.transform, "Sym", null, new Color(0.55f, 0.55f, 0.55f, 0.7f));
                sym.sprite = StatueSprite(el); sym.preserveAspect = true;
                sym.rectTransform.Stretch(6, 6, 6, 6);
                _puzzleRunes[el] = sym;
            }
            var l2 = UIKit.Txt(pz.transform, "OrderLabel", "Awakening order", UIRes.Italic, 18, new Color(1, 1, 1, 0.65f), TextAnchor.MiddleCenter);
            l2.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -196), new Vector2(300, 24));
            for (int i = 0; i < 4; i++)
            {
                var slot = UIKit.Img(pz.transform, "Order" + i, "slot", Color.white);
                slot.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(-108 + i * 72, -250), new Vector2(60, 60));
                var num = UIKit.Txt(slot.transform, "Num", (i + 1).ToString(), UIRes.Title, 22, new Color(1, 1, 1, 0.35f), TextAnchor.MiddleCenter);
                num.rectTransform.Stretch();
                var sym = UIKit.Img(slot.transform, "Sym", "rune_wind", Color.white);
                sym.rectTransform.Stretch(10, 10, 10, 10);
                sym.gameObject.SetActive(false);
                _orderSlots[i] = sym;
            }
            _puzzleProgress = UIKit.Txt(pz.transform, "Progress", "Puzzle Progress  0/4", UIRes.Title, 22, UIRes.Ivory, TextAnchor.MiddleCenter);
            _puzzleProgress.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(300, 30));
            var hint = UIKit.Txt(pz.transform, "Hint", "R  Inscription", UIRes.Italic, 17, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleCenter);
            hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(300, 24));

            // ---------------- riddle side scroll (left)
            var side = UIKit.Panel(_hudLayer, "RiddleSide", "panel_parchment");
            side.raycastTarget = false;
            side.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(26, -6), new Vector2(480, 540));
            _riddleSideGroup = side.Group(0f, false);
            var st = UIKit.Txt(side.transform, "Title", RiddleTitle, UIRes.Title, 28, UIRes.Ink, TextAnchor.MiddleCenter);
            st.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -36), new Vector2(380, 40));
            var sd = UIKit.Img(side.transform, "Div", "divider", UIRes.InkSoft);
            sd.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -76), new Vector2(280, 18));
            var rows = UIKit.Rect("Verses", side.transform);
            rows.Place(new Vector2(0.5f, 1), new Vector2(0, -96), new Vector2(430, 360));
            UIKit.VList(rows, 4);
            for (int i = 0; i < 4; i++) VerseRow(rows, i, 86f, 78f, 16, 430f);
            var sf = UIKit.Txt(side.transform, "Footer", "<color=#ffd98a>" + RiddleHowTo + "</color>\n<size=15>R  hide / show</size>", UIRes.Body, 17, UIRes.InkSoft, TextAnchor.MiddleCenter);
            sf.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(410, 74));

            // ---------------- puzzle message + solved banner (center)
            var msg = UIKit.Rect("PuzzleMessage", _hudLayer);
            msg.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(1100, 60));
            _puzzleMsgGroup = msg.Group(0f, false);
            _puzzleMsg = UIKit.Txt(msg, "Text", "", UIRes.Title, 32, UIRes.GoldBright, TextAnchor.MiddleCenter);
            _puzzleMsg.rectTransform.Stretch();
            _puzzleMsg.Shadowed(new Color(0, 0, 0, 0.9f), 2.5f);

            var banner = UIKit.Rect("SolvedBanner", _hudLayer);
            banner.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1200, 260));
            _solvedGroup = banner.Group(0f, false);
            var glow = UIKit.Img(banner, "Glow", "glow", new Color(0.95f, 0.72f, 0.35f, 0.4f));
            glow.preserveAspect = false;
            glow.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 300));
            var bt = UIKit.Txt(banner, "Title", "PUZZLE SOLVED", UIRes.Title, 78, UIRes.GoldBright, TextAnchor.MiddleCenter);
            bt.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1200, 100));
            bt.Shadowed(new Color(0.12f, 0.07f, 0.02f, 0.9f), 3f);
            bt.Outlined(new Color(0.95f, 0.78f, 0.42f, 0.45f), 2f);
            var bs = UIKit.Txt(banner, "Sub", "The four guardians are awake. Something rises from the crystal...", UIRes.Italic, 28, UIRes.Ivory, TextAnchor.MiddleCenter);
            bs.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -50), new Vector2(1200, 40));
            bs.Shadowed(new Color(0, 0, 0, 0.9f));
        }

        Button HudButton(Transform parent, string icon, string key, UnityEngine.Events.UnityAction onClick)
        {
            var holder = UIKit.Rect("Hud_" + icon, parent);
            holder.Layout(68, 96);
            var b = UIKit.IconBtn(holder, icon, onClick, 68);
            b.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1), Vector2.zero, new Vector2(68, 68));
            var t = UIKit.Txt(holder, "Key", key, UIRes.Title, 17, UIRes.Ivory, TextAnchor.MiddleCenter);
            t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(68, 22));
            t.Shadowed(new Color(0, 0, 0, 0.9f));
            return b;
        }

        // ------------------------------------------------------------------ events
        void HookGameplayEvents()
        {
            var inv = Inventory.I;
            if (inv != null) inv.OnItemAdded += OnItemAdded;
            var q = QuestManager.I;
            if (q != null)
            {
                q.OnQuestChanged += _ => RefreshQuestCard();
                q.OnObjectivesUpdated += RefreshQuestCard;
                q.OnObjectiveDone += o =>
                {
                    if (o.id == "riddle_read") { _riddleKnown = true; }
                    if (o.id == "plaza_reached") { _puzzlePhase = true; StartCoroutine(AutoOpenRiddle()); }
                };
            }
            var player = GameManager.I != null ? GameManager.I.player : null;
            if (player != null && player.TryGetComponent<Health>(out var hp))
                hp.OnChanged += (cur, max) => RefreshHearts(cur, max);
            var pz = GuardianPuzzle.I;
            if (pz != null)
            {
                pz.OnProgress += OnPuzzleProgress;
                pz.OnSolved += () => { _puzzlePhase = false; };
            }
            RefreshQuestCard();
            // items carried over from the previous chapter
            if (Has("map")) { _mapBtn.transform.parent.gameObject.SetActive(true); _mapBtn.gameObject.SetActive(true); StartCoroutine(UIKit.FadeGroup(_navGroup, 1f, 0.6f)); }
            if (Has("compass") && _compassOn) StartCoroutine(UIKit.FadeGroup(_compassGroup, 1f, 0.6f));
        }

        IEnumerator AutoOpenRiddle()
        {
            yield return new WaitForSecondsRealtime(2.2f);
            while (GameManager.I != null && GameManager.I.State != GameState.Playing) yield return null;
            if (_riddleKnown) yield break;
            OpenRiddle();
            QuestManager.I?.Notify("riddle_read");
        }

        void RefreshHearts(int cur, int max)
        {
            for (int i = 0; i < _hearts.Count; i++)
            {
                _hearts[i].gameObject.SetActive(i < max);
                _hearts[i].sprite = UIRes.Sprite(i < cur ? "heart_full" : "heart_empty");
            }
        }

        void OnItemAdded(ItemData item)
        {
            Toast("Item Collected", item.name, item.icon);
            if (_supplyIcons.TryGetValue(item.id, out var ic))
            {
                ic.color = Color.white;
                StartCoroutine(Pop(_supplyChecks[item.id]));
            }
            if (item.id == "map")
            {
                _mapBtn.transform.parent.gameObject.SetActive(true);
                _mapBtn.gameObject.SetActive(true);
                StartCoroutine(UIKit.FadeGroup(_navGroup, 1f, 0.6f));
            }
            if (item.id == "compass" && _compassOn) StartCoroutine(UIKit.FadeGroup(_compassGroup, 1f, 0.6f));
            if (_invOpen) RefreshInventory();
        }

        IEnumerator Pop(Image img)
        {
            img.gameObject.SetActive(true);
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                float k = t / 0.35f;
                img.rectTransform.localScale = Vector3.one * (k < 0.6f ? Mathf.Lerp(0f, 1.35f, k / 0.6f) : Mathf.Lerp(1.35f, 1f, (k - 0.6f) / 0.4f));
                yield return null;
            }
            img.rectTransform.localScale = Vector3.one;
        }

        void RefreshQuestCard()
        {
            var q = QuestManager.I;
            var cur = q != null ? q.Current : null;
            if (cur == null)
            {
                _questTitle.text = q != null && q.Completed.Count > 0 ? "Chapter Complete" : "";
                _questObjective.text = "";
                _suppliesRow.gameObject.SetActive(false);
                return;
            }
            _questTitle.text = cur.title;
            var o = q.CurrentObjective;
            if (cur.title == "Gather Supplies")
            {
                int have = Inventory.I != null ? Inventory.I.SuppliesCollected : 0;
                _questObjective.text = $"◆  Gather supplies from the camp  <color=#f2c76b>({have}/{ItemDB.SupplyCount})</color>";
                _suppliesRow.gameObject.SetActive(true);
            }
            else
            {
                _questObjective.text = o != null ? $"◆  {o.text}<color=#f2c76b>{o.ProgressText}</color>" : "";
                _suppliesRow.gameObject.SetActive(false);
            }
            if (_journalOpen) RefreshJournal();
        }

        void OnPuzzleProgress(int count, int element)
        {
            var pz = GuardianPuzzle.I;
            for (int i = 0; i < 4; i++)
            {
                bool awake = false;
                if (pz != null) foreach (var s in pz.Activated) if (s.element == i) awake = true;
                _puzzleRunes[i].color = awake ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.7f);
            }
            for (int i = 0; i < 4; i++)
            {
                bool filled = pz != null && i < pz.Activated.Count;
                _orderSlots[i].gameObject.SetActive(filled);
                if (filled)
                {
                    int el = pz.Activated[i].element;
                    _orderSlots[i].sprite = StatueSprite(el);
                    _orderSlots[i].preserveAspect = true;
                    _orderSlots[i].color = Color.white;
                }
            }
            _puzzleProgress.text = $"Puzzle Progress  {count}/4";
        }

        // ------------------------------------------------------------------ prompt
        public void ShowPrompt(string verb, string name)
        {
            _promptVerb.text = verb;
            _promptName.text = name;
            if (!_promptVisible) { _promptVisible = true; _promptGroup.alpha = 1f; }
        }

        public void HidePrompt()
        {
            if (!_promptVisible) return;
            _promptVisible = false;
            if (_promptGroup) _promptGroup.alpha = 0f;
        }

        // ------------------------------------------------------------------ puzzle feedback
        public void PuzzleMessage(string text, bool wrong, bool soft = false)
        {
            _puzzleMsg.text = text;
            _puzzleMsg.color = wrong ? UIRes.Danger : (soft ? UIRes.Ivory : UIRes.GoldBright);
            if (_puzzleMsgCo != null) StopCoroutine(_puzzleMsgCo);
            _puzzleMsgCo = StartCoroutine(MsgRoutine());
        }

        IEnumerator MsgRoutine()
        {
            yield return UIKit.FadeGroup(_puzzleMsgGroup, 1f, 0.2f);
            yield return new WaitForSecondsRealtime(2.2f);
            yield return UIKit.FadeGroup(_puzzleMsgGroup, 0f, 0.6f);
        }

        public void PuzzleSolvedBanner() { StartCoroutine(SolvedRoutine()); }

        IEnumerator SolvedRoutine()
        {
            _solvedGroup.transform.localScale = Vector3.one * 0.8f;
            float t = 0f;
            StartCoroutine(UIKit.FadeGroup(_solvedGroup, 1f, 0.4f));
            while (t < 0.5f) { t += Time.unscaledDeltaTime; _solvedGroup.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, t / 0.5f); yield return null; }
            yield return new WaitForSecondsRealtime(3f);
            yield return UIKit.FadeGroup(_solvedGroup, 0f, 1f);
        }

        public void ToggleCompass()
        {
            _compassOn = !_compassOn;
            StartCoroutine(UIKit.FadeGroup(_compassGroup, _compassOn && Has("compass") ? 1f : 0f, 0.3f));
        }

        void ToggleRiddleSide() { _riddleSideOn = !_riddleSideOn; }

        // ------------------------------------------------------------------ per-frame HUD
        void UpdateHud()
        {
            var gm = GameManager.I;
            var player = gm.player;
            if (player == null) return;
            var q = QuestManager.I;
            Transform target = q != null ? q.CurrentTarget : null;
            float yaw = player.transform.eulerAngles.y;
            bool playing = gm.State == GameState.Playing;

            // compass dial: N always points to world north
            if (_compassGroup.alpha > 0.01f)
            {
                _dial.localEulerAngles = new Vector3(0, 0, yaw);
                foreach (var t in _dialLetters) t.rectTransform.localEulerAngles = new Vector3(0, 0, -yaw);
            }

            // distance ring + needle toward the current destination
            if (_navGroup.alpha > 0.01f)
            {
                if (target != null)
                {
                    Vector3 dir = target.position - player.transform.position;
                    float dist = new Vector2(dir.x, dir.z).magnitude;
                    float bearing = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    _needleRoot.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(_needleRoot.localEulerAngles.z, yaw - bearing, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime)));
                    float start = Mathf.Max(1f, q.TargetStartDistance);
                    float prog = Mathf.Clamp01(1f - dist / start);
                    _navRing.fillAmount = Mathf.Lerp(_navRing.fillAmount, prog, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
                    _navDist.text = dist < 6f ? "<size=20>here</size>" : $"{dist:0}<size=17> m</size>";
                    _navName.text = q.CurrentTargetName;
                    _needleRoot.gameObject.SetActive(dist >= 6f);
                }
                else
                {
                    _navDist.text = ""; _navName.text = "";
                    _needleRoot.gameObject.SetActive(false);
                }
            }

            // screen marker over the current destination
            bool showMarker = playing && target != null && Has("map");
            if (showMarker)
            {
                var cam = Camera.main;
                Vector3 wp = target.position + Vector3.up * 2.4f;
                float dist = Vector3.Distance(player.transform.position, target.position);
                if (cam == null || dist < 7f) showMarker = false;
                else
                {
                    Vector3 sp = cam.WorldToScreenPoint(wp);
                    if (sp.z < 0f) showMarker = false;
                    else
                    {
                        sp.x = Mathf.Clamp(sp.x, 60f, Screen.width - 60f);
                        sp.y = Mathf.Clamp(sp.y, 60f, Screen.height - 60f);
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(_hudLayer, sp, null, out var local);
                        _screenMarker.rectTransform.anchoredPosition = local;
                        _screenMarkerDist.text = $"{dist:0} m";
                        float s = 1f + Mathf.Sin(Time.unscaledTime * 3f) * 0.06f;
                        _screenMarker.rectTransform.localScale = Vector3.one * s;
                    }
                }
            }
            if (_screenMarker.gameObject.activeSelf != showMarker) _screenMarker.gameObject.SetActive(showMarker);

            // keys: saved keys + the Level 1 key while it is still only in the backpack
            int keys = SaveSystem.KeyCount + (Has("key") && !SaveSystem.HasKey(1) ? 1 : 0);
            KeyCounter.Set(_keyCounter, keys);
            LevelBar.Set(_levelBar, QuestManager.I != null ? Mathf.Clamp(QuestManager.I.chapter, 1, LevelBar.Levels) : 1);

            // crosshair
            float cs = _promptVisible ? 22f : 12f;
            _crosshair.rectTransform.sizeDelta = Vector2.Lerp(_crosshair.rectTransform.sizeDelta, new Vector2(cs, cs), 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            _crosshair.color = _promptVisible ? new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.95f) : new Color(1, 1, 1, 0.6f);

            // puzzle panels
            bool solved = GuardianPuzzle.I != null && GuardianPuzzle.I.Solved;
            float pzTarget = _puzzlePhase && !solved ? 1f : 0f;
            _puzzleGroup.alpha = Mathf.MoveTowards(_puzzleGroup.alpha, pzTarget, Time.unscaledDeltaTime * 2f);
            float sideTarget = _riddleKnown && _riddleSideOn && !solved && playing ? 1f : 0f;
            _riddleSideGroup.alpha = Mathf.MoveTowards(_riddleSideGroup.alpha, sideTarget, Time.unscaledDeltaTime * 2.5f);
        }
    }
}
