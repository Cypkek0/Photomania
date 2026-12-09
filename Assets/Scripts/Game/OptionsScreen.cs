using PhotoMania.Core;
using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    // ---------------------------------------------------------------------- options
    public class OptionsScreen : UIScreen
    {
        public RectTransform avatar;
        public InputField nameInput;
        public Text colorName;
        public Button[] swatches;
        public Button back;

        [Header("My photos")]
        public Button includeDefaults;   // checkbox: the stock photos from StreamingAssets/Photos
        public Text includeCheck;        // its ✓
        public Button addPhoto, openFolder;
        public Text photoInfo;
        public RawImage[] thumbs;
        readonly System.Collections.Generic.List<Texture2D> thumbTex = new System.Collections.Generic.List<Texture2D>();

        void Awake()
        {
            addPhoto.onClick.AddListener(AddPhotos);
            openFolder.onClick.AddListener(PhotoLibrary.OpenUserFolder);
            includeDefaults.onClick.AddListener(() =>
            {
                PhotoLibrary.IncludeBuiltIn = !PhotoLibrary.IncludeBuiltIn;
                Sfx.Pop();
                RefreshPhotos(null);
            });
            nameInput.onEndEdit.AddListener(v => { if (!string.IsNullOrWhiteSpace(v)) Settings.Name = v; });
            for (int i = 0; i < swatches.Length; i++)
            {
                int idx = i;
                swatches[i].onClick.AddListener(() => Pick(idx));
            }
            back.onClick.AddListener(() =>
            {
                if (!string.IsNullOrWhiteSpace(nameInput.text)) Settings.Name = nameInput.text;
                App.ShowMenu();
            });
        }

        public override void OnShow()
        {
            nameInput.text = Settings.Name;
            Refresh(Settings.Color);
            PhotoLibrary.Refresh();   // photos may have been dropped into the folder by hand
            RefreshPhotos(null);
        }

        void OnApplicationFocus(bool focus)
        {
            // back from Explorer / Finder: pick up photos copied into the folder
            if (focus && gameObject.activeInHierarchy) { PhotoLibrary.Refresh(); RefreshPhotos(null); }
        }

        /// <summary>System "Open files" dialog (several photos at once); copies the picks into the player's photo folder.</summary>
        void AddPhotos()
        {
            var files = FileDialog.OpenPhotos();
            if (files == null) { PhotoLibrary.OpenUserFolder(); RefreshPhotos("Copy your photos into the folder that just opened"); return; }
            if (files.Length == 0) return;   // cancelled
            int ok = 0; string lastError = null, lastName = null;
            foreach (var f in files)
            {
                string added = PhotoLibrary.AddUserPhoto(f, out var error);
                if (added != null) { ok++; lastName = added.Substring(PhotoLibrary.UserPrefix.Length); }
                else lastError = System.IO.Path.GetFileName(f) + ": " + error;
            }
            if (ok > 0) Sfx.Pop();
            string msg = ok == 1 ? "Added " + lastName : ok > 1 ? $"Added {ok} photos" : null;
            if (lastError != null) msg = (msg == null ? "" : msg + "  ·  ") + lastError;
            RefreshPhotos(msg);
        }

        /// <summary>Checkbox, count + thumbnails of the newest own photos; message (if any) goes on the second line.</summary>
        void RefreshPhotos(string message)
        {
            var mine = PhotoLibrary.UserNames;
            bool defaults = PhotoLibrary.IncludeBuiltIn;
            includeCheck.enabled = defaults;
            string pool = mine.Length == 0
                ? (defaults ? "Playing with the default photos" : "No photos of your own yet, so the default ones are used")
                : $"{mine.Length} photo{(mine.Length == 1 ? "" : "s")} of your own" + (defaults ? " + the default ones" : " only");
            photoInfo.text = pool + (string.IsNullOrEmpty(message) ? "" : "\n" + message);
            foreach (var t in thumbTex) Destroy(t);
            thumbTex.Clear();
            for (int i = 0; i < thumbs.Length; i++)
            {
                int k = mine.Length - 1 - i;   // newest first (names sort by file name, close enough)
                bool on = k >= 0;
                thumbs[i].transform.parent.gameObject.SetActive(on);   // the thumb's frame
                if (!on) continue;
                var tex = PhotoLibrary.Load(mine[k]).WriteTo(null);
                thumbTex.Add(tex);
                thumbs[i].texture = tex;
                // square thumbnail: crop the middle of the photo
                float a = (float)tex.width / tex.height;
                thumbs[i].uvRect = a >= 1f ? new Rect((1f - 1f / a) / 2f, 0f, 1f / a, 1f) : new Rect(0f, (1f - a) / 2f, 1f, a);
            }
        }

        void Pick(int idx)
        {
            Settings.Color = idx;
            Refresh(idx);
            Sfx.Pop();
            avatar.Trigger("Pulse");
        }

        const float SwatchSize = 86f, ChosenSize = 102f;

        void Refresh(int idx)
        {
            PlayerAvatar.Recolor(avatar, idx);
            colorName.text = UIKit.Crayons[idx].name;
            // the chosen swatch is a bit bigger (size, not scale: the button's Animator owns the scale)
            for (int k = 0; k < swatches.Length; k++)
            {
                float s = k == idx ? ChosenSize : SwatchSize;
                ((RectTransform)swatches[k].transform).sizeDelta = new Vector2(s, s);
            }
        }
    }
}
