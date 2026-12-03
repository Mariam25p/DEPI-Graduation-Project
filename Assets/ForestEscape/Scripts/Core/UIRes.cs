using System.Collections.Generic;
using UnityEngine;

namespace ForestEscape
{
    /// <summary>Loads the game's sprites and fonts from Resources (Assets/ForestEscape/Resources).</summary>
    public static class UIRes
    {
        static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();

        /// <summary>9-slice borders in pixels (left, bottom, right, top) for panel sprites.</summary>
        public static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "panel_dark", new Vector4(48, 48, 48, 48) },
            { "panel_parchment", new Vector4(64, 64, 64, 64) },
            { "panel_fail", new Vector4(64, 64, 64, 64) },
            { "button", new Vector4(46, 46, 46, 46) },
            { "button_fill", new Vector4(46, 46, 46, 46) },
            { "button_rim", new Vector4(46, 46, 46, 46) },
            { "slot", new Vector4(30, 30, 30, 30) },
            { "bar_bg", new Vector4(15, 15, 15, 15) },
            { "bar_fill", new Vector4(12, 12, 12, 12) },
        };

        public static Sprite Sprite(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_sprites.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("UI/" + name);
            if (s == null)
            {
                // Fallback when the texture was not imported as a Sprite.
                var tex = Resources.Load<Texture2D>("UI/" + name);
                if (tex != null)
                {
                    Borders.TryGetValue(name, out var b);
                    s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, b);
                    s.name = name;
                }
            }
            _sprites[name] = s;
            return s;
        }

        public static Texture2D Texture(string name)
        {
            var s = Sprite(name);
            return s != null ? s.texture : Resources.Load<Texture2D>("UI/" + name);
        }

        public static Font Font(string name)
        {
            if (_fonts.TryGetValue(name, out var f) && f != null) return f;
            f = Resources.Load<Font>("Fonts/" + name);
            if (f == null) f = UnityEngine.Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _fonts[name] = f;
            return f;
        }

        // Same font family as Mariam's main menu (TextMesh Pro's LiberationSans).
        // The -Bold / -Italic copies are the same file; UIKit.Txt gives them a bold / italic style.
        public static Font Title => Font("LiberationSans-Bold");
        public static Font Body => Font("LiberationSans");
        public static Font Italic => Font("LiberationSans-Italic");

        // palette — matches Mariam's main menu (MainMenuBuilder.cs): dark wood panels, gold accents, cream text
        public static readonly Color Gold = new Color(0.95f, 0.78f, 0.42f);       // accent
        public static readonly Color GoldBright = new Color(1f, 0.85f, 0.52f);    // titles
        public static readonly Color Ivory = new Color(1f, 0.95f, 0.84f);         // cream
        public static readonly Color Ink = new Color(1f, 0.95f, 0.84f);           // text inside windows
        public static readonly Color InkSoft = new Color(0.84f, 0.74f, 0.58f);
        public static readonly Color Mystic = new Color(0.95f, 0.78f, 0.42f);
        public static readonly Color Warm = new Color(1f, 0.86f, 0.52f);
        public static readonly Color Glow = new Color(0.95f, 0.78f, 0.42f, 0.5f);
        public static readonly Color ButtonNormal = new Color(0.30f, 0.20f, 0.11f, 0.92f);
        public static readonly Color ButtonHover = new Color(0.47f, 0.32f, 0.16f, 1f);
        public static readonly Color ButtonPressed = new Color(0.21f, 0.13f, 0.06f, 1f);
        public static readonly Color Danger = new Color(1f, 0.42f, 0.36f);

        public static readonly Color[] ElementColors =
        {
            new Color(0.82f, 0.93f, 1f),   // wind
            new Color(0.30f, 0.64f, 1f),   // water
            new Color(0.38f, 0.86f, 0.42f),// earth
            new Color(1f, 0.55f, 0.20f),   // fire
        };
        public static readonly string[] ElementNames = { "Wind", "Water", "Earth", "Fire" };
        public static readonly string[] ElementRunes = { "rune_wind", "rune_water", "rune_earth", "rune_fire" };
    }
}
