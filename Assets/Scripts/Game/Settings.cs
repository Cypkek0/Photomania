using UnityEngine;

namespace PhotoMania.Game
{
    /// <summary>Player settings, saved instantly so quitting never loses them.</summary>
    public static class Settings
    {
        const string KName = "pm_name", KColor = "pm_color", KBest = "pm_best", KBestRound = "pm_best_round";

        // Name and colour are read from PlayerPrefs once and then kept in memory, so two copies of the game
        // running on one PC (they share PlayerPrefs) keep their own player instead of following each other.
        static string name;
        static int color = -1;

        public static bool HasName => (PlayerPrefs.HasKey(KName) && !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(KName)));

        public static string Name
        {
            get { if (name == null) name = PlayerPrefs.GetString(KName, "Player"); return name; }
            set { name = string.IsNullOrWhiteSpace(value) ? "Player" : value.Trim(); PlayerPrefs.SetString(KName, name); PlayerPrefs.Save(); }
        }

        public static int Color
        {
            get { if (color < 0) color = PlayerPrefs.GetInt(KColor, 5); return Mathf.Clamp(color, 0, UI.UIKit.Crayons.Length - 1); }
            set { color = value; PlayerPrefs.SetInt(KColor, value); PlayerPrefs.Save(); }
        }

        /// <summary>Drop the in-memory copy (editor play sessions start fresh).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() { name = null; color = -1; }

        public static int HighScore
        {
            get => PlayerPrefs.GetInt(KBest, 0);
            set { PlayerPrefs.SetInt(KBest, value); PlayerPrefs.Save(); }
        }

        public static int BestRound
        {
            get => PlayerPrefs.GetInt(KBestRound, 0);
            set { PlayerPrefs.SetInt(KBestRound, value); PlayerPrefs.Save(); }
        }
    }
}
