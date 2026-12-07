using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace PhotoMania.Net
{
    [Serializable]
    public class Envelope { public string t; public string d; }

    /// <summary>
    /// Minimal peer-to-peer transport: one player hosts (listens), the others connect directly.
    /// Newline-delimited JSON over TCP. Everything is dispatched on the main thread via Poll().
    /// </summary>
    public sealed class NetPeer : IDisposable
    {
        public const int BasePort = 7700;
        public const int DefaultPort = 7777;

        sealed class Conn
        {
            public int Id;
            public TcpClient Client;
            public StreamWriter Writer;
            public Thread Reader;
            public readonly object Lock = new object();
            public volatile bool Alive = true;
        }

        public bool IsHost { get; private set; }
        public int Port { get; private set; }
        public bool Connected => IsHost || (server != null && server.Alive);

        /// <summary>(connectionId, type, json). Host: connectionId of the sender. Client: always 0.</summary>
        public event Action<int, string, string> Message;
        public event Action<int> Disconnected;
        public event Action<int> ClientConnected;

        TcpListener listener;
        Thread acceptThread;
        readonly Dictionary<int, Conn> clients = new Dictionary<int, Conn>();
        Conn server;
        int nextId = 1;
        volatile bool accepting;
        readonly ConcurrentQueue<Action> inbox = new ConcurrentQueue<Action>();

        // ---------------- host ----------------
        public bool Host()
        {
            IsHost = true;
            for (int p = DefaultPort; p < BasePort + 250; p++)
            {
                try
                {
                    listener = new TcpListener(IPAddress.Any, p);
                    listener.Start();
                    Port = p;
                    break;
                }
                catch (SocketException) { listener = null; }
            }
            if (listener == null) return false;
            accepting = true;
            acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "PM-Accept" };
            acceptThread.Start();
            return true;
        }

        void AcceptLoop()
        {
            while (accepting)
            {
                try
                {
                    var tcp = listener.AcceptTcpClient();
                    if (!accepting) { tcp.Close(); break; }
                    tcp.NoDelay = true;
                    Conn c;
                    lock (clients) { c = new Conn { Id = nextId++, Client = tcp }; clients[c.Id] = c; }
                    StartConn(c);
                    int id = c.Id;
                    inbox.Enqueue(() => ClientConnected?.Invoke(id));
                }
                catch (Exception) { if (!accepting) break; }
            }
        }

        /// <summary>After the match starts nobody else can join.</summary>
        public void StopAccepting()
        {
            accepting = false;
            try { listener?.Stop(); } catch { }
        }

        // ---------------- client ----------------
        public bool Join(IPAddress ip, int port, int timeoutMs = 4000)
        {
            IsHost = false;
            var tcp = new TcpClient { NoDelay = true };
            try
            {
                var ar = tcp.BeginConnect(ip, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) { tcp.Close(); return false; }
                tcp.EndConnect(ar);
            }
            catch (Exception) { tcp.Close(); return false; }
            server = new Conn { Id = 0, Client = tcp };
            StartConn(server);
            return true;
        }

        void StartConn(Conn c)
        {
            var stream = c.Client.GetStream();
            c.Writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            c.Reader = new Thread(() => ReadLoop(c)) { IsBackground = true, Name = "PM-Read" + c.Id };
            c.Reader.Start();
        }

        void ReadLoop(Conn c)
        {
            try
            {
                var reader = new StreamReader(c.Client.GetStream(), new UTF8Encoding(false));
                while (c.Alive)
                {
                    string line = reader.ReadLine();
                    if (line == null) break;
                    if (line.Length == 0) continue;
                    Envelope env;
                    try { env = JsonUtility.FromJson<Envelope>(line); } catch { continue; }
                    if (env == null || string.IsNullOrEmpty(env.t)) continue;
                    int id = c.Id;
                    inbox.Enqueue(() => Message?.Invoke(id, env.t, env.d));
                }
            }
            catch (Exception) { }
            Drop(c);
        }

        void Drop(Conn c)
        {
            if (!c.Alive) return;
            c.Alive = false;
            try { c.Client.Close(); } catch { }
            if (IsHost) lock (clients) clients.Remove(c.Id);
            int id = c.Id;
            inbox.Enqueue(() => Disconnected?.Invoke(id));
        }

        // ---------------- sending ----------------
        static string Pack(string type, object payload)
        {
            var env = new Envelope { t = type, d = payload == null ? "" : JsonUtility.ToJson(payload) };
            return JsonUtility.ToJson(env);
        }

        void Write(Conn c, string line)
        {
            if (c == null || !c.Alive) return;
            try { lock (c.Lock) c.Writer.WriteLine(line); }
            catch (Exception) { Drop(c); }
        }

        public void SendToHost(string type, object payload) => Write(server, Pack(type, payload));

        public void SendTo(int id, string type, object payload)
        {
            Conn c; lock (clients) clients.TryGetValue(id, out c);
            Write(c, Pack(type, payload));
        }

        public void Broadcast(string type, object payload)
        {
            string line = Pack(type, payload);
            List<Conn> list; lock (clients) list = clients.Values.ToList();
            foreach (var c in list) Write(c, line);
        }

        public void Kick(int id)
        {
            Conn c; lock (clients) clients.TryGetValue(id, out c);
            if (c != null) Drop(c);
        }

        public void Poll()
        {
            while (inbox.TryDequeue(out var a))
            {
                try { a(); } catch (Exception e) { Debug.LogException(e); }
            }
        }

        public void Dispose()
        {
            StopAccepting();
            List<Conn> list; lock (clients) list = clients.Values.ToList();
            foreach (var c in list) { c.Alive = false; try { c.Client.Close(); } catch { } }
            if (server != null) { server.Alive = false; try { server.Client.Close(); } catch { } }
            Message = null; Disconnected = null; ClientConnected = null;
        }

        // ---------------- join codes ----------------
        const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; // Crockford base32

        public static IPAddress LocalAddress()
        {
            IPAddress best = null; int bestScore = -1;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var props = ni.GetIPProperties();
                    bool gateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var b = ua.Address.GetAddressBytes();
                        if (b[0] == 169 && b[1] == 254) continue;
                        int score = (gateway ? 10 : 0) + (b[0] == 192 && b[1] == 168 ? 3 : b[0] == 10 ? 2 : 1);
                        if (score > bestScore) { best = ua.Address; bestScore = score; }
                    }
                }
            }
            catch { }
            return best ?? IPAddress.Loopback;
        }

        public static string MakeCode(IPAddress ip, int port)
        {
            var b = ip.GetAddressBytes();
            ulong v = ((ulong)b[0] << 32) | ((ulong)b[1] << 24) | ((ulong)b[2] << 16) | ((ulong)b[3] << 8) | (ulong)(byte)((port - BasePort) & 0xFF);
            var sb = new StringBuilder();
            for (int i = 7; i >= 0; i--) sb.Append(Alphabet[(int)((v >> (i * 5)) & 31)]);
            return sb.ToString(0, 4) + "-" + sb.ToString(4, 4);
        }

        /// <summary>Accepts a join code (XXXX-XXXX) or a plain "ip[:port]".</summary>
        public static bool ParseCode(string code, out IPAddress ip, out int port)
        {
            ip = null; port = DefaultPort;
            if (string.IsNullOrWhiteSpace(code)) return false;
            code = code.Trim();
            if (code.Contains("."))
            {
                var parts = code.Split(':');
                if (!IPAddress.TryParse(parts[0], out ip)) return false;
                if (parts.Length > 1 && !int.TryParse(parts[1], out port)) return false;
                return true;
            }
            var clean = code.ToUpperInvariant().Replace("-", "").Replace(" ", "").Replace('O', '0').Replace('I', '1').Replace('L', '1');
            if (clean.Length != 8) return false;
            ulong v = 0;
            foreach (char ch in clean)
            {
                int idx = Alphabet.IndexOf(ch);
                if (idx < 0) return false;
                v = (v << 5) | (ulong)(uint)idx;
            }
            ip = new IPAddress(new[] { (byte)(v >> 32), (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8) });
            port = BasePort + (int)(v & 0xFF);
            return true;
        }
    }
}
