using System.Collections.Generic;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PhotoMania.UI
{
    /// <summary>
    /// Ben-Day dotted background from background.jpg. The image is split into a dot mask once,
    /// then drawn as a solid base color + tinted dots so the palette can glide to new colors.
    /// Dots drift softly toward the top right.
    /// </summary>
    public class DotBackground : MonoBehaviour
    {
        static readonly (Color baseC, Color dot)[] calm =
        {
            (new Color32(240, 150, 150, 255), new Color32(250, 240, 235, 255)),
            (new Color32(150, 200, 240, 255), new Color32(245, 250, 255, 255)),
            (new Color32(180, 225, 170, 255), new Color32(250, 255, 240, 255)),
            (new Color32(210, 175, 240, 255), new Color32(255, 245, 255, 255)),
            (new Color32(250, 205, 140, 255), new Color32(255, 250, 235, 255)),
            (new Color32(150, 220, 210, 255), new Color32(240, 255, 250, 255)),
        };
        static readonly (Color baseC, Color dot)[] vivid =
        {
            (new Color32(255, 70, 120, 255), new Color32(255, 225, 90, 255)),
            (new Color32(60, 120, 255, 255), new Color32(120, 255, 230, 255)),
            (new Color32(255, 110, 30, 255), new Color32(255, 240, 120, 255)),
            (new Color32(150, 50, 230, 255), new Color32(255, 140, 220, 255)),
            (new Color32(20, 190, 140, 255), new Color32(230, 255, 110, 255)),
            (new Color32(235, 40, 60, 255), new Color32(255, 200, 220, 255)),
        };

        Image baseImg;
        RawImage dots;
        Vector2 offset;
        float speed = 0.012f, targetSpeed = 0.012f;
        Color fromBase, fromDot, toBase, toDot;
        float blend = 1f;
        int lastPalette = -1;
        const float tileUnits = 520f;

        public static DotBackground Create(Transform canvas)
        {
            var rt = UIKit.Rect("Background", canvas);
            rt.Stretch();
            rt.SetAsFirstSibling();
            var bg = rt.gameObject.AddComponent<DotBackground>();
            bg.Build();
            return bg;
        }

        void Build()
        {
            baseImg = UIKit.Img(transform, null, Color.white, "Base");
            baseImg.rectTransform.Stretch();
            var dotsRt = UIKit.Rect("Dots", transform);
            dotsRt.Stretch();
            dots = dotsRt.gameObject.AddComponent<RawImage>();
            dots.raycastTarget = false;
            dots.texture = BuildMask();
            var p = calm[Random.Range(0, calm.Length)];
            toBase = fromBase = p.baseC; toDot = fromDot = p.dot;
            baseImg.color = toBase; dots.color = toDot;
            SetMood(0, true);
        }

        static Texture2D BuildMask()
        {
            var src = PhotoLibrary.LoadUiTexture("background.jpg", true);
            int w = src.width, h = src.height;
            var px = src.GetPixels32();
            // "whiteness" = darkest channel. Dots are near white, the base is a saturated color.
            float lo = 255, hi = 0;
            for (int i = 0; i < px.Length; i += 97)
            {
                float m = Mathf.Min(px[i].r, Mathf.Min(px[i].g, px[i].b));
                lo = Mathf.Min(lo, m); hi = Mathf.Max(hi, m);
            }
            var outPx = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                float m = Mathf.Min(px[i].r, Mathf.Min(px[i].g, px[i].b));
                byte a = (byte)(Mathf.Clamp01((m - lo) / Mathf.Max(1f, hi - lo) * 1.15f - 0.05f) * 255f);
                outPx[i] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(outPx);
            tex.Apply(true, true);
            Destroy(src);
            return tex;
        }

        /// <summary>mood 0 = calm/slow ... 3 = fast/vivid. Picks a new palette every call.</summary>
        public void SetMood(int mood, bool instant = false)
        {
            mood = Mathf.Clamp(mood, 0, 3);
            float vivT = mood / 3f;
            int idx;
            do { idx = Random.Range(0, calm.Length); } while (idx == lastPalette && calm.Length > 1);
            lastPalette = idx;
            var c = calm[idx]; var v = vivid[idx];
            fromBase = baseImg.color; fromDot = dots.color;
            toBase = Color.Lerp(c.baseC, v.baseC, vivT);
            toDot = Color.Lerp(c.dot, v.dot, vivT);
            targetSpeed = Mathf.Lerp(0.012f, 0.05f, vivT);
            blend = instant ? 1f : 0f;
            if (instant) { baseImg.color = toBase; dots.color = toDot; speed = targetSpeed; }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            speed = Mathf.Lerp(speed, targetSpeed, dt * 1.5f);
            offset -= new Vector2(1f, 1f) * speed * dt;
            if (blend < 1f)
            {
                blend = Mathf.Min(1f, blend + dt / 1.8f);
                float t = Ease.InOutCubic(blend);
                baseImg.color = Color.Lerp(fromBase, toBase, t);
                dots.color = Color.Lerp(fromDot, toDot, t);
            }
            var r = ((RectTransform)transform).rect;
            dots.uvRect = new Rect(offset.x % 1f, offset.y % 1f, r.width / tileUnits, r.height / tileUnits);
        }
    }

    /// <summary>A constant stream of chevrons drifting right (>>>>), on a pastel strip.</summary>
    public class ArrowStream : MonoBehaviour
    {
        RawImage raw;
        float off;
        public float speed = 0.35f;
        static Texture2D chevron;

        public static ArrowStream Create(Transform parent)
        {
            var panel = UIKit.Panel(parent, new Color32(255, 246, 200, 255), "Arrows", UIKit.Pill, 5);
            var inner = UIKit.Rect("Chevrons", panel);
            inner.Stretch(26, 26, 8, 8);
            var a = panel.gameObject.AddComponent<ArrowStream>();
            a.raw = inner.gameObject.AddComponent<RawImage>();
            a.raw.texture = Chevron();
            a.raw.color = UIKit.Ink;
            a.raw.raycastTarget = false;
            inner.gameObject.AddComponent<RectMask2D>();
            return a;
        }

        static Texture2D Chevron()
        {
            if (chevron != null) return chevron;
            const int w = 64, h = 64;
            chevron = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // chevron ">" : distance to two segments
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(SegDist(p, new Vector2(20, 10), new Vector2(42, 32)), SegDist(p, new Vector2(42, 32), new Vector2(20, 54)));
                    float a = Mathf.Clamp01(6.5f - d);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            chevron.SetPixels32(px);
            chevron.Apply(true, true);
            return chevron;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        void Update()
        {
            off -= Time.unscaledDeltaTime * speed;
            var r = raw.rectTransform.rect;
            float tiles = r.width / Mathf.Max(1f, r.height);
            raw.uvRect = new Rect(off % 1f, 0, tiles, 1);
        }
    }

    /// <summary>UI-space fireworks and confetti.</summary>
    public class Fireworks : MonoBehaviour
    {
        class Spark { public RectTransform rt; public Image img; public Vector2 v; public float life, max, spin; public bool confetti; }
        readonly List<Spark> sparks = new List<Spark>();
        readonly Stack<Spark> pool = new Stack<Spark>();
        RectTransform rt;

        public static Fireworks Create(Transform canvas)
        {
            var r = UIKit.Rect("Fireworks", canvas);
            r.Stretch();
            var f = r.gameObject.AddComponent<Fireworks>();
            f.rt = r;
            return f;
        }

        Spark Get()
        {
            if (pool.Count > 0) { var s = pool.Pop(); s.rt.gameObject.SetActive(true); return s; }
            var img = UIKit.Img(transform, UIKit.SolidCircle, Color.white, "Spark");
            return new Spark { rt = img.rectTransform, img = img };
        }

        public void Burst(Vector2 pos, int count = 60)
        {
            Color baseC = Color.HSVToRGB(Random.value, 0.65f, 1f);
            Color alt = Color.HSVToRGB(Random.value, 0.5f, 1f);
            for (int i = 0; i < count; i++)
            {
                var s = Get();
                float ang = Random.value * Mathf.PI * 2f;
                float spd = Random.Range(250f, 620f);
                s.v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd;
                s.max = s.life = Random.Range(0.9f, 1.6f);
                s.confetti = false;
                s.img.sprite = UIKit.SolidCircle;
                s.img.color = Random.value < 0.5f ? baseC : alt;
                float sz = Random.Range(10f, 20f);
                s.rt.sizeDelta = new Vector2(sz, sz);
                s.rt.anchorMin = s.rt.anchorMax = new Vector2(0.5f, 0.5f);
                s.rt.anchoredPosition = pos;
                sparks.Add(s);
            }
            Sfx.Boom();
        }

        public void Confetti(int count = 120)
        {
            var r = rt.rect;
            for (int i = 0; i < count; i++)
            {
                var s = Get();
                s.confetti = true;
                s.img.sprite = UIKit.Flat;
                s.img.color = Color.HSVToRGB(Random.value, 0.55f, 1f);
                s.rt.sizeDelta = new Vector2(Random.Range(12f, 22f), Random.Range(20f, 34f));
                s.rt.anchorMin = s.rt.anchorMax = new Vector2(0.5f, 0.5f);
                s.rt.anchoredPosition = new Vector2(Random.Range(-r.width / 2, r.width / 2), r.height / 2 + Random.Range(20f, 400f));
                s.v = new Vector2(Random.Range(-80f, 80f), Random.Range(-260f, -120f));
                s.spin = Random.Range(-360f, 360f);
                s.max = s.life = Random.Range(3f, 5f);
                sparks.Add(s);
            }
        }

        public void Show(float duration = 2.5f)
        {
            Tween.Run(ShowRoutine(duration));
        }

        System.Collections.IEnumerator ShowRoutine(float duration)
        {
            Confetti(140);
            var r = rt.rect;
            float t = 0;
            while (t < duration)
            {
                Burst(new Vector2(Random.Range(-r.width * 0.38f, r.width * 0.38f), Random.Range(-r.height * 0.1f, r.height * 0.35f)), Random.Range(45, 75));
                float wait = Random.Range(0.18f, 0.38f);
                t += wait;
                yield return new WaitForSecondsRealtime(wait);
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.life -= dt;
                if (s.life <= 0f)
                {
                    s.rt.gameObject.SetActive(false);
                    pool.Push(s);
                    sparks.RemoveAt(i);
                    continue;
                }
                if (s.confetti)
                {
                    s.v.x += Mathf.Sin(Time.unscaledTime * 3f + i) * 60f * dt;
                    s.rt.localRotation = Quaternion.Euler(0, 0, s.rt.localEulerAngles.z + s.spin * dt);
                }
                else
                {
                    s.v *= Mathf.Pow(0.12f, dt);
                    s.v.y -= 260f * dt;
                }
                s.rt.anchoredPosition += s.v * dt;
                var c = s.img.color; c.a = Mathf.Clamp01(s.life / (s.max * 0.4f)); s.img.color = c;
            }
        }
    }

    /// <summary>Bird profile picture tinted with the player's crayon color, sitting on a pastel disc.</summary>
    public static class PlayerAvatar
    {
        static Texture2D source;
        static Color32[] srcPx;
        static bool[] outside;
        static readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();

        static void Prepare()
        {
            if (source != null) return;
            source = PhotoLibrary.LoadUiTexture("profile.jpeg");
            srcPx = source.GetPixels32();
            int w = source.width, h = source.height;
            outside = new bool[w * h];
            // flood fill the white surroundings from the borders so only the bird gets tinted
            var q = new Queue<int>();
            void Seed(int x, int y) { int i = y * w + x; if (!outside[i] && Bright(srcPx[i])) { outside[i] = true; q.Enqueue(i); } }
            for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
            for (int y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(); int x = i % w, y = i / w;
                if (x > 0) Seed(x - 1, y);
                if (x < w - 1) Seed(x + 1, y);
                if (y > 0) Seed(x, y - 1);
                if (y < h - 1) Seed(x, y + 1);
            }
        }

        static bool Bright(Color32 c) => c.r + c.g + c.b > 3 * 150;

        public static Texture2D Tinted(int colorIndex)
        {
            colorIndex = Mathf.Clamp(colorIndex, 0, UIKit.Crayons.Length - 1);
            if (cache.TryGetValue(colorIndex, out var t) && t != null) return t;
            Prepare();
            Color tint = UIKit.Crayons[colorIndex].color;
            int w = source.width, h = source.height;
            var px = new Color32[srcPx.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var c = srcPx[i];
                float lum = (c.r + c.g + c.b) / (3f * 255f);
                if (outside[i]) { px[i] = new Color32(255, 255, 255, 0); continue; }
                // line art stays ink, the white body takes the crayon color
                Color col = Color.Lerp(UIKit.Ink, tint, Mathf.SmoothStep(0.15f, 0.85f, lum));
                px[i] = col;
            }
            // soften the cut-out edge
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            cache[colorIndex] = tex;
            return tex;
        }

        /// <summary>Round pastel badge with the bird inside.</summary>
        public static RectTransform Create(Transform parent, int colorIndex, float size)
        {
            var disc = UIKit.Img(parent, UIKit.Circle, UIKit.Lighter(UIKit.Crayons[Mathf.Clamp(colorIndex, 0, UIKit.Crayons.Length - 1)].color, 0.7f), "Avatar").rectTransform;
            disc.sizeDelta = new Vector2(size, size);
            disc.GetComponent<Image>().type = Image.Type.Simple; // a real circle, not a rounded square
            var birdRt = UIKit.Rect("Bird", disc);
            birdRt.Stretch(size * 0.14f, size * 0.12f, size * 0.14f, size * 0.16f);
            var raw = birdRt.gameObject.AddComponent<RawImage>();
            raw.texture = Tinted(colorIndex);
            raw.raycastTarget = false;
            return disc;
        }

        public static void Recolor(RectTransform avatar, int colorIndex)
        {
            if (avatar == null) return;
            avatar.GetComponent<Image>().color = UIKit.Lighter(UIKit.Crayons[colorIndex].color, 0.7f);
            avatar.Find("Bird").GetComponent<RawImage>().texture = Tinted(colorIndex);
        }
    }

    /// <summary>Whole-screen greytone via a URP global volume (used when a round is missed).</summary>
    public class GreyFade : MonoBehaviour
    {
        ColorAdjustments adj;
        float cur, target;

        public static GreyFade Create()
        {
            var go = new GameObject("GreyVolume");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 50;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var a = profile.Add<ColorAdjustments>(true);
            a.saturation.overrideState = true;
            a.postExposure.overrideState = true;
            // keep the pastels clean: no tonemapping / bloom / vignette from the project defaults
            var tm = profile.Add<Tonemapping>(true);
            tm.mode.overrideState = true; tm.mode.value = TonemappingMode.None;
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.overrideState = true; bloom.intensity.value = 0f;
            var vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true; vig.intensity.value = 0f;
            vol.profile = profile;
            var g = go.AddComponent<GreyFade>();
            g.adj = a;
            return g;
        }

        public void SetGrey(bool grey) => target = grey ? 1f : 0f;

        void Update()
        {
            cur = Mathf.MoveTowards(cur, target, Time.unscaledDeltaTime / 1.2f);
            adj.saturation.value = -100f * Ease.InOutCubic(cur);
            adj.postExposure.value = -0.35f * cur;
        }
    }

    /// <summary>Procedural little sounds so the game is not silent (no audio assets needed).</summary>
    public static class Sfx
    {
        static AudioSource src;
        static AudioClip click, pop, boom, tick, whoosh, sad;

        static AudioSource Src
        {
            get
            {
                if (src == null)
                {
                    var go = new GameObject("Sfx");
                    Object.DontDestroyOnLoad(go);
                    src = go.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                }
                return src;
            }
        }

        static AudioClip Make(string name, float dur, System.Func<float, float> f)
        {
            int rate = 44100, n = (int)(rate * dur);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = f(i / (float)rate) * 0.35f;
            var c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        static float Env(float t, float dur) => Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 6f / dur);

        public static void Click() => Play(click ??= Make("click", 0.08f, t => Mathf.Sin(2 * Mathf.PI * (900 - t * 4000) * t) * Env(t, 0.08f)), 0.6f);
        public static void Pop() => Play(pop ??= Make("pop", 0.12f, t => Mathf.Sin(2 * Mathf.PI * (300 + t * 3000) * t) * Env(t, 0.12f)), 0.7f);
        public static void Tick() => Play(tick ??= Make("tick", 0.05f, t => Mathf.Sin(2 * Mathf.PI * 1500 * t) * Env(t, 0.05f)), 0.4f);
        public static void Whoosh() => Play(whoosh ??= Make("whoosh", 0.35f, t => (Random.value * 2 - 1) * Mathf.Sin(Mathf.PI * t / 0.35f) * 0.5f), 0.5f);
        public static void Boom() => Play(boom ??= Make("boom", 0.5f, t => ((Random.value * 2 - 1) * 0.7f + Mathf.Sin(2 * Mathf.PI * 70 * t)) * Env(t, 0.5f)), 0.25f);
        public static void Sad() => Play(sad ??= Make("sad", 0.9f, t => Mathf.Sin(2 * Mathf.PI * (330 - t * 140) * t) * Env(t, 0.9f)), 0.6f);

        static void Play(AudioClip c, float vol) { if (c != null) Src.PlayOneShot(c, vol); }
    }
}
