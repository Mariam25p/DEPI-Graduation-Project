using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ForestEscape
{
    /// <summary>
    /// The red "Level Failed" card shown when the player loses all hearts.
    /// Shared by every level (Level 1, the forest trail and Mariam's lake level) so failing looks the same everywhere.
    /// Retry reloads only the level the player is in.
    /// </summary>
    public static class FailCard
    {
        public static readonly Color Red = new Color(1f, 0.36f, 0.3f);
        public static readonly Color RedSoft = new Color(1f, 0.78f, 0.72f);

        /// <summary>Builds the card (hidden) under <paramref name="parent"/> and returns its CanvasGroup.</summary>
        public static CanvasGroup Build(Transform parent, UnityAction retry, UnityAction mainMenu,
            string title = "Level Failed", string message = "You lost all your hearts.\nTry this level again!")
        {
            var root = UIKit.Rect("FailCard", parent).Stretch();
            var group = root.Group(0f, false);

            var dim = UIKit.Img(root, "Dim", "white", new Color(0.12f, 0.01f, 0.01f, 0.55f), true);
            dim.preserveAspect = false;
            dim.rectTransform.Stretch();
            var vig = UIKit.Img(root, "Vignette", "vignette", new Color(0.6f, 0.02f, 0.02f, 1f));
            vig.preserveAspect = false;
            vig.raycastTarget = false;
            vig.rectTransform.Stretch(-100, -100, -100, -100);

            var card = UIKit.Panel(root, "Card", "panel_fail");
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 560));

            var heart = UIKit.Img(card.transform, "BrokenHeart", "heart_empty", Color.white);
            heart.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -92), new Vector2(110, 110));

            var small = UIKit.Txt(card.transform, "Small", "FAIL", UIRes.Title, 24, RedSoft, TextAnchor.MiddleCenter);
            small.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -168), new Vector2(660, 32));
            var t = UIKit.Txt(card.transform, "Title", title, UIRes.Title, 62, Red, TextAnchor.MiddleCenter);
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -224), new Vector2(680, 76));
            t.Shadowed(new Color(0, 0, 0, 0.85f), 3f);
            var div = UIKit.Img(card.transform, "Div", "divider", Red);
            div.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -280), new Vector2(420, 24));
            var m = UIKit.Txt(card.transform, "Message", message, UIRes.Italic, 26, UIRes.Ivory, TextAnchor.MiddleCenter);
            m.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -340), new Vector2(660, 80));
            m.Shadowed(new Color(0, 0, 0, 0.8f));

            var buttons = UIKit.Rect("Buttons", card.transform);
            buttons.Place(new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(640, 64));
            var h = UIKit.HList(buttons, 20, null, TextAnchor.MiddleCenter);
            h.childControlWidth = false; h.childControlHeight = false;
            UIKit.Btn(buttons, "Retry", retry, 290, 62);
            UIKit.Btn(buttons, "Main Menu", mainMenu, 290, 62);

            root.gameObject.SetActive(false);
            return group;
        }
    }
}
