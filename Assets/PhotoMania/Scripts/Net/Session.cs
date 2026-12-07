using System;
using System.Collections.Generic;
using System.Linq;
using PhotoMania.Core;
using UnityEngine;

namespace PhotoMania.Net
{
    [Serializable]
    public class PlayerInfo
    {
        public int Id;
        public string Name;
        public int Color;
        public float Score;
        public bool Out;            // missed a round: score frozen, gets a cross
        public bool Left;           // disconnected / quit
        public float LastClearedAcc;
        public float LastAcc;
        public int OutRound;
    }

    [Serializable] public class HelloMsg { public string Name; public int Color; }
    [Serializable] public class WelcomeMsg { public int Id; }
    [Serializable] public class TextMsg { public string Text; }
    [Serializable] public class LobbyMsg { public PlayerInfo[] Players; }
    [Serializable] public class ResultMsg { public int Round; public float Acc; }

    [Serializable]
    public class ResultsMsg
    {
        public int Round;
        public PlayerInfo[] Players;   // ranked best first
        public bool MatchOver;
    }

    /// <summary>
    /// Multiplayer game state. The host is authoritative: it builds every round (photo name, lineup,
    /// hidden target chain) and sends it out; peers only send back their accuracy.
    /// </summary>
    public sealed class Session : IDisposable
    {
        public const int MaxPlayers = 6;

        public static Session Current { get; private set; }

        public NetPeer Peer { get; private set; }
        public bool IsHost => Peer != null && Peer.IsHost;
        public int LocalId { get; private set; } = -1;
        public string Code { get; private set; }
        public bool Started { get; private set; }
        public readonly List<PlayerInfo> Players = new List<PlayerInfo>();
        public float BaseRequired = 0.75f;

        public event Action LobbyChanged;
        public event Action Started_;
        public event Action<RoundData> RoundStarted;
        public event Action<ResultsMsg> RoundResolved;
        public event Action<string> Ended;   // reason (kicked, host left, ...)

        // host-only state
        int round;
        List<FilterId> lineup;
        RoundData currentRound;
        readonly Dictionary<int, float> results = new Dictionary<int, float>();
        float resolveDeadline = -1f, nextRoundAt = -1f;
        int startCount;
        bool matchOver;
        readonly System.Random rng = new System.Random();

        public PlayerInfo Local => Players.FirstOrDefault(p => p.Id == LocalId);

        // ------------ lifecycle ------------
        public static Session Host(string name, int color, out string error)
        {
            error = null;
            var s = new Session { Peer = new NetPeer() };
            if (!s.Peer.Host()) { error = "Could not open a port for hosting."; s.Peer.Dispose(); return null; }
            s.LocalId = 0;
            s.Players.Add(new PlayerInfo { Id = 0, Name = name, Color = color });
            s.Code = NetPeer.MakeCode(NetPeer.LocalAddress(), s.Peer.Port);
            s.Hook();
            Current = s;
            return s;
        }

        public static Session Join(string code, string name, int color, out string error)
        {
            error = null;
            if (!NetPeer.ParseCode(code, out var ip, out var port)) { error = "That code does not look right."; return null; }
            var s = new Session { Peer = new NetPeer() };
            if (!s.Peer.Join(ip, port)) { error = "Could not reach that lobby."; s.Peer.Dispose(); return null; }
            s.Code = code.ToUpperInvariant();
            s.Hook();
            s.Peer.SendToHost("hello", new HelloMsg { Name = name, Color = color });
            Current = s;
            return s;
        }

        void Hook()
        {
            Peer.Message += OnMessage;
            Peer.Disconnected += OnDisconnected;
        }

        public void Dispose()
        {
            if (Current == this) Current = null;
            Peer?.Dispose();
            Peer = null;
        }

        public void Leave()
        {
            if (Peer != null && !IsHost) Peer.SendToHost("leave", null);
            Dispose();
        }

