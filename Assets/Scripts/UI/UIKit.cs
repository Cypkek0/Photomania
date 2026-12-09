using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>Comic / pastel UI helpers: colors, font, sprites, and small builders for the pieces made at runtime (tiles, controls).</summary>
    public static class UIKit
    {
        public static readonly Color Ink = new Color32(34, 30, 44, 255);

        // Crayon colors used for players and tiles.
        public static readonly (string name, Color color)[] Crayons =
        {
            ("Cherry", new Color32(255, 128, 128, 255)),
            ("Tangerine", new Color32(255, 176, 102, 255)),
            ("Lemon", new Color32(255, 228, 110, 255)),
            ("Lime", new Color32(176, 230, 110, 255)),
            ("Mint", new Color32(120, 222, 180, 255)),
            ("Sky", new Color32(120, 196, 255, 255)),
            ("Periwinkle", new Color32(150, 160, 255, 255)),
            ("Grape", new Color32(190, 140, 240, 255)),
            ("Bubblegum", new Color32(255, 150, 210, 255)),
            ("Cocoa", new Color32(200, 150, 120, 255)),
        };

        public static readonly Color[] Pastels =
        {
            new Color32(255, 214, 214, 255), new Color32(255, 228, 196, 255), new Color32(255, 244, 189, 255),
            new Color32(220, 245, 196, 255), new Color32(196, 240, 222, 255), new Color32(200, 230, 255, 255),
            new Color32(215, 215, 255, 255), new Color32(234, 212, 255, 255), new Color32(255, 212, 236, 255),
            new Color32(236, 222, 208, 255),
        };

        public static Color Lighter(Color c, float t = 0.55f) => Color.Lerp(c, Color.white, t);
        public static Color Darker(Color c, float t = 0.3f) => Color.Lerp(c, Ink, t);

        /// <summary>Saturated crayon version of a pastel, for "this is set / selected" states.</summary>
        public static Color Vivid(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.05f) return new Color32(255, 200, 90, 255);
            return Color.HSVToRGB(h, Mathf.Max(s, 0.62f), Mathf.Min(1f, Mathf.Max(v, 0.95f)));
        }

        // ---------- fonts ----------
        /// <summary>The game font (Art/Fonts/KristenITC.ttf), set on GameApp in the scene. Only for UI built at runtime
        /// (filter tiles); everything in the scene and prefabs already has it assigned.</summary>
        public static Font Font => Game.GameApp.I.font;

        /// <summary>Symbol font for icons (Art/Fonts/SegoeUISymbol.ttf, bundled so ⚙ ✕ ☀ ... show on macOS too).</summary>
        public static Font IconFont => Game.GameApp.I.iconFont != null ? Game.GameApp.I.iconFont : Font;

        /// <summary>Label with the icon font, for a lone symbol.</summary>
        public static Text Icon(Transform parent, string symbol, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, string name = "Icon")
        {
            var t = Label(parent, symbol, size, color, align, name);
            t.font = IconFont;
            return t;
        }

        // ---------- animator shortcuts (clips + controllers live in Assets/Animations) ----------
        /// <summary>Restarts a state of the object's Animator (searches every layer).</summary>
        public static void PlayAnim(this Component c, string state)
        {
            var a = c.GetComponent<Animator>();
            if (a != null && a.isActiveAndEnabled) a.Play(state, -1, 0f);
        }

        /// <summary>Fires a trigger on the object's Animator (Pulse, Shake, Hide, Pass, Fail...).</summary>
        public static void Trigger(this Component c, string trigger)
        {
            var a = c.GetComponent<Animator>();
            if (a != null && a.isActiveAndEnabled) a.SetTrigger(trigger);
        }

        // ---------- sprites (PNG files in Resources/UI) ----------
        static Sprite rounded, roundedSmall, circle, solidCircle, pill, flat;

        public static Sprite Rounded => rounded != null ? rounded : (rounded = LoadSprite("Rounded"));
        public static Sprite RoundedSmall => roundedSmall != null ? roundedSmall : (roundedSmall = LoadSprite("RoundedSmall"));
        public static Sprite Circle => circle != null ? circle : (circle = LoadSprite("Circle"));
        public static Sprite SolidCircle => solidCircle != null ? solidCircle : (solidCircle = LoadSprite("SolidCircle"));
        public static Sprite Pill => pill != null ? pill : (pill = LoadSprite("Pill"));
        public static Sprite Flat => flat != null ? flat : (flat = LoadSprite("Flat"));

        static Sprite LoadSprite(string name)
        {
            var s = Resources.Load<Sprite>("UI/" + name);
            if (s == null) Debug.LogWarning("PhotoMania: missing sprite Resources/UI/" + name);
            return s;
        }

        public static Texture2D LoadTexture(string name) => Resources.Load<Texture2D>("UI/" + name);
        // ---------- layout helpers ----------
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Img(Transform parent, Sprite sprite, Color color, string name = "Image")
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Pastel panel with ink border and an offset comic shadow. Returns the panel transform.</summary>
        public static RectTransform Panel(Transform parent, Color color, string name = "Panel", Sprite sprite = null, float shadow = 7f)
        {
            sprite ??= Rounded;
            var root = Rect(name, parent);
            if (shadow > 0)
            {
                var sh = Img(root, sprite, new Color(0.08f, 0.05f, 0.12f, 0.45f), "Shadow");
                sh.rectTransform.Stretch(shadow, -shadow, shadow, -shadow);
            }
            var body = Img(root, sprite, color, "Body");
            body.rectTransform.Stretch();
            body.raycastTarget = true;
            return root;
        }

        public static Image Body(this RectTransform panel) => panel.Find("Body").GetComponent<Image>();

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, string name = "Label")
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontStyle = FontStyle.Bold;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            rt.Stretch();
            return t;
        }

        public static Button Button(Transform parent, string text, Color color, Action onClick, int fontSize = 44, string name = "Button")
        {
            var panel = Panel(parent, color, name, Pill, 6);
            var btn = panel.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = panel.Body();
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            panel.gameObject.AddComponent<Bouncy>();
            if (!string.IsNullOrEmpty(text)) Label(panel, text, fontSize, Ink);
            return btn;
        }

        /// <summary>Little round badge with a symbol, used as an icon on sliders, switches and buttons.</summary>
        public static RectTransform GlyphBadge(Transform parent, Core.Glyph glyph, float size)
        {
            var (sym, col) = GlyphLook(glyph);
            var b = Img(parent, Circle, col, "Glyph").rectTransform;
            b.sizeDelta = new Vector2(size, size);
            bool letter = sym.Length == 1 && char.IsLetter(sym[0]);   // R / G / B keep the game font
            var t = letter ? Label(b, sym, Mathf.RoundToInt(size * 0.55f), Ink) : Icon(b, sym, Mathf.RoundToInt(size * 0.55f), Ink);
            t.rectTransform.Stretch();
            return b;
        }

        public static (string, Color) GlyphLook(Core.Glyph g)
        {
            switch (g)
            {
                case Core.Glyph.Sun: return ("☀", new Color32(255, 226, 120, 255));
                case Core.Glyph.Contrast: return ("◐", new Color32(230, 230, 230, 255));
                case Core.Glyph.Rotate: return ("↻", new Color32(170, 220, 255, 255));
                case Core.Glyph.FlipH: return ("⇆", new Color32(200, 240, 180, 255));
                case Core.Glyph.FlipV: return ("⇅", new Color32(255, 210, 170, 255));
                case Core.Glyph.Red: return ("R", new Color32(255, 120, 120, 255));
                case Core.Glyph.Green: return ("G", new Color32(130, 220, 120, 255));
                case Core.Glyph.Blue: return ("B", new Color32(120, 170, 255, 255));
                case Core.Glyph.Warm: return ("♨", new Color32(255, 180, 110, 255));
                case Core.Glyph.Tint: return ("✿", new Color32(230, 150, 230, 255));
                case Core.Glyph.Dark: return ("●", new Color32(150, 150, 170, 255));
                case Core.Glyph.Bright: return ("○", new Color32(255, 255, 230, 255));
                case Core.Glyph.Drop: return ("◍", new Color32(190, 220, 255, 255));
                case Core.Glyph.Arrows: return ("↔", new Color32(220, 200, 255, 255));
                case Core.Glyph.ArrowsV: return ("↕", new Color32(255, 220, 160, 255));
                case Core.Glyph.Invert: return ("◑", new Color32(220, 220, 220, 255));
                case Core.Glyph.Keep: return ("▣", new Color32(200, 240, 220, 255));
                default: return ("•", Color.white);
            }
        }

    }

}
