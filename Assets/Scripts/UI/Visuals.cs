using System.Collections.Generic;
using PhotoMania.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PhotoMania.UI
{

    /// <summary>Bird profile picture tinted with the player's crayon color, sitting on a pastel disc.
    /// The disc lives in the scene / prefabs (Image "Avatar" with a RawImage child "Bird"); Recolor tints it.</summary>
    public static class PlayerAvatar
    {
        static Texture2D source;
        static Color32[] srcPx;
        static bool[] outside;
        static readonly Dictionary<int, Texture2D> cache = new Dictionary<int, Texture2D>();

        static void Prepare()
        {
            if (source != null) return;
            source = UIKit.LoadTexture("profile"); // Resources/UI/profile.jpeg (Read/Write enabled)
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

        public static void Recolor(RectTransform avatar, int colorIndex)
        {
            if (avatar == null) return;
            avatar.GetComponent<Image>().color = UIKit.Lighter(UIKit.Crayons[colorIndex].color, 0.7f);
            avatar.Find("Bird").GetComponent<RawImage>().texture = Tinted(colorIndex);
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
