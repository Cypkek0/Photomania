using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    // ---------------------------------------------------------------------- name prompt
    public class NameEntryScreen : UIScreen
    {
        public Text title;
        public InputField input;
        public Button ok;

        void Awake()
        {
            ok.onClick.AddListener(Submit);
            input.onSubmit.AddListener(_ => Submit());
        }

        public void Setup(bool firstTime)
        {
            title.text = firstTime ? "Hi there! What's your name?" : "Your name";
            input.text = firstTime ? "" : Settings.Name;
        }

        public override void OnShow() => input.ActivateInputField();

        void Submit()
        {
            string n = input.text.Trim();
            if (n.Length == 0) { Tween.Scale(input.transform, 1.1f, 0.1f, Ease.OutBack, () => Tween.Scale(input.transform, 1f, 0.2f), true); return; }
            Settings.Name = n;
            App.ShowMenu();
        }
    }
}
