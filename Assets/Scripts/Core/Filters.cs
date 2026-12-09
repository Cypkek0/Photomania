using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhotoMania.Core
{
    public enum FilterId
    {
        BrightnessContrast, Negative, Logarithmic, Gamma, Quantization, RotateFlip,
        Threshold, TwoThreshold, Sharpen, Blur, Erosion, Dilation, RgbAdd, RgbGain,
        ChannelQuantization, ShadowsHighlights, TemperatureTint, GrayLevelSlice,
        Vignette, ChromaticSplit, SplitTone, BayerDither
    }

    public enum ControlType { Slider, Switch, Grid, Radio, Cycle, Toggle }

    /// <summary>Small icon hints drawn on controls (procedural glyphs, no extra assets).</summary>
    public enum Glyph { None, Sun, Contrast, Rotate, FlipH, FlipV, Red, Green, Blue, Warm, Tint, Dark, Bright, Drop, Arrows, ArrowsV, Invert, Keep }

    public sealed class ControlSpec
    {
        public ControlType Type;
        public string Label;
        public Glyph Glyph;
        public int Steps;          // slider steps, radio/cycle option count; 2 for switch/toggle; 9 for grid
        public string[] Options;   // radio labels
        public int Default;

        public int StepCount => Type == ControlType.Grid ? 9 : Steps;

        public static ControlSpec Slider(string label, int steps, int def, Glyph g = Glyph.None) =>
            new ControlSpec { Type = ControlType.Slider, Label = label, Steps = steps, Default = def, Glyph = g };
        public static ControlSpec Switch(string label, int def, Glyph g = Glyph.None) =>
            new ControlSpec { Type = ControlType.Switch, Label = label, Steps = 2, Default = def, Glyph = g };
        public static ControlSpec Grid(string label, int defMask) =>
            new ControlSpec { Type = ControlType.Grid, Label = label, Steps = 9, Default = defMask };
        public static ControlSpec Radio(string label, string[] options, int def) =>
            new ControlSpec { Type = ControlType.Radio, Label = label, Steps = options.Length, Options = options, Default = def };
        public static ControlSpec Cycle(string label, int states, int def, Glyph g) =>
            new ControlSpec { Type = ControlType.Cycle, Label = label, Steps = states, Default = def, Glyph = g };
        public static ControlSpec Toggle(string label, int def, Glyph g) =>
            new ControlSpec { Type = ControlType.Toggle, Label = label, Steps = 2, Default = def, Glyph = g };
    }

    public sealed class FilterDef
    {
        public FilterId Id;
        public string Name;
        public ControlSpec[] Controls;
        public Func<System.Random, int[]> RandomTarget;
        public Func<Img, int[], Img> Apply;

        public int[] Defaults()
        {
            var d = new int[Controls.Length];
            for (int i = 0; i < d.Length; i++) d[i] = Controls[i].Default;
            return d;
        }

        public int StepCountSum()
        {
            int s = 0;
            foreach (var c in Controls) s += c.StepCount;
            return s;
        }
    }

    /// <summary>One filter in a chain together with its control values.</summary>
    [Serializable]
    public sealed class FilterStep
    {
        public FilterId Id;
        public int[] Values;
        public FilterStep(FilterId id, int[] values) { Id = id; Values = values; }
        public FilterStep Copy() => new FilterStep(Id, (int[])Values.Clone());
    }

    public static class Filters
    {
        static readonly Dictionary<FilterId, FilterDef> defs = new Dictionary<FilterId, FilterDef>();
        public static IEnumerable<FilterDef> All => defs.Values;
        public static FilterDef Get(FilterId id) => defs[id];

        // Pairs that never share a lineup (the linear filter is exempt by design).
        public static readonly (FilterId, FilterId)[] Bans =
        {
            (FilterId.Logarithmic, FilterId.Gamma),
            (FilterId.Blur, FilterId.Sharpen),
            (FilterId.Threshold, FilterId.TwoThreshold),
            (FilterId.Quantization, FilterId.Threshold),
            (FilterId.Quantization, FilterId.TwoThreshold),
            (FilterId.Quantization, FilterId.ChannelQuantization),
            (FilterId.RgbAdd, FilterId.TemperatureTint),
            (FilterId.GrayLevelSlice, FilterId.Threshold),
            (FilterId.GrayLevelSlice, FilterId.TwoThreshold),
            (FilterId.SplitTone, FilterId.TemperatureTint),
            (FilterId.ShadowsHighlights, FilterId.Gamma),
            (FilterId.ShadowsHighlights, FilterId.Logarithmic),
        };

        public static bool Banned(FilterId a, FilterId b)
        {
            foreach (var (x, y) in Bans)
                if ((x == a && y == b) || (x == b && y == a)) return true;
            return false;
        }

        // ---- helpers ----
        static float T(int i, int steps) => steps <= 1 ? 0f : (float)i / (steps - 1);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static int R(System.Random r, int minInclusive, int maxInclusive) => r.Next(minInclusive, maxInclusive + 1);

        /// <summary>Random index away from the extreme ends, optionally avoiding a set of values.</summary>
        static int Pick(System.Random r, int lo, int hi, params int[] avoid)
        {
            for (int k = 0; k < 40; k++)
            {
                int v = R(r, lo, hi);
                if (Array.IndexOf(avoid, v) < 0) return v;
            }
            return R(r, lo, hi);
        }

        static void Add(FilterDef d) => defs[d.Id] = d;

        static Filters()
        {
            const int S1 = 20; // single slider filters use 20 steps
            const int S = 10;  // multi slider filters use 10 steps

            Add(new FilterDef
            {
                Id = FilterId.BrightnessContrast, Name = "Brightness & Contrast",
                Controls = new[] { ControlSpec.Slider("Contrast", S, 4, Glyph.Contrast), ControlSpec.Slider("Brightness", S, 4, Glyph.Sun) },
                RandomTarget = r =>
                {
                    int a = Pick(r, 1, 8), b = Pick(r, 1, 8);
                    if (a == 4 && b == 4) b = Pick(r, 1, 8, 4);
                    return new[] { a, b };
                },
                Apply = (img, v) =>
                {
                    float a = 1f + (v[0] - 4) * 0.11f, b = (v[1] - 4) * 12f;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i++) p[i] = p[i] * a + b;
                    img.ClampAll();
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Negative, Name = "Negative",
                Controls = new[] { ControlSpec.Switch("Invert", 0, Glyph.Invert) },
                RandomTarget = r => new[] { 1 },
                Apply = (img, v) =>
                {
                    if (v[0] == 0) return img;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i++) p[i] = 255f - p[i];
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Logarithmic, Name = "Logarithmic",
                Controls = new[] { ControlSpec.Slider("Strength", S1, 0, Glyph.Bright) },
                RandomTarget = r => new[] { Pick(r, 4, 17) },
                Apply = (img, v) =>
                {
                    float k = Mathf.Exp(Lerp(Mathf.Log(0.2f), Mathf.Log(30f), T(v[0], S1)));
                    float norm = 255f / Mathf.Log(1f + k);
                    var lut = new float[256];
                    for (int i = 0; i < 256; i++) lut[i] = Mathf.Log(1f + k * i / 255f) * norm;
                    ApplyLut(img, lut);
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Gamma, Name = "Gamma",
                Controls = new[] { ControlSpec.Slider("Gamma", S1, 10, Glyph.Contrast) },
                RandomTarget = r => new[] { Pick(r, 1, 18, 9, 10, 11) },
                Apply = (img, v) =>
                {
                    float g = Mathf.Exp(Lerp(Mathf.Log(0.35f), Mathf.Log(2.8f), T(v[0], S1)));
                    var lut = new float[256];
                    for (int i = 0; i < 256; i++) lut[i] = 255f * Mathf.Pow(i / 255f, g);
                    ApplyLut(img, lut);
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Quantization, Name = "Quantization",
                Controls = new[] { ControlSpec.Slider("Levels", S1, 19, Glyph.Drop) },
                RandomTarget = r => new[] { Pick(r, 1, 12) },
                Apply = (img, v) =>
                {
                    int levels = 2 + v[0];
                    var p = img.P;
                    for (int i = 0; i < p.Length; i++) p[i] = Quant(p[i], levels);
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.RotateFlip, Name = "Rotate & Flip",
                Controls = new[] { ControlSpec.Cycle("Rotate", 4, 0, Glyph.Rotate), ControlSpec.Toggle("Flip H", 0, Glyph.FlipH), ControlSpec.Toggle("Flip V", 0, Glyph.FlipV) },
                RandomTarget = r =>
                {
                    int[] v;
                    do { v = new[] { R(r, 0, 3), R(r, 0, 1), R(r, 0, 1) }; }
                    while (IsIdentityRotFlip(v));
                    return v;
                },
                Apply = (img, v) => RotFlip(img, v[0], v[1] == 1, v[2] == 1)
            });

            Add(new FilterDef
            {
                Id = FilterId.Threshold, Name = "Threshold",
                Controls = new[] { ControlSpec.Slider("Cut", S1, 10, Glyph.Contrast) },
                RandomTarget = r => new[] { Pick(r, 3, 16, 10) },
                Apply = (img, v) =>
                {
                    float t = Lerp(40f, 215f, T(v[0], S1));
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3)
                    {
                        float o = Img.Lum(p[i], p[i + 1], p[i + 2]) > t ? 255f : 0f;
                        p[i] = p[i + 1] = p[i + 2] = o;
                    }
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.TwoThreshold, Name = "Two Threshold",
                Controls = new[] { ControlSpec.Slider("Low", S, 3, Glyph.Dark), ControlSpec.Slider("High", S, 6, Glyph.Bright) },
                RandomTarget = r =>
                {
                    int a = R(r, 1, 6), b = R(r, a + 2, 8);
                    if (a == 3 && b == 6) b = 7;
                    return new[] { a, b };
                },
                Apply = (img, v) =>
                {
                    float a = Lerp(25f, 230f, T(v[0], S)), b = Lerp(25f, 230f, T(v[1], S));
                    float lo = Mathf.Min(a, b), hi = Mathf.Max(a, b);
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3)
                    {
                        float l = Img.Lum(p[i], p[i + 1], p[i + 2]);
                        float o = (l >= lo && l <= hi) ? 255f : 0f;
                        p[i] = p[i + 1] = p[i + 2] = o;
                    }
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Sharpen, Name = "Sharpen",
                Controls = new[] { ControlSpec.Slider("Strength", S1, 0, Glyph.Contrast) },
                RandomTarget = r => new[] { Pick(r, 5, 17) },
                Apply = (img, v) =>
                {
                    float amount = Lerp(0f, 3f, T(v[0], S1));
                    if (amount <= 0f) return img;
                    var blurred = BoxBlur3(img);
                    var p = img.P; var q = blurred.P;
                    for (int i = 0; i < p.Length; i++) p[i] = p[i] + amount * (p[i] - q[i]);
                    img.ClampAll();
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Blur, Name = "Blur",
                Controls = new[] { ControlSpec.Slider("Strength", S1, 0, Glyph.Drop) },
                RandomTarget = r => new[] { Pick(r, 4, 16) },
                Apply = (img, v) =>
                {
                    // sigma relative to a 480px wide image so results scale with resolution
                    float sigma = Lerp(0.0f, 4.5f, T(v[0], S1)) * Mathf.Max(img.W, img.H) / 480f;
                    return sigma < 0.25f ? img : Gaussian(img, sigma);
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Erosion, Name = "Erosion",
                Controls = new[] { ControlSpec.Grid("Shape", 1 << 4) },
                RandomTarget = r => new[] { RandomMask(r) },
                Apply = (img, v) => Morph(img, v[0], true)
            });

            Add(new FilterDef
            {
                Id = FilterId.Dilation, Name = "Dilation",
                Controls = new[] { ControlSpec.Grid("Shape", 1 << 4) },
                RandomTarget = r => new[] { RandomMask(r) },
                Apply = (img, v) => Morph(img, v[0], false)
            });

            Add(new FilterDef
            {
                Id = FilterId.RgbAdd, Name = "RGB Add",
                Controls = new[] { ControlSpec.Slider("Red", S, 4, Glyph.Red), ControlSpec.Slider("Green", S, 4, Glyph.Green), ControlSpec.Slider("Blue", S, 4, Glyph.Blue) },
                RandomTarget = r => NonDefault(r, 3, 1, 8, 4),
                Apply = (img, v) =>
                {
                    float ar = (v[0] - 4) * 14f, ag = (v[1] - 4) * 14f, ab = (v[2] - 4) * 14f;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3) { p[i] += ar; p[i + 1] += ag; p[i + 2] += ab; }
                    img.ClampAll();
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.RgbGain, Name = "RGB Gain",
                Controls = new[] { ControlSpec.Slider("Red", S, 4, Glyph.Red), ControlSpec.Slider("Green", S, 4, Glyph.Green), ControlSpec.Slider("Blue", S, 4, Glyph.Blue) },
                RandomTarget = r => NonDefault(r, 3, 1, 8, 4),
                Apply = (img, v) =>
                {
                    float gr = 1f + (v[0] - 4) * 0.1f, gg = 1f + (v[1] - 4) * 0.1f, gb = 1f + (v[2] - 4) * 0.1f;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3) { p[i] *= gr; p[i + 1] *= gg; p[i + 2] *= gb; }
                    img.ClampAll();
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.ChannelQuantization, Name = "Channel Quantization",
                Controls = new[] { ControlSpec.Slider("Red", S, 9, Glyph.Red), ControlSpec.Slider("Green", S, 9, Glyph.Green), ControlSpec.Slider("Blue", S, 9, Glyph.Blue) },
                RandomTarget = r => new[] { R(r, 1, 6), R(r, 1, 6), R(r, 1, 6) },
                Apply = (img, v) =>
                {
                    int lr = 2 + v[0] * 2, lg = 2 + v[1] * 2, lb = 2 + v[2] * 2;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3) { p[i] = Quant(p[i], lr); p[i + 1] = Quant(p[i + 1], lg); p[i + 2] = Quant(p[i + 2], lb); }
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.ShadowsHighlights, Name = "Shadows & Highlights",
                Controls = new[] { ControlSpec.Slider("Shadows", S, 4, Glyph.Dark), ControlSpec.Slider("Highlights", S, 4, Glyph.Bright) },
                RandomTarget = r => NonDefault(r, 2, 1, 8, 4),
                Apply = (img, v) =>
                {
                    float s = (v[0] - 4) * 0.25f, h = (v[1] - 4) * 0.25f;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3)
                    {
                        float x = Img.Lum(p[i], p[i + 1], p[i + 2]) / 255f;
                        float d = s * 90f * (1 - x) * (1 - x) + h * 90f * x * x;
                        p[i] += d; p[i + 1] += d; p[i + 2] += d;
                    }
                    img.ClampAll();
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.TemperatureTint, Name = "Temperature & Tint",
                Controls = new[] { ControlSpec.Slider("Temperature", S, 4, Glyph.Warm), ControlSpec.Slider("Tint", S, 4, Glyph.Tint) },
                RandomTarget = r => NonDefault(r, 2, 1, 8, 4),
                Apply = (img, v) =>
                {
                    float t = (v[0] - 4) * 0.25f, m = (v[1] - 4) * 0.25f;
                    float dr = t * 45f + m * 18f, dg = -m * 40f, db = -t * 45f + m * 18f;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3) { p[i] += dr; p[i + 1] += dg; p[i + 2] += db; }
                    img.ClampAll();
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.GrayLevelSlice, Name = "Gray Level Slice",
                Controls = new[] { ControlSpec.Slider("From", S, 3, Glyph.Dark), ControlSpec.Slider("To", S, 6, Glyph.Bright), ControlSpec.Switch("Keep outside", 1, Glyph.Keep) },
                RandomTarget = r =>
                {
                    int a = R(r, 1, 6), b = R(r, a + 2, 8);
                    return new[] { a, b, R(r, 0, 1) };
                },
                Apply = (img, v) =>
                {
                    float a = Lerp(20f, 235f, T(v[0], S)), b = Lerp(20f, 235f, T(v[1], S));
                    float lo = Mathf.Min(a, b), hi = Mathf.Max(a, b);
                    bool keep = v[2] == 1;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3)
                    {
                        float l = Img.Lum(p[i], p[i + 1], p[i + 2]);
                        if (l >= lo && l <= hi) { p[i] = p[i + 1] = p[i + 2] = 255f; }
                        else if (!keep) { p[i] = p[i + 1] = p[i + 2] = 0f; }
                    }
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.Vignette, Name = "Vignette",
                Controls = new[] { ControlSpec.Slider("Darkness", S, 0, Glyph.Dark), ControlSpec.Slider("Reach", S, 4, Glyph.Arrows) },
                RandomTarget = r => new[] { R(r, 3, 8), R(r, 1, 8) },
                Apply = (img, v) =>
                {
                    float s = T(v[0], S) * 0.9f;
                    if (s <= 0f) return img;
                    float r0 = Lerp(0.85f, 0.1f, T(v[1], S));
                    float cx = (img.W - 1) * 0.5f, cy = (img.H - 1) * 0.5f;
                    var p = img.P;
                    for (int y = 0; y < img.H; y++)
                    {
                        float dy = (y - cy) / Mathf.Max(1f, cy);
                        for (int x = 0; x < img.W; x++)
                        {
                            float dx = (x - cx) / Mathf.Max(1f, cx);
                            float d = Mathf.Sqrt(dx * dx + dy * dy) * 0.70710678f;
                            float f = 1f - s * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r0, 1f, d));
                            int i = (y * img.W + x) * 3;
                            p[i] *= f; p[i + 1] *= f; p[i + 2] *= f;
                        }
                    }
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.ChromaticSplit, Name = "Chromatic Split",
                Controls = new[] { ControlSpec.Slider("Left / Right", S, 4, Glyph.Arrows), ControlSpec.Slider("Up / Down", S, 4, Glyph.ArrowsV) },
                RandomTarget = r => NonDefault(r, 2, 1, 8, 4),
                Apply = (img, v) =>
                {
                    float unit = Mathf.Max(1f, Mathf.Max(img.W, img.H) / 160f);
                    int sx = Mathf.RoundToInt((v[0] - 4) * unit), sy = Mathf.RoundToInt((v[1] - 4) * unit);
                    if (sx == 0 && sy == 0) return img;
                    var src = img.Clone().P; var p = img.P;
                    int w = img.W, h = img.H;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int i = (y * w + x) * 3;
                            int rx = Mathf.Clamp(x - sx, 0, w - 1), ry = Mathf.Clamp(y - sy, 0, h - 1);
                            int bx = Mathf.Clamp(x + sx, 0, w - 1), by = Mathf.Clamp(y + sy, 0, h - 1);
                            p[i] = src[(ry * w + rx) * 3];
                            p[i + 2] = src[(by * w + bx) * 3 + 2];
                        }
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.SplitTone, Name = "Split Tone",
                Controls = new[] { ControlSpec.Slider("Dark hue", S, 6, Glyph.Dark), ControlSpec.Slider("Bright hue", S, 1, Glyph.Bright) },
                RandomTarget = r => new[] { R(r, 0, 9), R(r, 0, 9) },
                Apply = (img, v) =>
                {
                    Color cd = Color.HSVToRGB(v[0] / 10f, 0.8f, 1f), cb = Color.HSVToRGB(v[1] / 10f, 0.8f, 1f);
                    float gd = (cd.r + cd.g + cd.b) / 3f, gb = (cb.r + cb.g + cb.b) / 3f;
                    const float amt = 110f;
                    var p = img.P;
                    for (int i = 0; i < p.Length; i += 3)
                    {
                        float x = Img.Lum(p[i], p[i + 1], p[i + 2]) / 255f;
                        float wd = (1 - x) * (1 - x), wb = x * x;
                        p[i] += amt * (wd * (cd.r - gd) + wb * (cb.r - gb));
                        p[i + 1] += amt * (wd * (cd.g - gd) + wb * (cb.g - gb));
                        p[i + 2] += amt * (wd * (cd.b - gd) + wb * (cb.b - gb));
                    }
                    img.ClampAll();
                    return img;
                }
            });

            Add(new FilterDef
            {
                Id = FilterId.BayerDither, Name = "Bayer Dither",
                Controls = new[] { ControlSpec.Slider("Strength", S1, 0, Glyph.Drop), ControlSpec.Radio("Matrix", new[] { "2x2", "4x4", "8x8" }, 1) },
                RandomTarget = r => new[] { Pick(r, 5, 17), R(r, 0, 2) },
                Apply = (img, v) =>
                {
                    int levels = Mathf.RoundToInt(Lerp(16f, 2f, T(v[0], S1)));
                    if (v[0] == 0) return img;
                    int n = v[1] == 0 ? 2 : (v[1] == 1 ? 4 : 8);
                    var m = Bayer(n);
                    float step = 255f / (levels - 1);
                    var p = img.P;
                    for (int y = 0; y < img.H; y++)
                        for (int x = 0; x < img.W; x++)
                        {
                            float th = (m[(y % n) * n + (x % n)] + 0.5f) / (n * n) - 0.5f;
                            int i = (y * img.W + x) * 3;
                            for (int c = 0; c < 3; c++)
                            {
                                float q = Mathf.Round((p[i + c] + th * step) / step) * step;
                                p[i + c] = Img.Clamp(q);
                            }
                        }
                    return img;
                }
            });
        }

        // ---------- shared building blocks ----------

        static int[] NonDefault(System.Random r, int count, int lo, int hi, int def)
        {
            var v = new int[count];
            bool any;
            do
            {
                any = false;
                for (int i = 0; i < count; i++) { v[i] = R(r, lo, hi); if (v[i] != def) any = true; }
            } while (!any);
            return v;
        }

        static bool IsIdentityRotFlip(int[] v)
        {
            // rot180 == flipH+flipV, so (2,1,1) is identity too
            return (v[0] == 0 && v[1] == 0 && v[2] == 0) || (v[0] == 2 && v[1] == 1 && v[2] == 1);
        }

        static int RandomMask(System.Random r)
        {
            int mask = 1 << 4;
            int extra = R(r, 2, 5);
            while (extra > 0)
            {
                int b = r.Next(9);
                if ((mask & (1 << b)) == 0) { mask |= 1 << b; extra--; }
            }
            return mask;
        }

        static float Quant(float v, int levels)
        {
            if (levels < 2) levels = 2;
            float step = 255f / (levels - 1);
            int idx = Mathf.Min(levels - 1, (int)(v / 255.001f * levels));
            return idx * step;
        }

        static void ApplyLut(Img img, float[] lut)
        {
            var p = img.P;
            for (int i = 0; i < p.Length; i++)
            {
                float v = p[i];
                int a = (int)v; if (a < 0) a = 0; if (a > 254) a = 254;
                float f = Mathf.Clamp01(v - a);
                p[i] = lut[a] + (lut[a + 1] - lut[a]) * f;
            }
        }

        static Img RotFlip(Img img, int rot, bool fh, bool fv)
        {
            Img cur = img;
            for (int k = 0; k < rot; k++) cur = Rot90(cur);
            if (fh || fv)
            {
                var o = new Img(cur.W, cur.H);
                for (int y = 0; y < cur.H; y++)
                    for (int x = 0; x < cur.W; x++)
                    {
                        int sx = fh ? cur.W - 1 - x : x, sy = fv ? cur.H - 1 - y : y;
                        int si = (sy * cur.W + sx) * 3, di = (y * cur.W + x) * 3;
                        o.P[di] = cur.P[si]; o.P[di + 1] = cur.P[si + 1]; o.P[di + 2] = cur.P[si + 2];
                    }
                cur = o;
            }
            return cur;
        }

        static Img Rot90(Img img)
        {
            // clockwise
            var o = new Img(img.H, img.W);
            for (int y = 0; y < img.H; y++)
                for (int x = 0; x < img.W; x++)
                {
                    int nx = img.H - 1 - y, ny = x;
                    int si = (y * img.W + x) * 3, di = (ny * o.W + nx) * 3;
                    o.P[di] = img.P[si]; o.P[di + 1] = img.P[si + 1]; o.P[di + 2] = img.P[si + 2];
                }
            return o;
        }

        static Img BoxBlur3(Img img)
        {
            var o = new Img(img.W, img.H);
            int w = img.W, h = img.H;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int yy = Mathf.Clamp(y + dy, 0, h - 1);
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = Mathf.Clamp(x + dx, 0, w - 1);
                            int i = (yy * w + xx) * 3;
                            r += img.P[i]; g += img.P[i + 1]; b += img.P[i + 2];
                        }
                    }
                    int di = (y * w + x) * 3;
                    o.P[di] = r / 9f; o.P[di + 1] = g / 9f; o.P[di + 2] = b / 9f;
                }
            return o;
        }

        static Img Gaussian(Img img, float sigma)
        {
            int rad = Mathf.CeilToInt(sigma * 2.5f);
            var k = new float[rad * 2 + 1];
            float sum = 0;
            for (int i = -rad; i <= rad; i++) { k[i + rad] = Mathf.Exp(-(i * i) / (2 * sigma * sigma)); sum += k[i + rad]; }
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            int w = img.W, h = img.H;
            var tmp = new float[img.P.Length];
            var src = img.P;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int j = -rad; j <= rad; j++)
                    {
                        int xx = x + j; if (xx < 0) xx = 0; else if (xx >= w) xx = w - 1;
                        int i = (y * w + xx) * 3; float kv = k[j + rad];
                        r += src[i] * kv; g += src[i + 1] * kv; b += src[i + 2] * kv;
                    }
                    int di = (y * w + x) * 3;
                    tmp[di] = r; tmp[di + 1] = g; tmp[di + 2] = b;
                }
            var o = new Img(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int j = -rad; j <= rad; j++)
                    {
                        int yy = y + j; if (yy < 0) yy = 0; else if (yy >= h) yy = h - 1;
                        int i = (yy * w + x) * 3; float kv = k[j + rad];
                        r += tmp[i] * kv; g += tmp[i + 1] * kv; b += tmp[i + 2] * kv;
                    }
                    int di = (y * w + x) * 3;
                    o.P[di] = r; o.P[di + 1] = g; o.P[di + 2] = b;
                }
            return o;
        }

        static Img Morph(Img img, int mask, bool erode)
        {
            if (mask == 0 || mask == (1 << 4)) return img;
            // structuring element scaled by resolution so it reads at 480px
            int scale = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(img.W, img.H) / 240f));
            var offs = new List<Vector2Int>();
            for (int b = 0; b < 9; b++)
                if ((mask & (1 << b)) != 0) offs.Add(new Vector2Int((b % 3 - 1) * scale, (b / 3 - 1) * scale));
            int w = img.W, h = img.H;
            var o = new Img(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float r = erode ? 255f : 0f, g = r, bl = r;
                    foreach (var d in offs)
                    {
                        int xx = Mathf.Clamp(x + d.x, 0, w - 1), yy = Mathf.Clamp(y + d.y, 0, h - 1);
                        int i = (yy * w + xx) * 3;
                        if (erode) { if (img.P[i] < r) r = img.P[i]; if (img.P[i + 1] < g) g = img.P[i + 1]; if (img.P[i + 2] < bl) bl = img.P[i + 2]; }
                        else { if (img.P[i] > r) r = img.P[i]; if (img.P[i + 1] > g) g = img.P[i + 1]; if (img.P[i + 2] > bl) bl = img.P[i + 2]; }
                    }
                    int di = (y * w + x) * 3;
                    o.P[di] = r; o.P[di + 1] = g; o.P[di + 2] = bl;
                }
            return o;
        }

        static int[] Bayer(int n)
        {
            if (n == 2) return new[] { 0, 2, 3, 1 };
            var prev = Bayer(n / 2);
            int h = n / 2;
            var m = new int[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int q = (y / h) * 2 + (x / h);
                    int add = q == 0 ? 0 : q == 1 ? 2 : q == 2 ? 3 : 1;
                    m[y * n + x] = 4 * prev[(y % h) * h + (x % h)] + add;
                }
            return m;
        }

        /// <summary>Runs a chain of steps on a copy of the source.</summary>
        public static Img Run(Img source, IList<FilterStep> chain)
        {
            var img = source.Clone();
            foreach (var s in chain) img = Get(s.Id).Apply(img, s.Values);
            return img;
        }
    }
}
