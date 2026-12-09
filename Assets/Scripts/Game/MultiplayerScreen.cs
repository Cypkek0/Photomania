using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    // ---------------------------------------------------------------------- multiplayer: host or join
    public class MultiplayerScreen : UIScreen
    {
        public Button host, join, back;
        public InputField codeInput;
        public Text hint;
        string defaultHint;
        Color defaultHintColor;

        void Awake()
        {
            defaultHint = hint.text;
            defaultHintColor = hint.color;
            host.onClick.AddListener(() => App.HostGame());
            join.onClick.AddListener(() => App.JoinGame(codeInput.text));
            codeInput.onSubmit.AddListener(_ => App.JoinGame(codeInput.text));
            back.onClick.AddListener(() => App.ShowMenu());
        }

        public void Setup(string message)
        {
            if (defaultHint == null) { defaultHint = hint.text; defaultHintColor = hint.color; }
            hint.text = message ?? defaultHint;
            hint.color = message != null ? new Color32(200, 40, 60, 255) : defaultHintColor;
        }
    }
}
