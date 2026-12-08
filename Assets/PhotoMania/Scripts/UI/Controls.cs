using System;
using System.Collections.Generic;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>Base for tile controls: holds an int value, fires Committed whenever the value changes.</summary>
    public abstract class TileControl : MonoBehaviour
    {
        public int Value { get; protected set; }
        public Action<TileControl> Committed;
        public bool Interactable = true;
        protected Color accent;
        public abstract void SetValue(int v, bool animate);
        protected void Commit() { Committed?.Invoke(this); }
    }

    /// <summary>Step slider without visible numbers: notches + chunky knob.</summary>
    public class StepSlider : TileControl, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        int steps;
        RectTransform track, knob;
        const float pad = 22f;

        public static StepSlider Create(Transform parent, ControlSpec spec, Color accent)
        {
            var root = UIKit.Rect("Slider_" + spec.Label, parent);
            var s = root.gameObject.AddComponent<StepSlider>();
            s.accent = accent; s.steps = spec.Steps;
            // glyph + label line
            var g = UIKit.GlyphBadge(root, spec.Glyph, 30);
            g.anchorMin = g.anchorMax = new Vector2(0, 1); g.anchoredPosition = new Vector2(18, -15);
            var lbl = UIKit.Label(root, spec.Label, 19, UIKit.Ink, TextAnchor.MiddleLeft);
            lbl.rectTransform.anchorMin = new Vector2(0, 1); lbl.rectTransform.anchorMax = new Vector2(1, 1);
            lbl.rectTransform.pivot = new Vector2(0, 1);
            lbl.rectTransform.offsetMin = new Vector2(40, -30); lbl.rectTransform.offsetMax = new Vector2(0, 0);
            // track
            var trackPanel = UIKit.Panel(root, UIKit.Lighter(accent, 0.6f), "Track", UIKit.Pill, 3);
            trackPanel.anchorMin = new Vector2(0, 0); trackPanel.anchorMax = new Vector2(1, 0); trackPanel.pivot = new Vector2(0.5f, 0);
            trackPanel.offsetMin = new Vector2(2, 2); trackPanel.offsetMax = new Vector2(-2, 36);
            s.track = trackPanel;
            // notches
            for (int i = 0; i < s.steps; i++)
            {
                var n = UIKit.Img(trackPanel, UIKit.SolidCircle, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.45f), "Notch").rectTransform;
                n.anchorMin = n.anchorMax = new Vector2(0, 0.5f);
                n.sizeDelta = new Vector2(7, 7);
                n.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }
            var k = UIKit.Img(trackPanel, UIKit.Circle, UIKit.Vivid(accent), "Knob").rectTransform;
            k.anchorMin = k.anchorMax = new Vector2(0, 0.5f);
            k.sizeDelta = new Vector2(42, 42);
            s.knob = k;
            trackPanel.Body().raycastTarget = true;
            s.Value = spec.Default;
            return s;
        }

        void Start() { Layout(false); }
        void OnRectTransformDimensionsChange() { if (track != null) Layout(false); }

        float XFor(int i)
        {
            float w = track.rect.width - pad * 2;
            return pad + (steps <= 1 ? 0 : w * i / (steps - 1));
        }

        void Layout(bool animate)
        {
            int idx = 0;
            foreach (Transform c in track)
                if (c.name == "Notch") ((RectTransform)c).anchoredPosition = new Vector2(XFor(idx++), 0);
            var to = new Vector2(XFor(Value), 0);
            if (animate) Tween.Move(knob, to, 0.18f, Ease.OutBack, null, true);
            else knob.anchoredPosition = to;
        }

        public override void SetValue(int v, bool animate) { Value = Mathf.Clamp(v, 0, steps - 1); Layout(animate); }

        int IndexAt(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(track, e.position, e.pressEventCamera, out var lp);
            float x = lp.x + track.rect.width * track.pivot.x;
            float w = track.rect.width - pad * 2;
            return Mathf.Clamp(Mathf.RoundToInt((x - pad) / Mathf.Max(1f, w) * (steps - 1)), 0, steps - 1);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable) return;
            Drag(e);
            Tween.Scale(knob, 1.2f, 0.12f, Ease.OutBack, null, true);
        }

        public void OnDrag(PointerEventData e) { if (Interactable) Drag(e); }

        void Drag(PointerEventData e)
        {
            int i = IndexAt(e);
            if (i != Value) { Value = i; Layout(true); Sfx.Tick(); Commit(); } // live: the photo follows the knob
        }

        public void OnPointerUp(PointerEventData e)
        {
            Tween.Scale(knob, 1f, 0.15f, Ease.OutBack, null, true);
        }
    }

    /// <summary>On/off flick switch.</summary>
    public class FlickSwitch : TileControl, IPointerClickHandler
    {
        RectTransform knob; Image body;

        public static FlickSwitch Create(Transform parent, ControlSpec spec, Color accent)
        {
            var root = UIKit.Rect("Switch_" + spec.Label, parent);
            var s = root.gameObject.AddComponent<FlickSwitch>();
            s.accent = accent;
            var g = UIKit.GlyphBadge(root, spec.Glyph, 34);
            g.anchorMin = g.anchorMax = new Vector2(0, 0.5f); g.anchoredPosition = new Vector2(20, 0);
            var lbl = UIKit.Label(root, spec.Label, 20, UIKit.Ink, TextAnchor.MiddleLeft);
            lbl.rectTransform.Stretch(44, 100, 0, 0);
            var pill = UIKit.Panel(root, Color.white, "Pill", UIKit.Pill, 3);
            pill.anchorMin = pill.anchorMax = new Vector2(1, 0.5f); pill.pivot = new Vector2(1, 0.5f);
            pill.anchoredPosition = new Vector2(-4, 0); pill.sizeDelta = new Vector2(88, 44);
            s.body = pill.Body();
            var k = UIKit.Img(pill, UIKit.Circle, Color.white, "Knob").rectTransform;
            k.anchorMin = k.anchorMax = new Vector2(0.5f, 0.5f); k.sizeDelta = new Vector2(38, 38);
            s.knob = k;
            s.body.raycastTarget = true;
            s.Value = spec.Default;
            s.Apply(false);
            return s;
        }

        void Apply(bool animate)
        {
            var to = new Vector2(Value == 1 ? 22 : -22, 0);
            body.color = Value == 1 ? UIKit.Vivid(accent) : new Color(0.92f, 0.92f, 0.92f);
            if (animate) Tween.Move(knob, to, 0.2f, Ease.OutBack, null, true); else knob.anchoredPosition = to;
        }

        public override void SetValue(int v, bool animate) { Value = v != 0 ? 1 : 0; Apply(animate); }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Interactable) return;
            Value = 1 - Value; Apply(true); Sfx.Pop(); Commit();
        }
    }

    /// <summary>3x3 structuring element. Cells in the mask are red. The middle cell is the origin and always shows ✕;
    /// the 8 neighbours show a small dot (●) when they are part of the mask. Every cell toggles.</summary>
    public class MaskGrid : TileControl
    {
        public const int Origin = 4;
        static readonly Color MaskOn = new Color32(235, 75, 75, 255);
        readonly Image[] cells = new Image[9];
        readonly Text[] marks = new Text[9];

        public static MaskGrid Create(Transform parent, ControlSpec spec, Color accent)
        {
            var root = UIKit.Rect("Grid", parent);
            var g = root.gameObject.AddComponent<MaskGrid>();
            g.accent = accent;
            const float cell = 52, gap = 6;
            for (int i = 0; i < 9; i++)
            {
                int cx = i % 3, cy = i / 3;
                var c = UIKit.Panel(root, Color.white, "Cell" + i, UIKit.RoundedSmall, 3);
                c.anchorMin = c.anchorMax = new Vector2(0.5f, 0.5f);
                c.sizeDelta = new Vector2(cell, cell);
                c.anchoredPosition = new Vector2((cx - 1) * (cell + gap), (1 - cy) * (cell + gap));
                g.cells[i] = c.Body();
                g.marks[i] = i == Origin ? UIKit.Label(c, "✕", 36, UIKit.Ink) : UIKit.Label(c, "●", 14, UIKit.Ink);
                int idx = i;
                var b = c.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = g.cells[i];
                b.onClick.AddListener(() => g.Toggle(idx));
                c.gameObject.AddComponent<Bouncy>().hoverScale = 1.08f;
            }
            g.Value = spec.Default;
            g.Apply();
            return g;
        }

        void Toggle(int i)
        {
            if (!Interactable) return;
            Value ^= 1 << i;
            Apply(); Sfx.Pop(); Commit();
        }

        void Apply()
        {
            for (int i = 0; i < 9; i++)
            {
                bool on = (Value & (1 << i)) != 0;
                // one red for every cell in the mask; the ✕ on the origin never goes away, the dots only show when on
                cells[i].color = on ? MaskOn : Color.white;
                marks[i].enabled = i == Origin || on;
            }
        }

        public override void SetValue(int v, bool animate) { Value = v; Apply(); }
    }

    /// <summary>Row of labelled buttons where exactly one is chosen (e.g. 2x2 / 4x4 / 8x8).</summary>
    public class RadioRow : TileControl
    {
        readonly List<Image> bodies = new List<Image>();

        public static RadioRow Create(Transform parent, ControlSpec spec, Color accent)
        {
            var root = UIKit.Rect("Radio", parent);
            var r = root.gameObject.AddComponent<RadioRow>();
            r.accent = accent;
            int n = spec.Options.Length;
            for (int i = 0; i < n; i++)
            {
                int idx = i;
                var b = UIKit.Button(root, spec.Options[i], Color.white, () => r.Pick(idx), 20, "Opt" + i);
                var rt = (RectTransform)b.transform;
                rt.anchorMin = new Vector2((float)i / n, 0); rt.anchorMax = new Vector2((float)(i + 1) / n, 1);
                rt.offsetMin = new Vector2(4, 4); rt.offsetMax = new Vector2(-4, -4);
                r.bodies.Add(((RectTransform)b.transform).Body());
            }
            r.Value = spec.Default;
            r.Apply();
            return r;
        }

        void Pick(int i) { if (!Interactable || i == Value) return; Value = i; Apply(); Commit(); }
        void Apply() { for (int i = 0; i < bodies.Count; i++) bodies[i].color = i == Value ? UIKit.Vivid(accent) : Color.white; }
        public override void SetValue(int v, bool animate) { Value = v; Apply(); }
    }

    /// <summary>Big square icon button: Cycle (rotate 90 each press) or Toggle (flip on/off).</summary>
    public class IconButton : TileControl
    {
        Image body; RectTransform glyph; bool cycle; int states;

        public static IconButton Create(Transform parent, ControlSpec spec, Color accent)
        {
            var root = UIKit.Rect("Btn_" + spec.Label, parent);
            var ib = root.gameObject.AddComponent<IconButton>();
            ib.accent = accent; ib.cycle = spec.Type == ControlType.Cycle; ib.states = spec.Steps;
            var p = UIKit.Panel(root, Color.white, "Square", UIKit.RoundedSmall, 4);
            p.anchorMin = p.anchorMax = new Vector2(0.5f, 1); p.pivot = new Vector2(0.5f, 1);
            p.sizeDelta = new Vector2(66, 66); p.anchoredPosition = Vector2.zero;
            ib.body = p.Body();
            var (sym, _) = UIKit.GlyphLook(spec.Glyph);
            var gl = UIKit.Label(p, sym, 40, UIKit.Ink);
            ib.glyph = gl.rectTransform;
            var lbl = UIKit.Label(root, spec.Label, 17, UIKit.Ink, TextAnchor.LowerCenter);
            lbl.rectTransform.Stretch(-10, -10, 0, 0);
            var btn = p.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = ib.body;
            btn.onClick.AddListener(ib.Press);
            p.gameObject.AddComponent<Bouncy>();
            ib.Value = spec.Default;
            ib.Apply(false);
            return ib;
        }

        void Press()
        {
            if (!Interactable) return;
            Value = (Value + 1) % states;
            Apply(true); Sfx.Pop(); Commit();
        }

        void Apply(bool animate)
        {
            if (cycle)
            {
                body.color = Value == 0 ? Color.white : UIKit.Lighter(UIKit.Vivid(accent), 0.15f);
                float to = -90f * Value;
                if (animate)
                {
                    float from = glyph.localEulerAngles.z; if (from > 180) from -= 360;
                    float target = to; if (target - from > 180) target -= 360; if (target - from < -180) target += 360;
                    Tween.To(glyph, "rot", 0.25f, Ease.OutBack, t => glyph.localRotation = Quaternion.Euler(0, 0, Mathf.LerpUnclamped(from, target, t)), null, true);
                }
                else glyph.localRotation = Quaternion.Euler(0, 0, to);
            }
            else body.color = Value == 1 ? UIKit.Vivid(accent) : Color.white;
        }

        public override void SetValue(int v, bool animate) { Value = v; Apply(animate); }
    }
}
