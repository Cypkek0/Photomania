using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    /// <summary>One player row (lobby list / match sidebar). Prefabs: LobbyRow, SidebarRow.</summary>
    public class PlayerRow : MonoBehaviour
    {
        public Image body;
        public RectTransform avatar;
        public Text nameText;
        public Text scoreText;   // sidebar only
        public Text cross;       // sidebar only
        public Button kick;      // lobby only

        public void Set(PlayerInfo p, string label, Color bodyColor)
        {
            body.color = bodyColor;
            PlayerAvatar.Recolor(avatar, p.Color);
            nameText.text = label;
            if (scoreText != null) scoreText.text = Mathf.RoundToInt(p.Score).ToString();
            if (cross != null) cross.gameObject.SetActive(p.Out); // its Animator stamps it in on enable
        }
    }
}
