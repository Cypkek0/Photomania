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
            var buttons = new[] { singleplayer, multiplayer, options, quit };
            for (int i = 0; i < buttons.Length; i++)
            {
                var rt = buttons[i].transform;
                rt.localScale = Vector3.zero;
                Tween.Scale(rt, 1f, 0.45f, Ease.OutBack, null, true, 0.08f * i + 0.1f);
            }
        }
    }
}
