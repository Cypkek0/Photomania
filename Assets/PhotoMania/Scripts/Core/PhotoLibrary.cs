using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PhotoMania.Core
{
    /// <summary>Round photos live in StreamingAssets/Photos. Multiplayer only sends the file name.</summary>
    public static class PhotoLibrary
    {
        public const int WorkSize = 480;
        static string[] names;
        static readonly Dictionary<string, Img> cache = new Dictionary<string, Img>();

        public static string Folder => Path.Combine(Application.streamingAssetsPath, "Photos");

        public static string[] Names
        {
            get
            {
                if (names == null)
                {
                    names = Directory.Exists(Folder)
                        ? Directory.GetFiles(Folder)
                            .Where(f => f.EndsWith(".jpg", System.StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpeg", System.StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                            .Select(Path.GetFileName).OrderBy(n => n).ToArray()
                        : new string[0];
                }
                return names;
            }
        }

        public static Img Load(string name)
        {
            if (cache.TryGetValue(name, out var img)) return img;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            string path = Path.Combine(Folder, name);
            if (!File.Exists(path) || !tex.LoadImage(File.ReadAllBytes(path)))
            {
                Debug.LogWarning($"PhotoMania: could not load photo {name}");
                img = new Img(64, 64);
                for (int i = 0; i < img.P.Length; i++) img.P[i] = 128;
            }
            else img = Img.FromTexture(tex, WorkSize);
            Object.Destroy(tex);
            cache[name] = img;
            return img;
        }

        public static Texture2D LoadUiTexture(string file, bool repeat = false)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "UI", file);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (File.Exists(path)) tex.LoadImage(File.ReadAllBytes(path));
            tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            return tex;
        }
    }
}
