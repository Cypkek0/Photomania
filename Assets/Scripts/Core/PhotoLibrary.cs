using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PhotoMania.Core
{
    /// <summary>
    /// Round photos. Built-in ones live in StreamingAssets/Photos; the player's own ones (added in Options)
    /// are copied to persistentDataPath/Photos and listed as "my/&lt;file&gt;". Photos that came over the network
    /// are kept in memory only (Register). In multiplayer the host sends every round's photo as JPG bytes,
    /// so peers never need the same files.
    /// </summary>
    public static class PhotoLibrary
    {
        public const int WorkSize = 480;
        public const string UserPrefix = "my/";
        public const int MaxSourceBytes = 40 * 1024 * 1024;
        static string[] builtIn, user;
        static readonly Dictionary<string, Img> cache = new Dictionary<string, Img>();

        public static string Folder => Path.Combine(Application.streamingAssetsPath, "Photos");
        public static string UserFolder => Path.Combine(Application.persistentDataPath, "Photos");

        public static bool IsImageFile(string f) =>
            f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

        static string[] List(string folder) =>
            Directory.Exists(folder) ? Directory.GetFiles(folder).Where(IsImageFile).Select(Path.GetFileName).OrderBy(n => n).ToArray() : new string[0];

        public static string[] BuiltInNames => builtIn ??= List(Folder);
        public static string[] UserNames => user ??= List(UserFolder).Select(n => UserPrefix + n).ToArray();

        const string KIncludeBuiltIn = "pm_include_defaults";

        /// <summary>Options checkbox "Include default photos". Off = rounds use only the player's own photos.</summary>
        public static bool IncludeBuiltIn
        {
            get => PlayerPrefs.GetInt(KIncludeBuiltIn, 1) != 0;
            set { PlayerPrefs.SetInt(KIncludeBuiltIn, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>True when the defaults are switched off but there is nothing of the player's own to play with.</summary>
        public static bool UsingFallback => !IncludeBuiltIn && UserNames.Length == 0;

        /// <summary>Every photo a round can use: the defaults (if included) plus the player's own.</summary>
        public static string[] Names => Pool(null);

        /// <summary>Round pool plus extra names (multiplayer: photos other players shared). Never empty: with the
        /// defaults off and no photos of anyone's own, the defaults are used anyway.</summary>
        public static string[] Pool(IEnumerable<string> extra)
        {
            var list = (IncludeBuiltIn ? BuiltInNames : new string[0]).Concat(UserNames);
            if (extra != null) list = list.Concat(extra);
            var arr = list.ToArray();
            return arr.Length > 0 ? arr : BuiltInNames;
        }

        /// <summary>Forget the file lists (after adding or removing photos).</summary>
        public static void Refresh() { builtIn = null; user = null; }

        static string PathOf(string name) =>
            name.StartsWith(UserPrefix) ? Path.Combine(UserFolder, name.Substring(UserPrefix.Length)) : Path.Combine(Folder, name);

        public static Img Load(string name)
        {
            if (cache.TryGetValue(name, out var img)) return img;
            string path = PathOf(name);
            img = File.Exists(path) ? Decode(File.ReadAllBytes(path)) : null;
            if (img == null)
            {
                Debug.LogWarning($"PhotoMania: could not load photo {name}");
                img = new Img(64, 64);
                for (int i = 0; i < img.P.Length; i++) img.P[i] = 128;
            }
            cache[name] = img;
            return img;
        }

        /// <summary>Puts an image under a name (photos received over the network).</summary>
        public static void Register(string name, Img img) => cache[name] = img;

        // ---------------- the player's own photos ----------------

        /// <summary>Copies an image file into the player's photo folder. Returns the new photo's name, or null + error.</summary>
        public static string AddUserPhoto(string sourcePath, out string error)
        {
            error = null;
            sourcePath = (sourcePath ?? "").Trim().Trim('"', '\'');
            if (sourcePath.StartsWith("file://")) sourcePath = Uri.UnescapeDataString(new Uri(sourcePath).LocalPath);
            if (sourcePath.Length == 0) { error = "Paste the path of a photo first."; return null; }
            if (!File.Exists(sourcePath)) { error = "No file at that path."; return null; }
            if (!IsImageFile(sourcePath)) { error = "Only .jpg, .jpeg and .png photos."; return null; }
            if (new FileInfo(sourcePath).Length > MaxSourceBytes) { error = "That photo is too big (max 40 MB)."; return null; }
            byte[] bytes;
            try { bytes = File.ReadAllBytes(sourcePath); } catch (Exception) { error = "Could not read that file."; return null; }
            var img = Decode(bytes);
            if (img == null) { error = "That file is not a photo Unity can read."; return null; }

            Directory.CreateDirectory(UserFolder);
            string baseName = Path.GetFileNameWithoutExtension(sourcePath), ext = Path.GetExtension(sourcePath).ToLowerInvariant();
            string file = baseName + ext;
            for (int k = 2; File.Exists(Path.Combine(UserFolder, file)); k++) file = $"{baseName} ({k}){ext}";
            File.WriteAllBytes(Path.Combine(UserFolder, file), bytes);
            Refresh();
            string name = UserPrefix + file;
            cache[name] = img;
            return name;
        }

        public static void RemoveUserPhoto(string name)
        {
            if (!name.StartsWith(UserPrefix)) return;
            try { File.Delete(PathOf(name)); } catch (Exception) { }
            cache.Remove(name);
            Refresh();
        }

        /// <summary>Opens the player's photo folder in Explorer / Finder (photos can also be dropped in there).</summary>
        public static void OpenUserFolder()
        {
            Directory.CreateDirectory(UserFolder);
            Application.OpenURL(new Uri(UserFolder).AbsoluteUri);
        }

        // ---------------- encoding ----------------

        /// <summary>Any jpg/png bytes to a work-size Img, or null.</summary>
        public static Img Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try { return tex.LoadImage(bytes) ? Img.FromTexture(tex, WorkSize) : null; }
            finally { UnityEngine.Object.Destroy(tex); }
        }

        /// <summary>Work-size Img to JPG bytes (what goes over the network).</summary>
        public static byte[] EncodeJpg(Img img, int quality = 90)
        {
            var tex = img.WriteTo(null);
            try { return tex.EncodeToJPG(quality); }
            finally { UnityEngine.Object.Destroy(tex); }
        }

        public static string ToBase64(Img img) => Convert.ToBase64String(EncodeJpg(img));

        public static Img FromBase64(string b64)
        {
            if (string.IsNullOrEmpty(b64)) return null;
            try { return Decode(Convert.FromBase64String(b64)); } catch (FormatException) { return null; }
        }
    }
}