        // ------------ per frame ------------
        public void Tick()
        {
            Peer?.Poll();
            if (!IsHost || !Started || matchOver) return;
            if (resolveDeadline > 0 && Time.unscaledTime >= resolveDeadline) Resolve();
            if (nextRoundAt > 0 && Time.unscaledTime >= nextRoundAt) { nextRoundAt = -1; StartRound(); }
        }

        // ------------ messages ------------
        void OnMessage(int from, string type, string json)
        {
            if (IsHost) HostHandle(from, type, json);
            else ClientHandle(type, json);
        }

        void HostHandle(int from, string type, string json)
        {
            switch (type)
            {
                case "hello":
                {
                    var h = JsonUtility.FromJson<HelloMsg>(json);
                    if (Started) { Peer.SendTo(from, "reject", new TextMsg { Text = "That match already started." }); Peer.Kick(from); return; }
                    if (Players.Count >= MaxPlayers) { Peer.SendTo(from, "reject", new TextMsg { Text = "That lobby is full." }); Peer.Kick(from); return; }
                    Players.Add(new PlayerInfo { Id = from, Name = Clean(h.Name), Color = Mathf.Clamp(h.Color, 0, 9) });
                    Peer.SendTo(from, "welcome", new WelcomeMsg { Id = from });
                    BroadcastLobby();
                    break;
                }
                case "result":
                {
                    var r = JsonUtility.FromJson<ResultMsg>(json);
                    if (currentRound != null && r.Round == currentRound.Round) { results[from] = r.Acc; CheckAllIn(); }
                    break;
                }
                case "leave":
                    PlayerGone(from);
                    Peer.Kick(from);
                    break;
            }
        }

        void ClientHandle(string type, string json)
        {
            switch (type)
            {
                case "welcome": LocalId = JsonUtility.FromJson<WelcomeMsg>(json).Id; break;
                case "reject": End(JsonUtility.FromJson<TextMsg>(json).Text); break;
                case "kick": End("The host removed you from the lobby."); break;
                case "lobby":
                    Players.Clear();
                    Players.AddRange(JsonUtility.FromJson<LobbyMsg>(json).Players);
                    LobbyChanged?.Invoke();
                    break;
                case "start": Started = true; Started_?.Invoke(); break;
                case "round": RoundStarted?.Invoke(JsonUtility.FromJson<RoundData>(json)); break;
                case "results":
                {
                    var r = JsonUtility.FromJson<ResultsMsg>(json);
                    Players.Clear(); Players.AddRange(r.Players);
                    RoundResolved?.Invoke(r);
                    break;
                }
            }
        }

        void OnDisconnected(int id)
        {
            if (IsHost) PlayerGone(id);
            else End("Lost connection to the host.");
        }

        void End(string reason)
        {
            var e = Ended;
            Dispose();
            e?.Invoke(reason);
        }

        static string Clean(string n)
        {
            n = (n ?? "").Trim();
            if (n.Length == 0) n = "Player";
            return n.Length > 14 ? n.Substring(0, 14) : n;
        }

        // ------------ lobby (host) ------------
        void BroadcastLobby()
        {
            Peer.Broadcast("lobby", new LobbyMsg { Players = Players.ToArray() });
            LobbyChanged?.Invoke();
        }

        public void KickPlayer(int id)
        {
            if (!IsHost || id == 0 || Started) return;
            Peer.SendTo(id, "kick", null);
            Players.RemoveAll(p => p.Id == id);
            Peer.Kick(id);
            BroadcastLobby();
        }

        void PlayerGone(int id)
        {
            var p = Players.FirstOrDefault(x => x.Id == id);
            if (p == null) return;
            if (!Started) { Players.Remove(p); BroadcastLobby(); return; }
            p.Left = true;
            if (!p.Out) { p.Out = true; p.OutRound = round; }
            results.Remove(id);
            CheckAllIn();
        }

