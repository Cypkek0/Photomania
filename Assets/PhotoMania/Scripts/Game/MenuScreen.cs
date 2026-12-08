using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    // ---------------------------------------------------------------------- main menu
    public class MenuScreen : UIScreen
    {
        public Button singleplayer, multiplayer, options, quit;
        public RectTransform avatar;
        public Text playerName;
        public Text highScore;

        void Awake()
        {
            singleplayer.onClick.AddListener(() => App.StartSingleplayer());
            multiplayer.onClick.AddListener(() => App.ShowMultiplayer());
            options.onClick.AddListener(() => App.ShowOptions());
            quit.onClick.AddListener(() => App.QuitGame());
        }

        public override void OnShow()
        {
            PlayerAvatar.Recolor(avatar, Settings.Color);
            playerName.text = Settings.Name;
            highScore.text = Settings.HighScore.ToString();
        }
    }
}
