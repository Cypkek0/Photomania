using System;
using UnityEngine;

namespace PhotoMania.Core
{
    /// <summary>Simple CPU RGB image, channels interleaved, values 0..255 as floats.</summary>
    public sealed class Img
    {
        public int W, H;
        public float[] P;

        public Img(int w, int h)
        {
            W = w; H = h; P = new float[w * h * 3];
        }

        public Img Clone()
        {
            var c = new Img(W, H);
            Buffer.BlockCopy(P, 0, c.P, 0, P.Length * sizeof(float));
            return c;
        }

        public static float Lum(float r, float g, float b) => 0.299f * r + 0.587f * g + 0.114f * b;

        public static float Clamp(float v) => v < 0f ? 0f : (v > 255f ? 255f : v);

        public void ClampAll()
        {
            var p = P;
            for (int i = 0; i < p.Length; i++)
            {
                float v = p[i];
                p[i] = v < 0f ? 0f : (v > 255f ? 255f : v);
            }
        }

        /// <summary>Builds an Img from a texture, downscaled so the longest side is at most maxSide.</summary>
        public static Img FromTexture(Texture2D tex, int maxSide)
        {
            int sw = tex.width, sh = tex.height;
            float scale = Mathf.Min(1f, (float)maxSide / Mathf.Max(sw, sh));
            int w = Mathf.Max(1, Mathf.RoundToInt(sw * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(sh * scale));
            var src = tex.GetPixels32();
            var img = new Img(w, h);
            // Box-filter downsample (area average) for a clean small image.
            float fx = (float)sw / w, fy = (float)sh / h;
            for (int y = 0; y < h; y++)
            {
                int y0 = (int)(y * fy), y1 = Mathf.Max(y0 + 1, Mathf.Min(sh, (int)((y + 1) * fy)));
                for (int x = 0; x < w; x++)
                {
                    int x0 = (int)(x * fx), x1 = Mathf.Max(x0 + 1, Mathf.Min(sw, (int)((x + 1) * fx)));
                    float r = 0, g = 0, b = 0; int n = 0;
                    for (int yy = y0; yy < y1; yy += 1)
                    {
                        int row = yy * sw;
                        for (int xx = x0; xx < x1; xx += 1)
                        {
                            var c = src[row + xx];
                            // Treat transparency as white so PNG drawings look as intended.
                            float a = c.a / 255f;
                            r += c.r * a + 255f * (1 - a);
                            g += c.g * a + 255f * (1 - a);
                            b += c.b * a + 255f * (1 - a);
                            n++;
                        }
                    }
                    int i = (y * w + x) * 3;
                    img.P[i] = r / n; img.P[i + 1] = g / n; img.P[i + 2] = b / n;
                }
            }
            return img;
        }

        public Color32[] ToColors32()
        {
            var cols = new Color32[W * H];
            for (int i = 0, j = 0; i < cols.Length; i++, j += 3)
            {
                cols[i] = new Color32((byte)Clamp(P[j] + 0.5f), (byte)Clamp(P[j + 1] + 0.5f), (byte)Clamp(P[j + 2] + 0.5f), 255);
            }
            return cols;
        }

        /// <summary>Writes into tex (recreating it if the size changed). Returns the texture in use.</summary>
        public Texture2D WriteTo(Texture2D tex)
        {
            if (tex == null || tex.width != W || tex.height != H)
            {
                if (tex != null) UnityEngine.Object.Destroy(tex);
                tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            }
            tex.SetPixels32(ToColors32());
            tex.Apply(false);
            return tex;
        }

        /// <summary>Accuracy = 1 - mean(|a-b|)/255, clamped at 0. Different sizes are compared on normalized coordinates.</summary>
        public static float Accuracy(Img player, Img target)
        {
            double sum = 0;
            int w = target.W, h = target.H;
            bool same = player.W == w && player.H == h;
            for (int y = 0; y < h; y++)
            {
                int py = same ? y : Mathf.Min(player.H - 1, (int)((y + 0.5f) / h * player.H));
                for (int x = 0; x < w; x++)
                {
                    int px = same ? x : Mathf.Min(player.W - 1, (int)((x + 0.5f) / w * player.W));
                    int ti = (y * w + x) * 3, pi = (py * player.W + px) * 3;
                    sum += Math.Abs(player.P[pi] - target.P[ti]) + Math.Abs(player.P[pi + 1] - target.P[ti + 1]) + Math.Abs(player.P[pi + 2] - target.P[ti + 2]);
                }
            }
            double mean = sum / (w * h * 3.0);
            return Mathf.Max(0f, (float)(1.0 - mean / 255.0));
        }
    }
}
