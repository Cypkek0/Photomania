using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PhotoMania.Core;
using PhotoMania.Net;
using PhotoMania.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PhotoMania.Game
{
    /// <summary>A framed photo on a pastel card with a little tag.</summary>
    public class PhotoFrame
    {
        public RectTransform Rt;
        public RawImage Raw;
        public CanvasGroup Group;
        const float Pad = 14f;

        public static PhotoFrame Create(Transform parent, Color color, string tag)
        {
            var f = new PhotoFrame();
            f.Rt = UIKit.Panel(parent, color, "Frame_" + tag, UIKit.Rounded, 8);
            f.Rt.anchorMin = f.Rt.anchorMax = new Vector2(0.5f, 0.5f);
            var img = UIKit.Rect("Photo", f.Rt);
            img.Stretch(Pad, Pad, Pad, Pad);
            f.Raw = img.gameObject.AddComponent<RawImage>();
            f.Raw.raycastTarget = false;
            var tagPanel = UIKit.Panel(f.Rt, UIKit.Lighter(color, 0.3f), "Tag", UIKit.Pill, 4);
            tagPanel.anchorMin = tagPanel.anchorMax = new Vector2(0, 1);
            tagPanel.pivot = new Vector2(0, 0.5f);
            tagPanel.anchoredPosition = new Vector2(18, 4);
            tagPanel.sizeDelta = new Vector2(150, 44);
            UIKit.Label(tagPanel, tag, 24, UIKit.Ink);
            f.Group = f.Rt.gameObject.AddComponent<CanvasGroup>();
            f.Group.blocksRaycasts = false;
            return f;
        }

        /// <summary>Frame size so the whole picture fits inside box (aspect = w/h of the picture).</summary>
        public static Vector2 Fit(Vector2 box, float aspect)
        {
            float w = box.x - Pad * 2, h = box.y - Pad * 2;
            if (w / h > aspect) w = h * aspect; else h = w / aspect;
            return new Vector2(w + Pad * 2, h + Pad * 2);
        }

        public void SetTexture(Texture t) { Raw.texture = t; }
    }

    /// <summary>The match: singleplayer when session == null, otherwise a peer-to-peer multiplayer match.</summary>
    public class MatchScreen : MonoBehaviour
    {
        GameApp app;
        Session session;
        bool Multi => session != null;

        RectTransform root, imageArea, sidebar, overlay, timerBadge;
        TileBar bar;
        PhotoFrame targetFrame, playerFrame;
        Text timerText, roundLabel, scoreText;
        readonly Dictionary<int, RectTransform> sideCards = new Dictionary<int, RectTransform>();

        // state
        readonly System.Random rng = new System.Random();
        int round;
        float score;
        List<FilterId> lineup;
        string lastPhoto;
        RoundData rd;
        Img src, targetImg;
        Texture2D playerTex, targetTex;
        float timeLeft;
        bool playing, leaving, busy, submitted;
        Button submitBtn;
        const float SubmitW = 200f;
        bool renderBusy, renderDirty;
        int lastTier = -1;
        float lastAccuracy;
        int renderVersion;
        Vector2 playerBox, targetBox;
        readonly ConcurrentQueue<Action> mainQueue = new ConcurrentQueue<Action>();
        readonly Queue<RoundData> roundQueue = new Queue<RoundData>();
        ResultsMsg lastResults;
        GameObject pauseMenu;
        int lastTickSecond = -1;

        public void Init(GameApp app, Session session)
        {
            this.app = app;
            this.session = session;
            root = (RectTransform)transform;
            Build();
            if (Multi)
            {
                session.RoundStarted += r => roundQueue.Enqueue(r);
                session.RoundResolved += r => lastResults = r;
                session.Ended += _ => leaving = true;
            }
            else StartCoroutine(SingleplayerLoop());
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (playerTex) Destroy(playerTex);
            if (targetTex) Destroy(targetTex);
        }

        // ------------------------------------------------------------------ layout
        void Build()
        {
            // logo (top centre)
            var logo = app.Logo(root, 270);
            logo.anchorMin = logo.anchorMax = new Vector2(0.5f, 1); logo.anchoredPosition = new Vector2(0, -92);
            logo.gameObject.AddComponent<Wobble>().angle = 1.5f;

            // timer badge (top right) + pause button
            timerBadge = UIKit.Panel(root, UIKit.Pastels[2], "Timer", UIKit.Rounded, 7);
            timerBadge.Place(new Vector2(1, 1), new Vector2(-270, -88), new Vector2(300, 140));
            roundLabel = UIKit.Label(timerBadge, "", 30, UIKit.Ink);
            roundLabel.rectTransform.Stretch(10, 10, 10, 86);
            timerText = UIKit.Label(timerBadge, "", 64, UIKit.Ink);
            timerText.rectTransform.Stretch(10, 10, 44, 6);

            var pause = UIKit.Button(root, "II", UIKit.Pastels[8], TogglePause, 40, "Pause");
            ((RectTransform)pause.transform).Place(new Vector2(1, 1), new Vector2(-62, -62), new Vector2(92, 92));
            ((RectTransform)pause.transform).Find("Body").GetComponent<Image>().sprite = UIKit.Circle;
            ((RectTransform)pause.transform).Find("Shadow").GetComponent<Image>().sprite = UIKit.Circle;


            // tiles + arrows (bottom)
            bar = TileBar.Create(root);
            bar.GetComponent<RectTransform>().anchorMin = new Vector2(0, 0);
            var barRt = (RectTransform)bar.transform;
            barRt.anchorMin = new Vector2(0, 0); barRt.anchorMax = new Vector2(1, 0); barRt.pivot = new Vector2(0.5f, 0);
            barRt.offsetMin = new Vector2(24, 18); barRt.offsetMax = new Vector2(-24 - SubmitW - 20, 312);
            bar.Changed = RequestRender;
            bar.SetInteractable(false);

            // submit button (bottom right, next to the tiles): lock in the current tiles
            submitBtn = UIKit.Button(root, "Submit\n✓", UIKit.Pastels[3], Submit, 44, "Submit");
            var sRt = (RectTransform)submitBtn.transform;
            sRt.anchorMin = sRt.anchorMax = new Vector2(1, 0); sRt.pivot = new Vector2(1, 0.5f);
            sRt.anchoredPosition = new Vector2(-24, 18 + 147);
            sRt.sizeDelta = new Vector2(SubmitW, 170);
            submitBtn.gameObject.SetActive(false);

            var arrows = ArrowStream.Create(root);
            var aRt = (RectTransform)arrows.transform;
            aRt.anchorMin = new Vector2(0, 0); aRt.anchorMax = new Vector2(1, 0); aRt.pivot = new Vector2(0.5f, 0);
            aRt.offsetMin = new Vector2(24, 326); aRt.offsetMax = new Vector2(-24, 374);

            // sidebar (left)
            sidebar = UIKit.Rect("Sidebar", root);
            sidebar.anchorMin = new Vector2(0, 0); sidebar.anchorMax = new Vector2(0, 1); sidebar.pivot = new Vector2(0, 1);
            sidebar.offsetMin = new Vector2(24, 392); sidebar.offsetMax = new Vector2(364, -24);
            BuildSidebar();

            // image area (centre / right)
            imageArea = UIKit.Rect("ImageArea", root);
            imageArea.anchorMin = new Vector2(0, 0); imageArea.anchorMax = new Vector2(1, 1);
            imageArea.offsetMin = new Vector2(392, 392); imageArea.offsetMax = new Vector2(-24, -196);

            targetFrame = PhotoFrame.Create(imageArea, UIKit.Pastels[0], "Target");
            playerFrame = PhotoFrame.Create(imageArea, UIKit.Pastels[5], "Yours");
            targetFrame.Rt.gameObject.SetActive(false);
            playerFrame.Rt.gameObject.SetActive(false);

            overlay = UIKit.Rect("MatchOverlay", root);
            overlay.Stretch();
        }

        void BuildSidebar()
        {
            UIKit.Clear(sidebar);
            sideCards.Clear();
            if (!Multi)
            {
                var card = UIKit.Panel(sidebar, UIKit.Pastels[1], "PlayerCard", UIKit.Rounded, 7);
                card.anchorMin = new Vector2(0, 1); card.anchorMax = new Vector2(1, 1); card.pivot = new Vector2(0.5f, 1);
                card.offsetMin = new Vector2(0, -420); card.offsetMax = new Vector2(0, -10);
                var av = PlayerAvatar.Create(card, Settings.Color, 150);
                av.anchorMin = av.anchorMax = new Vector2(0.5f, 1); av.anchoredPosition = new Vector2(0, -100);
                av.gameObject.AddComponent<Wobble>().angle = 4f;
                var n = UIKit.Label(card, Settings.Name, 40, Color.black);
                n.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -215), new Vector2(300, 56));
                n.resizeTextForBestFit = true; n.resizeTextMinSize = 20; n.resizeTextMaxSize = 40;
                var sl = UIKit.Label(card, "Score", 26, UIKit.Ink);
                sl.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -268), new Vector2(300, 40));
                scoreText = UIKit.Label(card, "0", 64, UIKit.Ink);
                scoreText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -320), new Vector2(300, 70));
                var best = UIKit.Label(card, "★ Best " + Settings.HighScore, 26, UIKit.Ink);
                best.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -380), new Vector2(300, 40));
                return;
            }
            var players = session.Players;
            float h = Mathf.Min(96f, (sidebar.rect.height > 10 ? sidebar.rect.height : 640f) / Mathf.Max(1, players.Count) - 10f);
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                var card = UIKit.Panel(sidebar, p.Id == session.LocalId ? UIKit.Pastels[1] : UIKit.Pastels[(p.Color + 4) % UIKit.Pastels.Length], "P" + p.Id, UIKit.Pill, 5);
                card.anchorMin = new Vector2(0, 1); card.anchorMax = new Vector2(1, 1); card.pivot = new Vector2(0.5f, 1);
                card.offsetMin = new Vector2(0, -(i + 1) * (h + 10)); card.offsetMax = new Vector2(0, -i * (h + 10));
                var av = PlayerAvatar.Create(card, p.Color, h - 14);
                av.anchorMin = av.anchorMax = new Vector2(0, 0.5f); av.anchoredPosition = new Vector2(h * 0.5f + 4, 0);
                var n = UIKit.Label(card, p.Name, 28, Color.black, TextAnchor.MiddleLeft, "Name");
                n.rectTransform.Stretch(h + 10, 80, 4, h * 0.42f);
                n.resizeTextForBestFit = true; n.resizeTextMinSize = 16; n.resizeTextMaxSize = 28;
                var s = UIKit.Label(card, Mathf.RoundToInt(p.Score).ToString(), 30, UIKit.Ink, TextAnchor.MiddleLeft, "Score");
                s.rectTransform.Stretch(h + 10, 80, h * 0.5f, 4);
                var cross = UIKit.Label(card, "✕", (int)(h * 0.9f), new Color32(220, 40, 60, 255), TextAnchor.MiddleRight, "Cross");
                cross.rectTransform.Stretch(0, 16, 0, 0);
                cross.enabled = p.Out;
                sideCards[p.Id] = card;
            }
        }

        void UpdateSidebarMulti(IList<PlayerInfo> players)
        {
            foreach (var p in players)
            {
                if (!sideCards.TryGetValue(p.Id, out var card) || card == null) continue;
                card.Find("Score").GetComponent<Text>().text = Mathf.RoundToInt(p.Score).ToString();
                var cross = card.Find("Cross").GetComponent<Text>();
                if (p.Out && !cross.enabled)
                {
                    cross.enabled = true;
                    cross.transform.localScale = Vector3.one * 2.5f;
                    Tween.Scale(cross.transform, 1f, 0.4f, Ease.OutBack, null, true);
                }
                if (p.Left) card.Find("Name").GetComponent<Text>().text = p.Name + " (left)";
            }
        }

        // ------------------------------------------------------------------ frame loop
        void Update()
        {
            while (mainQueue.TryDequeue(out var a)) a();

            if (leaving) { leaving = false; return; }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) TogglePause();
            if (Keyboard.current != null && pauseMenu == null &&
                (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)) Submit();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // dev shortcuts for manual testing: F1 = end the round now, F2 = set tiles to the solution
            if (Keyboard.current != null && playing && pauseMenu == null)
            {
                if (Keyboard.current.f2Key.wasPressedThisFrame && rd != null) bar.Apply(rd.Target);
                if (Keyboard.current.f1Key.wasPressedThisFrame) timeLeft = 0f;
            }
