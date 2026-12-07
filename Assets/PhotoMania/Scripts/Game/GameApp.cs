using System.Linq;
using PhotoMania.Core;
using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    /// <summary>Entry point: builds camera, canvas, background and drives the menu screens.</summary>
    public class GameApp : MonoBehaviour
    {
        public static GameApp I { get; private set; }

        [Header("Tuning")]
        [Tooltip("Accuracy needed to clear a round (0..1). Rounds above 10 add 1% each.")]
        [Range(0.3f, 0.99f)] public float requiredAccuracy = 0.75f;

        public Canvas Canvas { get; private set; }
        public RectTransform CanvasRt { get; private set; }
        public RectTransform ScreenRoot { get; private set; }
        public RectTransform OverlayRoot { get; private set; }
        public DotBackground Background { get; private set; }
        public Fireworks Fireworks { get; private set; }
        public GreyFade Grey { get; private set; }
        public Camera Cam { get; private set; }

        Texture2D logoTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (FindAnyObjectByType<GameApp>() == null) new GameObject("PhotoMania").AddComponent<GameApp>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true; // multiplayer clocks must keep running when the window loses focus
            Time.timeScale = 1f;
            BuildScene();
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

        // ------------------------------------------------------------------
        void BuildScene()
        {
            Cam = Camera.main;
            if (Cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                Cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.95f, 0.6f, 0.6f);
            Cam.orthographic = true;
            Cam.transform.position = new Vector3(0, 0, -10);
            var urp = Cam.GetUniversalAdditionalCameraData();
            if (urp != null) { urp.renderPostProcessing = true; urp.antialiasing = AntialiasingMode.None; }

            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Cam;
            Canvas.planeDistance = 5;
            Canvas.pixelPerfect = false;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;
            canvasGo.AddComponent<GraphicRaycaster>();
            CanvasRt = (RectTransform)canvasGo.transform;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            Background = DotBackground.Create(CanvasRt);
            ScreenRoot = UIKit.Rect("Screens", CanvasRt); ScreenRoot.Stretch();
            OverlayRoot = UIKit.Rect("Overlay", CanvasRt); OverlayRoot.Stretch();
            Fireworks = Fireworks.Create(CanvasRt);
            Grey = GreyFade.Create();
            logoTex = PhotoLibrary.LoadUiTexture("logo.png");
        }

        /// <summary>Clears the screen area and returns a fresh root that pops in.</summary>
        public RectTransform NewScreen(string name)
        {
            UIKit.Clear(ScreenRoot);
            UIKit.Clear(OverlayRoot);
            var root = UIKit.Rect(name, ScreenRoot);
            root.Stretch();
            var cg = root.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0;
            root.localScale = new Vector3(0.96f, 0.96f, 1);
            Tween.Fade(cg, 1f, 0.25f, null, true);
            Tween.Scale(root, 1f, 0.35f, Ease.OutBack, null, true);
            return root;
        }

        /// <summary>The logo on its own pastel badge. The empty area of logo.png is cropped away.</summary>
        public RectTransform Logo(Transform parent, float width)
        {
            float h = width / 1.6f;
            var panel = UIKit.Panel(parent, new Color32(255, 247, 214, 255), "Logo", UIKit.Rounded, 8);
            panel.sizeDelta = new Vector2(width, h);
            var img = UIKit.Rect("LogoImage", panel);
            img.Stretch(width * 0.06f, width * 0.06f, h * 0.08f, h * 0.08f);
            var raw = img.gameObject.AddComponent<RawImage>();
            raw.texture = logoTex;
            raw.uvRect = new Rect(0.12f, 0.27f, 0.76f, 0.51f);
            raw.raycastTarget = false;
            return panel;
        }

        // ------------------------------------------------------------------
        public void ShowNameEntry(bool firstTime)
        {
            var root = NewScreen("NameEntry");
            var logo = Logo(root, 560); logo.Place(new Vector2(0.5f, 1f), new Vector2(0, -230), logo.sizeDelta);
            logo.gameObject.AddComponent<Wobble>();
            var card = UIKit.Panel(root, UIKit.Pastels[5], "Card");
            card.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(820, 420));
            var title = UIKit.Label(card, firstTime ? "Hi there! What's your name?" : "Your name", 52, UIKit.Ink);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -75), new Vector2(760, 90));
            var input = UIKit.Input(card, firstTime ? "" : Settings.Name, "Type your name...");
            ((RectTransform)input.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(600, 96));
            var ok = UIKit.Button(card, "Let's go!", UIKit.Crayons[3].color, () =>
            {
                string n = input.text.Trim();
                if (n.Length == 0) { Tween.Scale(input.transform, 1.1f, 0.1f, Ease.OutBack, () => Tween.Scale(input.transform, 1f, 0.2f), true); return; }
                Settings.Name = n;
                ShowMenu();
            });
            ((RectTransform)ok.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(360, 96));
            input.onSubmit.AddListener(_ => ok.onClick.Invoke());
            input.ActivateInputField();
        }

        public void ShowMenu()
        {
            Grey.SetGrey(false);
            Time.timeScale = 1f;
            var root = NewScreen("Menu");
            var logo = Logo(root, 720); logo.Place(new Vector2(0.5f, 1f), new Vector2(0, -260), logo.sizeDelta);
            logo.gameObject.AddComponent<Wobble>();

            string[] labels = { "Singleplayer", "Multiplayer", "Options", "Quit" };
            System.Action[] acts = { StartSingleplayer, () => ShowMultiplayer(), ShowOptions, QuitGame };
            int[] colors = { 3, 5, 7, 0 };
            for (int i = 0; i < labels.Length; i++)
            {
                var b = UIKit.Button(root, labels[i], UIKit.Lighter(UIKit.Crayons[colors[i]].color, 0.25f), acts[i], 50);
                var rt = (RectTransform)b.transform;
                rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -90 - i * 118), new Vector2(520, 100));
                // round icon badge on the left of each menu button
                string[] icons = { "▶", "★", "⚙", "✕" };
                var badge = UIKit.Img(rt, UIKit.Circle, UIKit.Vivid(UIKit.Crayons[colors[i]].color), "Icon").rectTransform;
                badge.anchorMin = badge.anchorMax = new Vector2(0, 0.5f);
                badge.anchoredPosition = new Vector2(54, 2);
                badge.sizeDelta = new Vector2(70, 70);
                badge.GetComponent<Image>().type = Image.Type.Simple;
                UIKit.Label(badge, icons[i], 34, Color.white).gameObject.AddComponent<Outline>().effectColor = UIKit.Ink;
                rt.localScale = Vector3.zero;
                Tween.Scale(rt, 1f, 0.45f, Ease.OutBack, null, true, 0.08f * i + 0.1f);
            }

            PlayerCard(root, new Vector2(0, 1), new Vector2(230, -90));
            BestBadge(root);
        }

        void PlayerCard(Transform root, Vector2 anchor, Vector2 pos)
        {
            var card = UIKit.Panel(root, UIKit.Pastels[1], "PlayerCard", UIKit.Pill, 6);
            card.Place(anchor, pos, new Vector2(400, 120));
            var av = PlayerAvatar.Create(card, Settings.Color, 96);
            av.anchorMin = av.anchorMax = new Vector2(0, 0.5f); av.anchoredPosition = new Vector2(66, 0);
            var n = UIKit.Label(card, Settings.Name, 40, Color.black, TextAnchor.MiddleLeft);
            n.rectTransform.Stretch(128, 24, 0, 0);
            n.resizeTextForBestFit = true; n.resizeTextMaxSize = 40; n.resizeTextMinSize = 20;
        }

        void BestBadge(Transform root)
        {
            var best = UIKit.Panel(root, UIKit.Pastels[2], "Best", UIKit.Pill, 6);
            best.Place(new Vector2(1, 1), new Vector2(-210, -90), new Vector2(360, 120));
            best.gameObject.AddComponent<Wobble>().angle = 3f;
            var t1 = UIKit.Label(best, "★ High score", 26, UIKit.Ink);
            t1.rectTransform.Stretch(10, 10, 10, 64);
            var t2 = UIKit.Label(best, Settings.HighScore.ToString(), 48, UIKit.Ink);
            t2.rectTransform.Stretch(10, 10, 44, 6);
        }

        public void ShowOptions()
        {
            var root = NewScreen("Options");
            var card = UIKit.Panel(root, UIKit.Pastels[7], "Card");
            card.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1180, 820));
            var title = UIKit.Headline(card, "Options", 84, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(800, 120));

            var avatar = PlayerAvatar.Create(card, Settings.Color, 220);
            avatar.anchorMin = avatar.anchorMax = new Vector2(0, 1); avatar.anchoredPosition = new Vector2(200, -300);
            avatar.gameObject.AddComponent<Wobble>().angle = 4f;

            var nameLbl = UIKit.Label(card, "Name", 36, UIKit.Ink, TextAnchor.MiddleLeft);
            nameLbl.rectTransform.Place(new Vector2(0, 1), new Vector2(560, -210), new Vector2(300, 60));
            var input = UIKit.Input(card, Settings.Name, "Your name");
            ((RectTransform)input.transform).Place(new Vector2(0, 1), new Vector2(700, -290), new Vector2(620, 96));
            input.onEndEdit.AddListener(v => { if (!string.IsNullOrWhiteSpace(v)) Settings.Name = v; });

            var colLbl = UIKit.Label(card, "Crayon color", 36, UIKit.Ink, TextAnchor.MiddleLeft);
            colLbl.rectTransform.Place(new Vector2(0, 1), new Vector2(240, -470), new Vector2(400, 60));
            var colorName = UIKit.Label(card, UIKit.Crayons[Settings.Color].name, 36, UIKit.Ink, TextAnchor.MiddleRight);
            colorName.rectTransform.Place(new Vector2(1, 1), new Vector2(-240, -470), new Vector2(400, 60));

            var swatches = new System.Collections.Generic.List<RectTransform>();
            for (int i = 0; i < UIKit.Crayons.Length; i++)
            {
                int idx = i;
                var sw = UIKit.Panel(card, UIKit.Crayons[i].color, "Swatch" + i, UIKit.Circle, 5);
                sw.Place(new Vector2(0.5f, 1), new Vector2((i - (UIKit.Crayons.Length - 1) * 0.5f) * 104, -580), new Vector2(86, 86));
                var b = sw.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = sw.Body();
                sw.gameObject.AddComponent<Bouncy>().hoverScale = 1.12f;
                swatches.Add(sw);
                b.onClick.AddListener(() =>
                {
                    Settings.Color = idx;
                    PlayerAvatar.Recolor(avatar, idx);
                    colorName.text = UIKit.Crayons[idx].name;
                    Sfx.Pop();
                    for (int k = 0; k < swatches.Count; k++) swatches[k].localScale = Vector3.one * (k == idx ? 1.18f : 1f);
                    Tween.Scale(avatar, 1.15f, 0.1f, Ease.OutBack, () => Tween.Scale(avatar, 1f, 0.25f, Ease.OutBack, null, true), true);
                });
                if (i == Settings.Color) sw.localScale = Vector3.one * 1.18f;
            }

            var back = UIKit.Button(card, "Back", UIKit.Crayons[3].color, () =>
            {
                if (!string.IsNullOrWhiteSpace(input.text)) Settings.Name = input.text;
                ShowMenu();
            });
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(320, 96));
        }

        public void StartSingleplayer()
        {
            var root = NewScreen("Match");
            var m = root.gameObject.AddComponent<MatchScreen>();
            m.Init(this, null);
        }

        // ------------------------------------------------------------------
        public void ShowMultiplayer(string message = null)
        {
            var root = NewScreen("Multiplayer");
            var logo = Logo(root, 480); logo.Place(new Vector2(0.5f, 1f), new Vector2(0, -180), logo.sizeDelta);
            var card = UIKit.Panel(root, UIKit.Pastels[4], "Card");
            card.Place(new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(1100, 600));
            var title = UIKit.Headline(card, "Multiplayer", 72, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(800, 100));

            var host = UIKit.Button(card, "Host a game", UIKit.Crayons[2].color, HostGame, 44);
            ((RectTransform)host.transform).Place(new Vector2(0.5f, 1), new Vector2(-260, -200), new Vector2(440, 100));

            var input = UIKit.Input(card, "", "XXXX-XXXX", 44, 21);
            ((RectTransform)input.transform).Place(new Vector2(0.5f, 1), new Vector2(-160, -340), new Vector2(560, 100));
            var join = UIKit.Button(card, "Join", UIKit.Crayons[5].color, () => JoinGame(input.text), 44);
            ((RectTransform)join.transform).Place(new Vector2(0.5f, 1), new Vector2(300, -340), new Vector2(260, 100));
            input.onSubmit.AddListener(_ => JoinGame(input.text));

            var hint = UIKit.Label(card, message ?? "Host shares the code, friends type it in.", 26, UIKit.Ink);
            hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(980, 70));
            if (message != null) hint.color = new Color32(200, 40, 60, 255);

            var back = UIKit.Button(card, "Back", UIKit.Crayons[0].color, ShowMenu, 40);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(280, 90));
        }

        void HostGame()
        {
            var s = Session.Host(Settings.Name, Settings.Color, out var err);
            if (s == null) { ShowMultiplayer(err); return; }
            s.BaseRequired = requiredAccuracy;
            ShowLobby(s);
        }

        void JoinGame(string code)
        {
            var s = Session.Join(code, Settings.Name, Settings.Color, out var err);
            if (s == null) { ShowMultiplayer(err); return; }
            ShowLobby(s);
        }

        public void ShowLobby(Session s)
        {
            var root = NewScreen("Lobby");
            var card = UIKit.Panel(root, UIKit.Pastels[6], "Card");
            card.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 900));
            var title = UIKit.Headline(card, "Lobby", 80, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(800, 110));

            var codePanel = UIKit.Panel(card, UIKit.Pastels[2], "Code", UIKit.Pill, 6);
            codePanel.Place(new Vector2(0.5f, 1), new Vector2(0, -180), new Vector2(720, 100));
            var codeText = UIKit.Label(codePanel, "Code: " + s.Code, 50, UIKit.Ink);
            codePanel.gameObject.AddComponent<Wobble>().angle = 1.5f;

            var list = UIKit.Rect("List", card);
            list.Stretch(80, 80, 260, 190);
            var status = UIKit.Label(card, "", 30, UIKit.Ink);
            status.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0, 155), new Vector2(1000, 50));

            Button start = null;
            if (s.IsHost)
            {
                start = UIKit.Button(card, "Start!", UIKit.Crayons[3].color, () => s.StartMatch(), 48);
                ((RectTransform)start.transform).Place(new Vector2(0.5f, 0), new Vector2(200, 75), new Vector2(320, 96));
            }
            var leave = UIKit.Button(card, "Leave", UIKit.Crayons[0].color, () => { s.Leave(); ShowMultiplayer(); }, 44);
            ((RectTransform)leave.transform).Place(new Vector2(0.5f, 0), new Vector2(s.IsHost ? -200 : 0, 75), new Vector2(300, 96));

            void Refresh()
            {
                if (list == null) return;
                UIKit.Clear(list);
                for (int i = 0; i < s.Players.Count; i++)
                {
                    var p = s.Players[i];
                    int col = i % 2, row = i / 2;
                    var pc = UIKit.Panel(list, UIKit.Pastels[(p.Color + 3) % UIKit.Pastels.Length], "P" + p.Id, UIKit.Pill, 6);
                    pc.anchorMin = pc.anchorMax = new Vector2(col == 0 ? 0.25f : 0.75f, 1);
                    pc.sizeDelta = new Vector2(540, 120);
                    pc.anchoredPosition = new Vector2(0, -70 - row * 145);
                    var av = PlayerAvatar.Create(pc, p.Color, 96);
                    av.anchorMin = av.anchorMax = new Vector2(0, 0.5f); av.anchoredPosition = new Vector2(66, 0);
                    var n = UIKit.Label(pc, p.Name + (p.Id == 0 ? " (host)" : "") + (p.Id == s.LocalId ? " · you" : ""), 32, Color.black, TextAnchor.MiddleLeft);
                    n.rectTransform.Stretch(128, 90, 0, 0);
                    n.resizeTextForBestFit = true; n.resizeTextMinSize = 18; n.resizeTextMaxSize = 32;
                    n.horizontalOverflow = HorizontalWrapMode.Overflow;
                    if (s.IsHost && p.Id != 0)
                    {
                        int id = p.Id;
                        var k = UIKit.Button(pc, "✕", UIKit.Crayons[0].color, () => s.KickPlayer(id), 40, "Kick");
                        ((RectTransform)k.transform).Place(new Vector2(1, 0.5f), new Vector2(-55, 0), new Vector2(76, 76));
                    }
                    pc.localScale = Vector3.zero;
                    Tween.Scale(pc, 1f, 0.35f, Ease.OutBack, null, true, i * 0.04f);
                }
                status.text = s.IsHost
                    ? $"{s.Players.Count}/{Session.MaxPlayers} players  ·  press Start when everyone is in"
                    : (s.LocalId < 0 ? "Connecting..." : $"{s.Players.Count}/{Session.MaxPlayers} players  ·  waiting for the host");
            }

            s.LobbyChanged += Refresh;
            s.Started_ += () => StartMultiplayer(s);
            s.Ended += reason => ShowMultiplayer(reason);
            Refresh();
        }

        void StartMultiplayer(Session s)
        {
            var root = NewScreen("Match");
            var m = root.gameObject.AddComponent<MatchScreen>();
            m.Init(this, s);
        }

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
