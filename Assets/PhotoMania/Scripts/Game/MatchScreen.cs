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
    /// <summary>The match. Its HUD, round cards, pause / game over / podium panels sit in the scene;
    /// the filter tiles are made per round. Singleplayer when session == null, otherwise a peer-to-peer match.</summary>
    public class MatchScreen : UIScreen
    {
        [Header("HUD")]
        public RectTransform timerBadge;
        public Text roundLabel, timerText;
        public Button pauseButton, submitBtn;
        public TileBar bar;
        public RectTransform imageArea;
        public PhotoFrame targetFrame, playerFrame;
        public RectTransform overlay;

        [Header("Sidebar")]
        public RectTransform soloCard;
        public RectTransform soloAvatar;
        public Text soloName, scoreText, soloBest;
        public RectTransform playerList;
        public PlayerRow sidebarRowPrefab;

        [Header("Round cards")]
        public RectTransform introCard;
        public Text introTitle, introSub, introTiles;
        public RectTransform windupCard;
        public Text windupPct, windupSub;

        [Header("Pause")]
        public GameObject pausePanel;
        public RectTransform pauseCard;
        public Text pauseNote, pauseQuitLabel;
        public Button resumeButton, pauseQuitButton;

        [Header("Game over (singleplayer)")]
        public GameObject gameOverPanel;
        public RectTransform gameOverCard;
        public Text gameOverWho, gameOverScore, gameOverBest;
        public Button gameOverBack;

        [Header("Podium (multiplayer)")]
        public GameObject podiumPanel;
        public RectTransform podiumCard;
        [Tooltip("Index = place: 0 = 1st (centre), 1 = 2nd (left), 2 = 3rd (right).")]
        public PodiumSlot[] podiumSlots = new PodiumSlot[3];
        public Button podiumQuit;

        [Serializable]
        public class PodiumSlot { public RectTransform block; public RectTransform who; public RectTransform avatar; public Text name; }

        GameApp app => GameApp.I;
        Session session;
        bool Multi => session != null;
        bool Paused => pausePanel.activeSelf;
        readonly Dictionary<int, PlayerRow> sideRows = new Dictionary<int, PlayerRow>();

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
        bool renderBusy, renderDirty;
        int lastTier = -1;
        float lastAccuracy;
        int renderVersion;
        Vector2 playerBox, targetBox;
        readonly ConcurrentQueue<Action> mainQueue = new ConcurrentQueue<Action>();
        readonly Queue<RoundData> roundQueue = new Queue<RoundData>();
        ResultsMsg lastResults;
        int lastTickSecond = -1;

        void Awake()
        {
            bar.Changed = RequestRender;
            pauseButton.onClick.AddListener(TogglePause);
            submitBtn.onClick.AddListener(() => Submit(false));
            resumeButton.onClick.AddListener(ClosePause);
            pauseQuitButton.onClick.AddListener(QuitMatch);
            gameOverBack.onClick.AddListener(() => app.ShowMenu());
            podiumQuit.onClick.AddListener(() => { session?.Leave(); session = null; app.ShowMenu(); });
        }

        /// <summary>Starts a fresh match on this (already visible) screen.</summary>
        public void Begin(Session s)
        {
            ResetMatch();
            session = s;
            BuildSidebar();
            if (Multi)
            {
                s.RoundStarted += r => { if (session == s) roundQueue.Enqueue(r); };
                s.RoundResolved += r => { if (session == s) lastResults = r; };
                s.Ended += _ => { if (session == s) leaving = true; };
            }
            else StartCoroutine(SingleplayerLoop());
        }

        public override void OnHide()
        {
            ResetMatch();
            session = null;
        }

        /// <summary>Back to an empty board: no tiles, no photos, every panel hidden.</summary>
        void ResetMatch()
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            round = 0; score = 0; lineup = null; lastPhoto = null; rd = null; src = null; targetImg = null;
            timeLeft = 0; playing = leaving = busy = submitted = false;
            renderBusy = renderDirty = false; renderVersion++;
            lastTier = -1; lastAccuracy = 0; lastResults = null; lastTickSecond = -1;
            roundQueue.Clear();
            while (mainQueue.TryDequeue(out _)) { }
            bar.ClearAll();
            bar.SetInteractable(false);
            submitBtn.gameObject.SetActive(false);
            targetFrame.gameObject.SetActive(false);
            playerFrame.gameObject.SetActive(false);
            introCard.gameObject.SetActive(false);
            windupCard.gameObject.SetActive(false);
            pausePanel.SetActive(false);
            gameOverPanel.SetActive(false);
            podiumPanel.SetActive(false);
            roundLabel.text = "";
            timerText.text = "";
            timerText.color = UIKit.Ink;
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (playerTex) Destroy(playerTex);
            if (targetTex) Destroy(targetTex);
        }

        // ------------------------------------------------------------------ sidebar
        void BuildSidebar()
        {
            soloCard.gameObject.SetActive(!Multi);
            playerList.gameObject.SetActive(Multi);
            for (int i = playerList.childCount - 1; i >= 0; i--) Destroy(playerList.GetChild(i).gameObject);
            sideRows.Clear();
            if (!Multi)
            {
                PlayerAvatar.Recolor(soloAvatar, Settings.Color);
                soloName.text = Settings.Name;
                scoreText.text = "0";
                soloBest.text = "★ Best " + Settings.HighScore;
                return;
            }
            var players = session.Players;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                var row = Instantiate(sidebarRowPrefab, playerList);
                UIKit.ApplyFont(row.gameObject);
                var rt = (RectTransform)row.transform;
                rt.anchoredPosition = new Vector2(0, -i * (rt.sizeDelta.y + 10));
                row.Set(p, p.Name, p.Id == session.LocalId ? UIKit.Pastels[1] : UIKit.Pastels[(p.Color + 4) % UIKit.Pastels.Length]);
                sideRows[p.Id] = row;
            }
        }

        void UpdateSidebarMulti(IList<PlayerInfo> players)
        {
            foreach (var p in players)
            {
                if (!sideRows.TryGetValue(p.Id, out var row) || row == null) continue;
                row.scoreText.text = Mathf.RoundToInt(p.Score).ToString();
                var cross = row.cross;
                if (p.Out && !cross.enabled)
                {
                    cross.enabled = true;
                    cross.transform.localScale = Vector3.one * 2.5f;
                    Tween.Scale(cross.transform, 1f, 0.4f, Ease.OutBack, null, true);
                }
                if (p.Left) row.nameText.text = p.Name + " (left)";
            }
        }

        // ------------------------------------------------------------------ frame loop
        void Update()
        {
            while (mainQueue.TryDequeue(out var a)) a();

            if (leaving) { leaving = false; return; }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) TogglePause();
            if (Keyboard.current != null && !Paused &&
                (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)) Submit(true);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // dev shortcuts for manual testing: F1 = end the round now, F2 = set tiles to the solution
            if (Keyboard.current != null && playing && !Paused)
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
        void Submit(bool fromKey)
        {
            if (!playing || submitted || Paused || rd == null) return;
            submitted = true;
            if (fromKey) Sfx.Click(); // a mouse click already sounds via Bouncy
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
            Tween.Scale(intro, 1.2f, 0.35f, Ease.InCubic, () => intro.gameObject.SetActive(false));
            yield return new WaitForSeconds(0.3f);

            // --- get ready: target big in the middle for 5 seconds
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
            var panel = introCard;
            panel.gameObject.SetActive(true);
            panel.Body().color = UIKit.Pastels[rng.Next(UIKit.Pastels.Length)];
            panel.GetComponent<CanvasGroup>().alpha = 1f;
            introTitle.text = $"ROUND {r.Round}";
            introSub.text = $"{Mathf.RoundToInt(r.Time)} seconds  ·  {Mathf.RoundToInt(r.Required * 100)}% accuracy to pass";
            introTiles.text = $"{r.Lineup.Length} filter{(r.Lineup.Length == 1 ? "" : "s")} in play";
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
            var panel = windupCard;
            panel.gameObject.SetActive(true);
            panel.anchoredPosition = new Vector2(0, 120);
            panel.localRotation = Quaternion.identity;
            var cg = panel.GetComponent<CanvasGroup>();
            cg.alpha = 1f;
            var pct = windupPct;
            var sub = windupSub;
            pct.text = "0%";
            pct.fontSize = 60;
            sub.text = "";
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
            Tween.Fade(cg, 0f, 0.3f, () => { if (panel) panel.gameObject.SetActive(false); }, true);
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
            introCard.gameObject.SetActive(false);
            windupCard.gameObject.SetActive(false);

            gameOverWho.text = $"Well played, {Settings.Name}. You made it through {round - 1} round{(round - 1 == 1 ? "" : "s")}.";
            gameOverScore.text = $"Score  {final}";
            gameOverBest.text = record ? "★ NEW HIGH SCORE! ★" : $"★ High score  {Settings.HighScore}";
            gameOverPanel.SetActive(true);
            gameOverCard.localScale = Vector3.zero;
            Tween.Scale(gameOverCard, 1f, 0.6f, Ease.OutBack, null, true);
            app.Fireworks.Confetti(record ? 220 : 90);
            if (record) app.Fireworks.Show(2.5f);
        }

        // ------------------------------------------------------------------ podium (multiplayer)
        void ShowPodium(IList<PlayerInfo> ranked)
        {
            playing = false;
            app.Grey.SetGrey(false);
            introCard.gameObject.SetActive(false);
            windupCard.gameObject.SetActive(false);
            podiumPanel.SetActive(true);

            float[] heights = { 330, 240, 170 };
            for (int place = 0; place < podiumSlots.Length; place++)
            {
                var slot = podiumSlots[place];
                bool has = place < ranked.Count;
                slot.block.gameObject.SetActive(has);
                slot.who.gameObject.SetActive(has);
                if (!has) continue;
                var p = ranked[place];
                var block = slot.block;
                var who = slot.who;
                float hgt = heights[place];
                float bw = block.sizeDelta.x;
                block.sizeDelta = new Vector2(bw, 0);
                Tween.To(block, "grow", 0.8f, Ease.OutBack, k => block.sizeDelta = new Vector2(bw, hgt * k), null, true, 0.3f + (2 - place) * 0.35f);
                who.anchoredPosition = new Vector2(who.anchoredPosition.x, 170 + hgt + 135);
                PlayerAvatar.Recolor(slot.avatar, p.Color);
                slot.name.text = $"{p.Name}  ·  {Mathf.RoundToInt(p.Score)}";
                who.localScale = Vector3.zero;
                Tween.Scale(who, 1f, 0.6f, Ease.OutBack, () => Sfx.Pop(), true, 0.9f + (2 - place) * 0.35f);
            }
            podiumCard.localScale = Vector3.zero;
            Tween.Scale(podiumCard, 1f, 0.6f, Ease.OutBack, null, true);
            app.Fireworks.Show(4f);
        }

        // ------------------------------------------------------------------ pause
        void TogglePause()
        {
            if (Paused) { ClosePause(); return; }
            if (!Multi) Time.timeScale = 0f;
            pauseNote.text = Multi ? "The shared clock keeps running!" : "The clock is stopped.";
            pauseQuitLabel.text = Multi ? "Leave match" : "Quit to menu";
            pausePanel.SetActive(true);
            pauseCard.localScale = Vector3.zero;
            Tween.Scale(pauseCard, 1f, 0.4f, Ease.OutBack, null, true);
        }

        void ClosePause()
        {
            Time.timeScale = 1f;
            pausePanel.SetActive(false);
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