#endif

            if (playing)
            {
                timeLeft -= Multi ? Time.unscaledDeltaTime : Time.deltaTime;
                if (timeLeft < 0) timeLeft = 0;
                ShowTime(timeLeft);
                int sec = Mathf.CeilToInt(timeLeft);
                if (sec <= 5 && sec != lastTickSecond && sec > 0)
                {
                    lastTickSecond = sec;
                    Sfx.Tick();
                    timerText.color = new Color32(220, 40, 60, 255);
                    Tween.Scale(timerBadge, 1.12f, 0.1f, Ease.OutBack, () => Tween.Scale(timerBadge, 1f, 0.2f), true);
                }
            }

            if (Multi && !busy && roundQueue.Count > 0) StartCoroutine(MultiplayerRound(roundQueue.Dequeue()));
        }

        /// <summary>Lock in the current tiles before the clock runs out.</summary>
        void Submit()
        {
            if (!playing || submitted || pauseMenu != null || rd == null) return;
            submitted = true;
            Sfx.Click();
            Tween.Scale(submitBtn.transform, 0f, 0.25f, Ease.InBack, () => submitBtn.gameObject.SetActive(false), true);
            if (!Multi) { timeLeft = 0f; return; }

            // multiplayer: the shared clock keeps running for everyone else
            bar.SetInteractable(false);
            renderVersion++;
            var final = Filters.Run(src, bar.Chain());
            playerTex = final.WriteTo(playerTex);
            playerFrame.SetTexture(playerTex);
            lastAccuracy = Img.Accuracy(final, targetImg);
            session?.SubmitResult(rd.Round, lastAccuracy);
            roundLabel.text = "Submitted!";
        }

        void ShowTime(float t)
        {
            int s = Mathf.CeilToInt(t);
            timerText.text = $"{s / 60}:{s % 60:00}";
        }

        // ------------------------------------------------------------------ singleplayer
        IEnumerator SingleplayerLoop()
        {
            yield return null; // let the layout settle
            round = 0;
            while (true)
            {
                round++;
                var r = MakeRound(round);
                yield return PlayRound(r);
                bool pass = lastAccuracy >= r.Required;
                if (pass)
                {
                    float gained = lastAccuracy * RoundGen.PointsBase(lineup);
                    yield return Windup(lastAccuracy, true, $"+{Mathf.RoundToInt(gained)} points");
                    score += gained;
                    AnimateScore();
                    yield return new WaitForSeconds(0.8f);
                    ClearRoundVisuals();
                }
                else
                {
                    yield return Windup(lastAccuracy, false, $"Needed {Mathf.RoundToInt(r.Required * 100)}%");
                    yield return GameOver();
                    yield break;
                }
            }
        }

        RoundData MakeRound(int n)
        {
            lineup = RoundGen.NextLineup(lineup, n, rng);
            var names = PhotoLibrary.Names;
            string photo;
            do { photo = names[rng.Next(names.Length)]; } while (names.Length > 1 && photo == lastPhoto);
            lastPhoto = photo;
            var s = PhotoLibrary.Load(photo);
            return new RoundData
            {
                Round = n, Photo = photo, Lineup = lineup.Select(f => (int)f).ToArray(),
                Target = Session.MakeTarget(s, lineup, rng),
                Time = RoundGen.TimeFor(n, lineup.Count), Required = RoundGen.RequiredFor(n, app.requiredAccuracy)
            };
        }

        void AnimateScore()
        {
            if (scoreText == null) return;
            float from = float.Parse(scoreText.text == "" ? "0" : scoreText.text);
            float to = score;
            Tween.To(scoreText, "score", 0.8f, Ease.OutCubic, t => scoreText.text = Mathf.RoundToInt(Mathf.Lerp(from, to, t)).ToString());
            Tween.Scale(scoreText.transform, 1.3f, 0.15f, Ease.OutBack, () => Tween.Scale(scoreText.transform, 1f, 0.3f));
        }

        // ------------------------------------------------------------------ multiplayer
        IEnumerator MultiplayerRound(RoundData r)
        {
            busy = true;
            bool wasOut = session.Local != null && session.Local.Out;
            lastResults = null;
            yield return PlayRound(r);
            if (!submitted) session?.SubmitResult(r.Round, lastAccuracy);
            bool pass = lastAccuracy >= r.Required;
            string sub = wasOut ? "Just for fun, your score is frozen" : pass ? "Cleared!" : $"Needed {Mathf.RoundToInt(r.Required * 100)}%";
            yield return Windup(lastAccuracy, pass, sub, !wasOut);
            float wait = 12f;
            while (lastResults == null && wait > 0f && session != null) { wait -= Time.unscaledDeltaTime; yield return null; }
            if (lastResults != null)
            {
                UpdateSidebarMulti(lastResults.Players);
                if (lastResults.MatchOver)
                {
                    yield return new WaitForSeconds(1.2f);
                    ShowPodium(lastResults.Players);
                    yield break;
                }
            }
            yield return new WaitForSeconds(0.6f);
            app.Grey.SetGrey(false);
            ClearRoundVisuals();
            busy = false;
        }

        // ------------------------------------------------------------------ one round
        IEnumerator PlayRound(RoundData r)
        {
            rd = r;
            round = r.Round;
            var ids = r.Lineup.Select(i => (FilterId)i).ToList();
            lineup = ids;
            src = PhotoLibrary.Load(r.Photo);
            targetImg = Filters.Run(src, r.Target);
            targetTex = targetImg.WriteTo(targetTex);

            app.Grey.SetGrey(false);
            float baseTime = RoundGen.TimeFor(r.Round);
            int tier = baseTime >= 30 ? 0 : baseTime >= 25 ? 1 : baseTime >= 20 ? 2 : 3;
            if (tier != lastTier) { app.Background.SetMood(tier); lastTier = tier; }

            roundLabel.text = $"Round {r.Round}";
            timerText.color = UIKit.Ink;
            ShowTime(r.Time);
            lastTickSecond = -1;

            // --- intro: big round text while the tiles swap
            bar.SetInteractable(false);
            var intro = RoundIntro(r);
            Sfx.Whoosh();
            bar.SetLineup(ids, 0.35f);
            yield return new WaitForSeconds(2.6f);
            var icg = intro.GetComponent<CanvasGroup>();
            Tween.Fade(icg, 0f, 0.35f);
            Tween.Scale(intro, 1.2f, 0.35f, Ease.InCubic, () => Destroy(intro.gameObject));
            yield return new WaitForSeconds(0.3f);

            // --- memorize: target big in the middle for 5 seconds
            var area = imageArea.rect.size;
            float aspect = (float)targetImg.W / targetImg.H;
            var big = PhotoFrame.Fit(area, aspect);
            targetFrame.SetTexture(targetTex);
            targetFrame.Rt.gameObject.SetActive(true);
            targetFrame.Rt.sizeDelta = big;
            targetFrame.Rt.anchoredPosition = Vector2.zero;
            targetFrame.Rt.localScale = Vector3.zero;
            targetFrame.Group.alpha = 1;
            Tween.Scale(targetFrame.Rt, 1f, 0.5f, Ease.OutBack);
            Sfx.Pop();
            roundLabel.text = "Get ready!";
            for (int s = 5; s > 0; s--)
            {
                timerText.text = s.ToString();
                Tween.Scale(timerText.transform, 1.3f, 0.1f, Ease.OutBack, () => Tween.Scale(timerText.transform, 1f, 0.3f));
                Sfx.Tick();
                yield return new WaitForSeconds(1f);
            }

            // --- slide: target to the right at 90%, the editable photo comes in
            roundLabel.text = $"Round {r.Round}";
            float gap = 36f;
            var half = new Vector2((area.x - gap) * 0.5f, area.y);
            var tSize = PhotoFrame.Fit(half, aspect);
            tSize = Vector2.Min(tSize, big * 0.9f);
            targetBox = half;
            playerBox = half;
            Tween.Move(targetFrame.Rt, new Vector2((half.x + gap) * 0.5f, 0), 0.8f, Ease.InOutCubic);
            Tween.Size(targetFrame.Rt, tSize, 0.8f, Ease.InOutCubic);
            Sfx.Whoosh();

            var startImg = Filters.Run(src, bar.Chain());
            playerTex = startImg.WriteTo(playerTex);
            playerFrame.SetTexture(playerTex);
            playerFrame.Rt.gameObject.SetActive(true);
            var pSize = PhotoFrame.Fit(half, (float)startImg.W / startImg.H);
            playerFrame.Rt.sizeDelta = pSize;
            playerFrame.Rt.anchoredPosition = new Vector2(-(half.x + gap) * 0.5f, area.y);
            playerFrame.Group.alpha = 0;
            Tween.Move(playerFrame.Rt, new Vector2(-(half.x + gap) * 0.5f, 0), 0.8f, Ease.OutBack, null, false, 0.25f);
            Tween.Fade(playerFrame.Group, 1f, 0.4f, null, false, 0.25f);
            yield return new WaitForSeconds(1.0f);

            // --- play
            timeLeft = r.Time;
            submitted = false;
            playing = true;
            bar.SetInteractable(true);
            submitBtn.gameObject.SetActive(true);
            submitBtn.transform.localScale = Vector3.zero;
            Tween.Scale(submitBtn.transform, 1f, 0.35f, Ease.OutBack, null, true);
            // multiplayer: also stop early once the host resolved this round (everyone submitted)
            while (timeLeft > 0f && !(Multi && lastResults != null && lastResults.Round == r.Round)) yield return null;
            playing = false;
            bar.SetInteractable(false);
            if (submitBtn.gameObject.activeSelf)
                Tween.Scale(submitBtn.transform, 0f, 0.25f, Ease.InBack, () => submitBtn.gameObject.SetActive(false), true);
            renderVersion++; // drop in-flight renders

            if (!(Multi && submitted))
            {
                var final = Filters.Run(src, bar.Chain());
                playerTex = final.WriteTo(playerTex);
                playerFrame.SetTexture(playerTex);
                lastAccuracy = Img.Accuracy(final, targetImg);
            }
            roundLabel.text = $"Round {r.Round}";
            timerText.text = submitted ? "Done!" : "Time!";
            Sfx.Pop();
            yield return new WaitForSeconds(0.6f);
        }

        RectTransform RoundIntro(RoundData r)
        {
            var panel = UIKit.Panel(overlay, UIKit.Pastels[rng.Next(UIKit.Pastels.Length)], "RoundIntro", UIKit.Rounded, 10);
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(900, 380));
            var cg = panel.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            var title = UIKit.Headline(panel, $"ROUND {r.Round}", 150, Color.white);
            title.rectTransform.Stretch(20, 20, 20, 150);
            var sub = UIKit.Label(panel, $"{Mathf.RoundToInt(r.Time)} seconds  ·  {Mathf.RoundToInt(r.Required * 100)}% accuracy to pass", 40, UIKit.Ink);
            sub.rectTransform.Stretch(30, 30, 230, 70);
            var tiles = UIKit.Label(panel, $"{r.Lineup.Length} filter{(r.Lineup.Length == 1 ? "" : "s")} in play", 30, UIKit.Ink);
            tiles.rectTransform.Stretch(30, 30, 300, 20);
            panel.localScale = Vector3.zero;
            panel.localRotation = Quaternion.Euler(0, 0, -6);
            Tween.Scale(panel, 1f, 0.6f, Ease.OutElastic);
            Tween.To(panel, "rot", 0.6f, Ease.OutBack, t => panel.localRotation = Quaternion.Euler(0, 0, Mathf.LerpUnclamped(-6, 0, t)));
            return panel;
        }

        void ClearRoundVisuals()
        {
            if (targetFrame.Rt.gameObject.activeSelf)
            {
                var tf = targetFrame; var pf = playerFrame;
                Tween.Fade(tf.Group, 0f, 0.35f, () => tf.Rt.gameObject.SetActive(false));
                Tween.Fade(pf.Group, 0f, 0.35f, () => pf.Rt.gameObject.SetActive(false));
            }
        }

        // ------------------------------------------------------------------ live preview
        void RequestRender()
        {
            if (!playing || src == null) return;
            // live updates while dragging: one render in flight at a time, the newest state renders next
            if (renderBusy) { renderDirty = true; return; }
            renderBusy = true;
            renderDirty = false;
            int v = renderVersion; // bumped elsewhere to drop in-flight renders (round end / submit)
            var chain = bar.Chain();
            var source = src;
            Task.Run(() => Filters.Run(source, chain)).ContinueWith(t =>
            {
                if (t.IsFaulted) { var ex = t.Exception; mainQueue.Enqueue(() => { renderBusy = false; Debug.LogException(ex); }); return; }
                var img = t.Result;
                mainQueue.Enqueue(() =>
                {
                    renderBusy = false;
                    if (this == null) return;
                    if (v != renderVersion) { renderDirty = false; return; }
                    playerTex = img.WriteTo(playerTex);
                    playerFrame.SetTexture(playerTex);
                    var size = PhotoFrame.Fit(playerBox, (float)img.W / img.H);
                    if ((size - playerFrame.Rt.sizeDelta).sqrMagnitude > 1f) Tween.Size(playerFrame.Rt, size, 0.3f, Ease.OutBack);
                    if (renderDirty) RequestRender();
                });
            });
        }

        // ------------------------------------------------------------------ accuracy windup
        IEnumerator Windup(float acc, bool pass, string subtitle, bool dramatic = true)
        {
            var panel = UIKit.Panel(overlay, Color.white, "Windup", UIKit.Circle, 10);
            panel.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(560, 560));
            var cg = panel.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            var pct = UIKit.Headline(panel, "0%", 60, Color.white);
            pct.rectTransform.Stretch(20, 20, 60, 160);
            var sub = UIKit.Label(panel, "", 34, UIKit.Ink);
            sub.rectTransform.Stretch(60, 60, 380, 90);
            panel.localScale = Vector3.zero;
            Tween.Scale(panel, 1f, 0.4f, Ease.OutBack);
            var body = panel.Body();
            Color startC = UIKit.Pastels[2];
            body.color = startC;

            float dur = 2.2f, t = 0f;
            int lastShown = -1;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float k = Ease.OutCubic(Mathf.Clamp01(t / dur));
                int shown = Mathf.RoundToInt(acc * 100f * k);
                pct.text = shown + "%";
                pct.fontSize = Mathf.RoundToInt(Mathf.Lerp(60, 190, k));
                if (shown != lastShown && shown % 3 == 0) Sfx.Tick();
                lastShown = shown;
                panel.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 30f) * (1 - k) * 4f);
                yield return null;
            }
            pct.text = Mathf.RoundToInt(acc * 100f) + "%";
            panel.localRotation = Quaternion.identity;
            sub.text = subtitle;
            if (pass)
            {
                body.color = new Color32(190, 245, 170, 255);
                Tween.Scale(panel, 1.15f, 0.12f, Ease.OutBack, () => Tween.Scale(panel, 1f, 0.4f, Ease.OutElastic));
                if (dramatic) app.Fireworks.Show(2.2f); else app.Fireworks.Burst(Vector2.zero, 50);
            }
            else
            {
                body.color = new Color32(225, 225, 230, 255);
                Sfx.Sad();
                app.Grey.SetGrey(true);
                Tween.To(panel, "sink", 0.6f, Ease.OutCubic, k => panel.anchoredPosition = new Vector2(0, 120 - 30 * k));
            }
            yield return new WaitForSecondsRealtime(2.4f);
            Tween.Fade(cg, 0f, 0.3f, () => { if (panel) Destroy(panel.gameObject); }, true);
            Tween.Scale(panel, 0.6f, 0.3f, Ease.InBack, null, true);
            yield return new WaitForSecondsRealtime(0.3f);
        }

        // ------------------------------------------------------------------ game over (singleplayer)
        IEnumerator GameOver()
        {
            int final = Mathf.RoundToInt(score);
            bool record = final > Settings.HighScore;
            if (record) Settings.HighScore = final;
            if (round - 1 > Settings.BestRound) Settings.BestRound = round - 1;
            yield return new WaitForSecondsRealtime(0.4f);
            app.Grey.SetGrey(false);
            UIKit.Clear(overlay);

            var dim = UIKit.Img(overlay, UIKit.Flat, new Color(0, 0, 0, 0.25f), "Dim");
            dim.rectTransform.Stretch(); dim.raycastTarget = true;
            var card = UIKit.Panel(overlay, UIKit.Pastels[8], "GameOver", UIKit.Rounded, 10);
            card.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(980, 720));
            var title = UIKit.Headline(card, "Great effort!", 104, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(940, 140));
            title.gameObject.AddComponent<Wobble>();
            var who = UIKit.Label(card, $"Well played, {Settings.Name}. You made it through {round - 1} round{(round - 1 == 1 ? "" : "s")}.", 38, UIKit.Ink);
            who.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -240), new Vector2(880, 90));
            var sc = UIKit.Label(card, $"Score  {final}", 72, UIKit.Ink);
            sc.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(880, 100));

            var bestPanel = UIKit.Panel(card, UIKit.Pastels[2], "Best", UIKit.Pill, 6);
            bestPanel.Place(new Vector2(0.5f, 1), new Vector2(0, -450), new Vector2(560, 100));
            UIKit.Label(bestPanel, record ? $"★ NEW HIGH SCORE! ★" : $"★ High score  {Settings.HighScore}", 40, UIKit.Ink);
            bestPanel.gameObject.AddComponent<Wobble>().angle = 3f;

            var back = UIKit.Button(card, "Back to menu", UIKit.Crayons[3].color, () => app.ShowMenu(), 44);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(440, 100));

            card.localScale = Vector3.zero;
            Tween.Scale(card, 1f, 0.6f, Ease.OutBack, null, true);
            app.Fireworks.Confetti(record ? 220 : 90);
            if (record) app.Fireworks.Show(2.5f);
        }

        // ------------------------------------------------------------------ podium (multiplayer)
        void ShowPodium(IList<PlayerInfo> ranked)
        {
            playing = false;
            app.Grey.SetGrey(false);
            UIKit.Clear(overlay);
            var dim = UIKit.Img(overlay, UIKit.Flat, new Color(0, 0, 0, 0.2f), "Dim");
            dim.rectTransform.Stretch(); dim.raycastTarget = true;
            var card = UIKit.Panel(overlay, UIKit.Pastels[6], "Podium", UIKit.Rounded, 10);
            card.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 900));
            var title = UIKit.Headline(card, "Podium", 110, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(900, 140));
            title.gameObject.AddComponent<Wobble>();

            int[] order = { 1, 0, 2 }; // left: 2nd, centre: 1st, right: 3rd
            float[] heights = { 330, 240, 170 };
            Color[] medal = { new Color32(255, 220, 90, 255), new Color32(220, 225, 235, 255), new Color32(235, 170, 110, 255) };
            for (int slot = 0; slot < 3; slot++)
            {
                int place = order[slot];
                if (place >= ranked.Count) continue;
                var p = ranked[place];
                float x = (slot - 1) * 380f;
                var block = UIKit.Panel(card, medal[place], "Block" + place, UIKit.Rounded, 8);
                block.anchorMin = block.anchorMax = new Vector2(0.5f, 0); block.pivot = new Vector2(0.5f, 0);
                block.anchoredPosition = new Vector2(x, 170);
                block.sizeDelta = new Vector2(320, 0);
                float hgt = heights[place];
                Tween.To(block, "grow", 0.8f, Ease.OutBack, k => block.sizeDelta = new Vector2(320, hgt * k), null, true, 0.3f + (2 - place) * 0.35f);
                var num = UIKit.Headline(block, (place + 1).ToString(), 110, Color.white);
                num.rectTransform.Stretch(0, 0, 10, 10);

                var who = UIKit.Rect("Who" + place, card);
                who.anchorMin = who.anchorMax = new Vector2(0.5f, 0);
                who.anchoredPosition = new Vector2(x, 170 + hgt + 135);
                who.sizeDelta = new Vector2(360, 230);
                var av = PlayerAvatar.Create(who, p.Color, 150);
                av.anchoredPosition = new Vector2(0, 30);
                av.gameObject.AddComponent<Wobble>().angle = 5f;
                var namePanel = UIKit.Panel(who, Color.white, "Name", UIKit.Pill, 5);
                namePanel.Place(new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(330, 70));
                var n = UIKit.Label(namePanel, $"{p.Name}  ·  {Mathf.RoundToInt(p.Score)}", 30, Color.black);
                n.resizeTextForBestFit = true; n.resizeTextMinSize = 16; n.resizeTextMaxSize = 30;
                who.localScale = Vector3.zero;
                Tween.Scale(who, 1f, 0.6f, Ease.OutBack, () => Sfx.Pop(), true, 0.9f + (2 - place) * 0.35f);
            }

            var quit = UIKit.Button(card, "Quit", UIKit.Crayons[0].color, () =>
            {
                session?.Leave();
                app.ShowMenu();
            }, 44);
            ((RectTransform)quit.transform).Place(new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(300, 96));
            card.localScale = Vector3.zero;
            Tween.Scale(card, 1f, 0.6f, Ease.OutBack, null, true);
            app.Fireworks.Show(4f);
        }

        // ------------------------------------------------------------------ pause
        void TogglePause()
        {
            if (pauseMenu != null) { ClosePause(); return; }
            if (!Multi) Time.timeScale = 0f;
            var rootP = UIKit.Rect("Pause", app.OverlayRoot);
            rootP.Stretch();
            pauseMenu = rootP.gameObject;
            var dim = UIKit.Img(rootP, UIKit.Flat, new Color(0.1f, 0.05f, 0.15f, 0.35f), "Dim");
            dim.rectTransform.Stretch(); dim.raycastTarget = true;
            var card = UIKit.Panel(rootP, UIKit.Pastels[7], "Card", UIKit.Rounded, 10);
            card.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680, 560));
            var title = UIKit.Headline(card, "Paused", 96, Color.white);
            title.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(600, 130));
            var note = UIKit.Label(card, Multi ? "The shared clock keeps running!" : "The clock is stopped.", 30, UIKit.Ink);
            note.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0, -180), new Vector2(600, 50));
            var resume = UIKit.Button(card, "Resume", UIKit.Crayons[3].color, ClosePause, 46);
            ((RectTransform)resume.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(420, 100));
            var quit = UIKit.Button(card, Multi ? "Leave match" : "Quit to menu", UIKit.Crayons[0].color, QuitMatch, 46);
            ((RectTransform)quit.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(420, 100));
            card.localScale = Vector3.zero;
            Tween.Scale(card, 1f, 0.4f, Ease.OutBack, null, true);
        }

        void ClosePause()
        {
            Time.timeScale = 1f;
            if (pauseMenu != null) Destroy(pauseMenu);
            pauseMenu = null;
        }

        void QuitMatch()
        {
            ClosePause();
            session?.Leave();
            session = null;
            StopAllCoroutines();
            app.ShowMenu();
        }
    }
}
