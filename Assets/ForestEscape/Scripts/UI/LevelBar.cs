using UnityEngine;
using UnityEngine.UI;

namespace ForestEscape
{
    /// <summary>
    /// Progress strip at the top of the screen: three level boxes and the treasure at the end.
    ///  - finished level  : gold key + tick
    ///  - current level   : bright, with its number
    ///  - unlocked level  : its number
    ///  - locked level    : padlock
    /// The treasure opens when all three levels (and their keys) are done.
    /// </summary>
    public static class LevelBar
    {
        public const int Levels = 3;

        public class Refs
        {
            public Image[] boxes = new Image[Levels];
            public Image[] icons = new Image[Levels];
            public Text[] numbers = new Text[Levels];
            public Image treasureBox, treasure, treasureLock;
            public int lastCurrent = -1, lastReached = -1;
        }

        public static Refs Build(Transform parent)
        {
            var r = new Refs();
            var bar = UIKit.Rect("LevelBar", parent);
            const float box = 62f, gap = 10f;
            float width = (Levels + 1) * box + Levels * gap + 28f;
            bar.Place(new Vector2(0.5f, 1), new Vector2(-140, -24), new Vector2(width, 86));
            var bg = UIKit.Panel(bar, "Bg");
            bg.raycastTarget = false;
            bg.rectTransform.Stretch();
            for (int i = 0; i <= Levels; i++)
            {
                float x = 14f + i * (box + gap) + box * 0.5f - width * 0.5f;
                var b = UIKit.Img(bar, i < Levels ? "Level" + (i + 1) : "Treasure", "slot", Color.white);
                b.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(box, box));
                if (i < Levels)
                {
                    r.boxes[i] = b;
                    var n = UIKit.Txt(b.transform, "Num", (i + 1).ToString(), UIRes.Title, 30, UIRes.GoldBright, TextAnchor.MiddleCenter);
                    n.rectTransform.Stretch();
                    n.Shadowed(new Color(0, 0, 0, 0.7f));
                    r.numbers[i] = n;
                    var ic = UIKit.Img(b.transform, "Icon", "icon_lock", Color.white);
                    ic.rectTransform.Stretch(12, 12, 12, 12);
                    r.icons[i] = ic;
                }
                else
                {
                    r.treasureBox = b;
                    r.treasure = UIKit.Img(b.transform, "Chest", "icon_treasure", Color.white);
                    r.treasure.rectTransform.Stretch(4, 4, 4, 4);
                    r.treasureLock = UIKit.Img(b.transform, "Lock", "icon_lock", Color.white);
                    r.treasureLock.rectTransform.Place(new Vector2(1, 0), new Vector2(0.5f, 0.5f), new Vector2(-10, 10), new Vector2(26, 26));
                }
            }
            return r;
        }

        /// <param name="current">Level the player is in now (1..3).</param>
        public static void Set(Refs r, int current)
        {
            if (r == null) return;
            int reached = Mathf.Clamp(SaveSystem.LevelReached, 1, Levels + 1);
            float pulse = 0.85f + Mathf.Sin(Time.unscaledTime * 3f) * 0.15f;
            for (int i = 0; i < Levels; i++)
            {
                int lv = i + 1;
                bool done = lv < reached;
                bool isCurrent = lv == current && !done;
                bool unlocked = lv <= reached;
                r.boxes[i].color = isCurrent ? new Color(1f, 0.92f, 0.7f, pulse) : unlocked ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.85f);
                r.numbers[i].gameObject.SetActive(!done && unlocked);
                r.numbers[i].color = isCurrent ? UIRes.GoldBright : UIRes.Ivory;
                r.icons[i].gameObject.SetActive(done || !unlocked);
                if (done) { r.icons[i].sprite = UIRes.Sprite("icon_check"); r.icons[i].color = Color.white; }
                else if (!unlocked) { r.icons[i].sprite = UIRes.Sprite("icon_lock"); r.icons[i].color = new Color(1f, 1f, 1f, 0.9f); }
            }
            bool open = reached > Levels && SaveSystem.KeyCount >= SaveSystem.TotalKeys;
            r.treasure.color = open ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.9f);
            r.treasureLock.gameObject.SetActive(!open);
        }
    }
}
