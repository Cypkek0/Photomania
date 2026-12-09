using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;

namespace PhotoMania.Game
{
    /// <summary>Entry point. Every screen already sits in the scene (under Canvas/Screens); this switches between them.</summary>
    public class GameApp : MonoBehaviour
    {
        static GameApp inst;
        /// <summary>The running app. Falls back to a scene lookup if the static got reset (e.g. editor domain reload).</summary>
        public static GameApp I => inst != null ? inst : (inst = FindAnyObjectByType<GameApp>());

        [Header("Tuning")]
        [Tooltip("Accuracy needed to clear a round (0..1). Rounds above 10 add 1% each.")]
        [Range(0.3f, 0.99f)] public float requiredAccuracy = 0.75f;

        [Header("Scene")]
        [Tooltip("Font for UI built at runtime (filter tiles).")]
        public Font font;
        public Font iconFont;   // bundled symbol font for ⚙ ✕ ▶ ★ ... (macOS has no Segoe UI Symbol)
        public Canvas canvas;
        public DotBackground background;
        public Fireworks fireworks;
        [Tooltip("Animator on GreyVolume (Grey.controller): fades the whole screen to grey when a round is missed.")]
        public Animator grey;

        [Header("Screens")]
        public NameEntryScreen nameEntry;
        public MenuScreen menu;
        public OptionsScreen options;
        public MultiplayerScreen multiplayer;
        public LobbyScreen lobby;
        public MatchScreen match;

        public DotBackground Background => background;
        public Fireworks Fireworks => fireworks;
        public void SetGrey(bool on) { if (grey != null) grey.SetBool("Grey", on); }

        UIScreen current;

        void Awake()
        {
            if (inst != null && inst != this) { Destroy(gameObject); return; }
            inst = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true; // multiplayer clocks must keep running when the window loses focus
            Time.timeScale = 1f;
            foreach (var s in new UIScreen[] { nameEntry, menu, options, multiplayer, lobby, match }) s.gameObject.SetActive(false);
            if (Settings.HasName) ShowMenu(); else ShowNameEntry(true);
        }

        void Update()
        {
            Session.Current?.Tick();
        }

        void OnApplicationQuit()
        {
            PlayerPrefs.Save();
            Session.Current?.Leave();
        }

        /// <summary>Hides the current screen and shows the next one (its Animator plays Screen_Show on enable).</summary>
        void Show(UIScreen next)
        {
            if (current != null && current != next) { current.OnHide(); current.gameObject.SetActive(false); }
            current = next;
            next.gameObject.SetActive(true);
            next.OnShow();
        }

        // ------------------------------------------------------------------ navigation
        public void ShowNameEntry(bool firstTime) { nameEntry.Setup(firstTime); Show(nameEntry); }

        public void ShowMenu()
        {
            SetGrey(false);
            Time.timeScale = 1f;
            Show(menu);
        }

        public void ShowOptions() => Show(options);

        public void ShowMultiplayer(string message = null) { multiplayer.Setup(message); Show(multiplayer); }

        public void StartSingleplayer() { Show(match); match.Begin(null); }

        public void HostGame()
        {
            var s = Session.Host(Settings.Name, Settings.Color, out var err);
            if (s == null) { ShowMultiplayer(err); return; }
            s.BaseRequired = requiredAccuracy;
            ShowLobby(s);
        }

        public void JoinGame(string code)
        {
            var s = Session.Join(code, Settings.Name, Settings.Color, out var err);
            if (s == null) { ShowMultiplayer(err); return; }
            ShowLobby(s);
        }

        public void ShowLobby(Session s)
        {
            lobby.Setup(s);
            s.Started_ += () => StartMultiplayer(s);
            s.Ended += reason => ShowMultiplayer(reason);
            Show(lobby);
        }

        void StartMultiplayer(Session s) { Show(match); match.Begin(s); }

        public void QuitGame()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
