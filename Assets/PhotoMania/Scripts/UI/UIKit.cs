using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>Comic / pastel UI building blocks, all generated in code.</summary>
    public static class UIKit
    {
        public static readonly Color Ink = new Color32(34, 30, 44, 255);
        public static readonly Color Paper = new Color32(255, 250, 240, 255);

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

        public static Color RandomPastel(System.Random r = null)
        {
            int i = r != null ? r.Next(Pastels.Length) : UnityEngine.Random.Range(0, Pastels.Length);
            return Pastels[i];
        }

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
        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    // Arial Rounded MT Bold from the OS; symbols it lacks fall back to Segoe UI Symbol.
                    try { font = Font.CreateDynamicFontFromOSFont(new[] { "Kristen ITC", "Arial Rounded MT Bold", "Segoe UI Symbol", "Arial" }, 48); }
                    catch { font = null; }
                    if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return font;
            }
        }

        // ---------- sprites ----------
        static Sprite rounded, roundedSmall, circle, solidCircle, pill, flat;

        public static Sprite Rounded => rounded ??= MakeRounded(128, 30, 5, true);
        public static Sprite RoundedSmall => roundedSmall ??= MakeRounded(64, 14, 4, true);
        public static Sprite Circle => circle ??= MakeRounded(128, 64, 6, true);
        public static Sprite SolidCircle => solidCircle ??= MakeRounded(64, 32, 0, false);
        public static Sprite Pill => pill ??= MakeRounded(96, 48, 5, true);
        public static Sprite Flat => flat ??= MakeRounded(16, 0, 0, false);

        /// <summary>White crayon-grain fill with an ink outline; Image.color tints the fill only.</summary>
        static Sprite MakeRounded(int size, int radius, int border, bool grain)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            var rnd = new System.Random(size * 31 + radius);
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px0 = x + 0.5f - half, py0 = y + 0.5f - half;
                    float qx = Mathf.Abs(px0) - (half - radius), qy = Mathf.Abs(py0) - (half - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    // outside: <0 inside shape, distance to edge
                    float a = Mathf.Clamp01(0.5f - outside);
                    float inkT = border > 0 ? Mathf.Clamp01(outside + border + 0.5f) : 0f;
                    float g = 1f;
                    if (grain)
                    {
                        // soft vertical gradient (lighter top) + a darker inner rim along the bottom for a puffy cartoon look
                        float vy = (float)y / (size - 1);
                        g = Mathf.Lerp(0.92f, 1f, Mathf.SmoothStep(0f, 1f, vy));
                        float inside = -outside - border;                 // distance from the ink line inwards
                        float bottomness = Mathf.Clamp01(-py0 / half * 1.4f - 0.2f);
                        float rim = 1f - Mathf.Clamp01(inside / 6f);
                        g -= rim * bottomness * 0.12f;
                    }
                    Color fill = new Color(g, g, g, 1f);
                    Color c = Color.Lerp(fill, Ink, inkT);
                    c.a = a;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float b = Mathf.Max(radius, border) + 2;
            if (b * 2 >= size) b = size / 2f - 1;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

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

        /// <summary>Big comic headline: white fill, thick ink outline, offset shadow.</summary>
        public static Text Headline(Transform parent, string text, int size, Color fill)
        {
            var t = Label(parent, text, size, fill, TextAnchor.MiddleCenter, "Headline");
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Ink; o.effectDistance = new Vector2(4, -4);
            var o2 = t.gameObject.AddComponent<Outline>();
            o2.effectColor = Ink; o2.effectDistance = new Vector2(-4, 4);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.5f); s.effectDistance = new Vector2(8, -8);
            return t;
        }

        public static Button Button(Transform parent, string text, Color color, Action onClick, int fontSize = 44, string name = "Button")
        {
            var panel = Panel(parent, color, name, Pill, 6);
            var btn = panel.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = panel.Body();
            btn.onClick.AddListener(() => { Sfx.Click(); onClick?.Invoke(); });
            panel.gameObject.AddComponent<Bouncy>();
            if (!string.IsNullOrEmpty(text)) Label(panel, text, fontSize, Ink);
            return btn;
        }

        public static InputField Input(Transform parent, string value, string placeholder, int fontSize = 42, int maxChars = 14)
        {
            var panel = Panel(parent, Paper, "Input", Pill, 6);
            var txt = Label(panel, "", fontSize, Ink, TextAnchor.MiddleCenter, "Text");
            txt.rectTransform.Stretch(30, 30, 6, 6);
            txt.supportRichText = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = Label(panel, placeholder, fontSize, new Color(Ink.r, Ink.g, Ink.b, 0.35f), TextAnchor.MiddleCenter, "Placeholder");
            ph.rectTransform.Stretch(30, 30, 6, 6);
            ph.fontStyle = FontStyle.Italic;
            var input = panel.gameObject.AddComponent<InputField>();
            input.textComponent = txt;
            input.placeholder = ph;
            input.targetGraphic = panel.Body();
            input.characterLimit = maxChars;
            input.caretColor = Ink;
            input.caretWidth = 4;
            input.customCaretColor = true;
            input.selectionColor = new Color(1f, 0.8f, 0.3f, 0.6f);
            input.text = value ?? "";
            return input;
        }

        /// <summary>Little round badge with a symbol, used as an icon on sliders, switches and buttons.</summary>
        public static RectTransform GlyphBadge(Transform parent, Core.Glyph glyph, float size)
        {
            var (sym, col) = GlyphLook(glyph);
            var b = Img(parent, Circle, col, "Glyph").rectTransform;
            b.sizeDelta = new Vector2(size, size);
            var t = Label(b, sym, Mathf.RoundToInt(size * 0.55f), Ink);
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

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }
    }

    /// <summary>Springy hover / press scale, comic style.</summary>
    public class Bouncy : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float hoverScale = 1.06f, pressScale = 0.93f;
        float target = 1f, vel, cur = 1f;
        bool over;

        public void OnPointerEnter(PointerEventData e) { over = true; target = hoverScale; }
        public void OnPointerExit(PointerEventData e) { over = false; target = 1f; }
        public void OnPointerDown(PointerEventData e) { target = pressScale; }
        public void OnPointerUp(PointerEventData e) { target = over ? hoverScale : 1f; }

        void OnDisable() { cur = target = 1f; vel = 0; transform.localScale = Vector3.one; }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float f = (target - cur) * 400f - vel * 18f;
            vel += f * dt; cur += vel * dt;
            transform.localScale = new Vector3(cur, cur, 1);
        }

        public void Kick(float amount = 0.25f) { vel += amount * 20f; }
    }

    /// <summary>Gentle idle wobble for headlines and logos.</summary>
    public class Wobble : MonoBehaviour
    {
        public float angle = 2.5f, speed = 1.6f, bob = 6f;
        float phase;
        Vector2 basePos;
        RectTransform rt;
        void Start() { rt = (RectTransform)transform; basePos = rt.anchoredPosition; phase = UnityEngine.Random.value * 10f; }
        void Update()
        {
            float t = Time.unscaledTime * speed + phase;
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t) * angle);
            rt.anchoredPosition = basePos + new Vector2(0, Mathf.Sin(t * 1.3f) * bob);
        }
        public void Rebase() { if (rt != null) basePos = rt.anchoredPosition; }
    }
}