        public void StartMatch()
        {
            if (!IsHost || Started) return;
            Started = true;
            Peer.StopAccepting();
            startCount = Players.Count;
            Peer.Broadcast("start", null);
            Started_?.Invoke();
            round = 0;
            lineup = null;
            nextRoundAt = Time.unscaledTime + 1.0f;
        }

        // ------------ rounds (host) ------------
        void StartRound()
        {
            round++;
            lineup = RoundGen.NextLineup(lineup, round, rng);
            var names = PhotoLibrary.Names;
            string photo = names[rng.Next(names.Length)];
            var src = PhotoLibrary.Load(photo);
            var target = MakeTarget(src, lineup, rng);
            currentRound = new RoundData
            {
                Round = round, Photo = photo, Lineup = lineup.Select(f => (int)f).ToArray(), Target = target,
                Time = RoundGen.TimeFor(round, lineup.Count), Required = RoundGen.RequiredFor(round, BaseRequired)
            };
            results.Clear();
            // intro (~2.6s) + memorize (5s) + slide (1s) + play time + generous slack
            resolveDeadline = Time.unscaledTime + 2.6f + 5f + 1f + currentRound.Time + 10f;
            Peer.Broadcast("round", currentRound);
            RoundStarted?.Invoke(currentRound);
        }

        /// <summary>Random hidden chain that visibly differs from the untouched tiles.</summary>
        public static FilterStep[] MakeTarget(Img src, List<FilterId> lineup, System.Random rng)
        {
            var small = src;
            var defaults = Filters.Run(small, RoundGen.DefaultChain(lineup));
            FilterStep[] best = null; float bestAcc = 2f;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var t = RoundGen.RandomTarget(lineup, rng);
                var img = Filters.Run(small, t);
                float acc = Img.Accuracy(defaults, img);
                // also avoid targets that are almost black / white (not for pure B&W filters)
                if (acc < bestAcc) { bestAcc = acc; best = t; }
                if (acc < 0.95f) break;
            }
            return best;
        }

        public void SubmitResult(int roundNo, float acc)
        {
            if (Peer == null) return;
            if (IsHost)
            {
                if (currentRound != null && roundNo == currentRound.Round) { results[0] = acc; CheckAllIn(); }
            }
            else Peer.SendToHost("result", new ResultMsg { Round = roundNo, Acc = acc });
        }

        void CheckAllIn()
        {
            if (currentRound == null || resolveDeadline < 0) return;
            bool all = Players.Where(p => !p.Left).All(p => results.ContainsKey(p.Id));
            if (all) Resolve();
        }

        void Resolve()
        {
            resolveDeadline = -1;
            var rd = currentRound;
            int pts = RoundGen.PointsBase(rd.Lineup.Select(i => (FilterId)i));
            foreach (var p in Players)
            {
                float acc = results.TryGetValue(p.Id, out var a) ? a : 0f;
                if (p.Out) continue;           // frozen score, keeps playing for fun
                p.LastAcc = acc;
                if (acc >= rd.Required)
                {
                    p.Score += acc * pts;
                    p.LastClearedAcc = acc;
                }
                else { p.Out = true; p.OutRound = rd.Round; }
            }
            int alive = Players.Count(p => !p.Out);
            matchOver = startCount > 1 ? alive <= 1 : alive == 0;
            var ranked = Rank(Players);
            var msg = new ResultsMsg { Round = rd.Round, Players = ranked.ToArray(), MatchOver = matchOver };
            Peer.Broadcast("results", msg);
            RoundResolved?.Invoke(msg);
            if (!matchOver) nextRoundAt = Time.unscaledTime + 7.5f;
        }

        /// <summary>Top by frozen score; ties go to the better accuracy on the last cleared round, then the last round played.</summary>
        public static List<PlayerInfo> Rank(IEnumerable<PlayerInfo> players) =>
            players.OrderByDescending(p => Math.Round(p.Score, 3))
                   .ThenByDescending(p => p.LastClearedAcc)
                   .ThenByDescending(p => p.LastAcc)
                   .ToList();
    }
}
