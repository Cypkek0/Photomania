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

        void Awake()
        {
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
        }

        void Pick(int idx)
        {
            Settings.Color = idx;
            Refresh(idx);
            Sfx.Pop();
            Tween.Scale(avatar, 1.15f, 0.1f, Ease.OutBack, () => Tween.Scale(avatar, 1f, 0.25f, Ease.OutBack, null, true), true);
        }

        void Refresh(int idx)
        {
            PlayerAvatar.Recolor(avatar, idx);
            colorName.text = UIKit.Crayons[idx].name;
            for (int k = 0; k < swatches.Length; k++) swatches[k].GetComponent<Bouncy>().SetRest(k == idx ? 1.18f : 1f);
        }
    }
}
