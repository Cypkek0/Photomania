using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    // ---------------------------------------------------------------------- lobby
    public class LobbyScreen : UIScreen
    {
        public Text code;
        public RectTransform list;
        public Text status;
        public Button start, leave;
        public PlayerRow rowPrefab;
        Session session;

        void Awake()
        {
            start.onClick.AddListener(() => session?.StartMatch());
            leave.onClick.AddListener(() => { session?.Leave(); App.ShowMultiplayer(); });
        }

        public void Setup(Session s)
        {
            session = s;
            code.text = "Code: " + s.Code;
            start.gameObject.SetActive(s.IsHost);
            var lp = ((RectTransform)leave.transform).anchoredPosition;
            ((RectTransform)leave.transform).anchoredPosition = new Vector2(s.IsHost ? -200 : 0, lp.y);
            s.LobbyChanged += () => { if (session == s) Refresh(); };
            Refresh();
        }

        void Refresh()
        {
            var s = session;
            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
            for (int i = 0; i < s.Players.Count; i++)
            {
                var p = s.Players[i];
                int col = i % 2, row = i / 2;
                var r = Instantiate(rowPrefab, list);
                UIKit.ApplyFont(r.gameObject);
                var rt = (RectTransform)r.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(col == 0 ? 0.25f : 0.75f, 1);
                rt.anchoredPosition = new Vector2(0, -70 - row * 145);
                r.Set(p, p.Name + (p.Id == 0 ? " (host)" : "") + (p.Id == s.LocalId ? " · you" : ""),
                      UIKit.Pastels[(p.Color + 3) % UIKit.Pastels.Length]);
                bool canKick = s.IsHost && p.Id != 0;
                r.kick.gameObject.SetActive(canKick);
                if (canKick) { int id = p.Id; r.kick.onClick.AddListener(() => s.KickPlayer(id)); }
                rt.localScale = Vector3.zero;
                Tween.Scale(rt, 1f, 0.35f, Ease.OutBack, null, true, i * 0.04f);
            }
            status.text = s.IsHost
                ? $"{s.Players.Count}/{Session.MaxPlayers} players  ·  press Start when everyone is in"
                : (s.LocalId < 0 ? "Connecting..." : $"{s.Players.Count}/{Session.MaxPlayers} players  ·  waiting for the host");
        }
    }
}
