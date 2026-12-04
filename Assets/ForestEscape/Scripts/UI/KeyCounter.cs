using UnityEngine;
using UnityEngine.UI;

namespace ForestEscape
{
    /// <summary>
    /// "Keys 1 / 3" badge at the top of the screen. The player needs three magic keys:
    /// one from Level 1 (the four guardians), one from Level 2 (the lake) and one from Level 3.
    /// </summary>
    public static class KeyCounter
    {
        public static Text Build(Transform parent)
        {
            var panel = UIKit.Panel(parent, "KeyCounter");
            panel.raycastTarget = false;
            panel.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(150, -24), new Vector2(236, 70));
            var icon = UIKit.Img(panel.transform, "Key", "icon_key", Color.white);
            icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(50, 50));
            var label = UIKit.Txt(panel.transform, "Label", "KEYS", UIRes.Title, 15, new Color(UIRes.Gold.r, UIRes.Gold.g, UIRes.Gold.b, 0.8f), TextAnchor.LowerLeft);
            label.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(80, 14), new Vector2(140, 22));
            var t = UIKit.Txt(panel.transform, "Count", "", UIRes.Title, 30, UIRes.GoldBright, TextAnchor.UpperLeft);
            t.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(80, -12), new Vector2(140, 36));
            t.Shadowed(new Color(0, 0, 0, 0.7f));
            return t;
        }

        public static void Set(Text t, int keys)
        {
            if (t == null) return;
            string s = $"{Mathf.Clamp(keys, 0, SaveSystem.TotalKeys)} / {SaveSystem.TotalKeys}";
            if (t.text != s) t.text = s;
        }
    }
}
