using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using HalliGalli.Core;
using UnityEngine;

namespace HalliGalli.Network
{
    /// <summary>
    /// IGameNetworkClient for the C++20 dedicated server.
    ///
    /// Transport: TCP, newline-delimited JSON (one object per line, see Packets.cs).
    /// Threads:   connect is async; a dedicated background thread blocks on the socket, splits lines and
    ///            pushes raw JSON into a ConcurrentQueue. Tick() (called from GameController.Update) parses
    ///            and dispatches on the Unity main thread. Sends happen on the main thread, under a lock.
    /// Failures:  connect timeout, refused connection, server close, socket error, oversized/garbage
    ///            packets and (during play) an idle server all end in a single OnDisconnected(reason).
    /// </summary>
    public class TcpGameClient : IGameNetworkClient
    {
        public float ConnectTimeoutSeconds = 5f;
        /// <summary>While a game is Playing, the server sends STATE on every flip. Silence this long = dead server. 0 disables.</summary>
        public float PlayingIdleTimeoutSeconds = 30f;
        public int WriteTimeoutMs = 5000;
        const int MaxLineBytes = 1 << 20; // a 1 MiB line without '\n' is a protocol error

        public event Action<GameStateSnapshot> OnStateUpdated;
        public event Action<BellResult> OnBellResult;
        public event Action<GameOverResult> OnGameOver;
        public event Action<GameEventMessage> OnGameEvent;
        public event Action<string> OnStatusChanged;
        public event Action<int> OnLocalPlayerAssigned;
        public event Action<string> OnDisconnected;

        readonly string host;
        readonly int port;

        // background thread -> main thread
        readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        readonly ConcurrentQueue<string> statusQueue = new ConcurrentQueue<string>();
        string failureReason;               // first failure wins (Interlocked)
        long lastReceiveUtcTicks;

        readonly object writeLock = new object();
        TcpClient client;
        volatile NetworkStream stream;
        Thread readThread;
        volatile bool running;
        volatile bool closedByUser;
        bool started, disconnectRaised;

        // protocol / session state (main thread only)
        string joinName;
        bool joinSent;
        int localPlayerId = -1;
        GameStateSnapshot last;
        long localSequence;
        bool gameOverReceived;
        readonly HashSet<string> warnedTypes = new HashSet<string>();

        public bool IsConnected => running && stream != null;

        public TcpGameClient(string host, int port)
        {
            this.host = host;
            this.port = port;
        }

        // ================================================================== IGameNetworkClient

        public void SendJoin(string playerName)
        {
            joinName = playerName;
            joinSent = false;
            if (!started)
            {
                started = true;
                _ = ConnectAsync();
            }
        }

        public void SendFlipCard(int playerId) => Send(new FlipPacket { playerId = playerId });

        public void SendRingBell(int playerId, long knownStateVersion) =>
            Send(new BellPacket { playerId = playerId, stateVersion = knownStateVersion });

        /// <summary>Intentional disconnect (Leave / Cancel). Does not raise OnDisconnected.</summary>
        public void Disconnect()
        {
            closedByUser = true;
            CloseSocket();
        }

        public void Tick(float deltaTime)
        {
            while (statusQueue.TryDequeue(out var s)) OnStatusChanged?.Invoke(s);

            if (IsConnected && joinName != null && !joinSent)
            {
                joinSent = true;
                Send(new JoinPacket { name = joinName });
            }

            // Drain everything that arrived, even if the socket has since died (e.g. GAME_OVER then close).
            while (inbox.TryDequeue(out var line))
            {
                try { Dispatch(line); }
                catch (Exception e) { Debug.LogWarning($"[TcpGameClient] Failed to handle packet: {e.Message}\n{line}"); }
                if (disconnectRaised) return;
            }

            if (running && PlayingIdleTimeoutSeconds > 0f && last != null && last.gamePhase == GamePhase.Playing)
            {
                double idle = (DateTime.UtcNow.Ticks - Interlocked.Read(ref lastReceiveUtcTicks)) / (double)TimeSpan.TicksPerSecond;
                if (idle > PlayingIdleTimeoutSeconds) Fail($"Server timed out (no data for {PlayingIdleTimeoutSeconds:0}s)");
            }

            var reason = Volatile.Read(ref failureReason);
            if (reason != null && !disconnectRaised && !closedByUser)
            {
                disconnectRaised = true;
                CloseSocket();
                OnDisconnected?.Invoke(gameOverReceived ? "Server closed the connection after the game ended" : reason);
            }
        }

        // ================================================================== connection

        async Task ConnectAsync()
        {
            statusQueue.Enqueue($"Connecting to {host}:{port}...");
            var c = new TcpClient { NoDelay = true }; // Nagle off: bell timing matters
            try
            {
                var connect = c.ConnectAsync(host, port);
                var winner = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(ConnectTimeoutSeconds)));
                if (winner != connect)
                {
                    c.Close();
                    Fail($"Connection to {host}:{port} timed out after {ConnectTimeoutSeconds:0}s");
                    return;
                }
                await connect; // surfaces refused / unreachable
            }
            catch (Exception e)
            {
                c.Close();
                Fail($"Could not connect to {host}:{port} ({Describe(e)})");
                return;
            }

            if (closedByUser) { c.Close(); return; }

            c.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true); // OS-level dead-peer detection
            client = c;
            var s = c.GetStream();
            s.WriteTimeout = WriteTimeoutMs;
            stream = s;
            Interlocked.Exchange(ref lastReceiveUtcTicks, DateTime.UtcNow.Ticks);
            running = true;
            statusQueue.Enqueue($"Connected to {host}:{port}. Joining...");

            readThread = new Thread(ReadLoop) { IsBackground = true, Name = "HalliGalli TCP reader" };
            readThread.Start(s);
        }

        /// <summary>Background thread: blocking reads, split on '\n', enqueue complete lines.</summary>
        void ReadLoop(object state)
        {
            var s = (NetworkStream)state;
            var buffer = new byte[8192];
            var line = new MemoryStream();
            try
            {
                while (running)
                {
                    int n = s.Read(buffer, 0, buffer.Length);
                    if (n == 0) { Fail("Server closed the connection"); return; }
                    Interlocked.Exchange(ref lastReceiveUtcTicks, DateTime.UtcNow.Ticks);

                    int start = 0;
                    for (int i = 0; i < n; i++)
                    {
                        if (buffer[i] != (byte)'\n') continue;
                        line.Write(buffer, start, i - start);
                        EnqueueLine(line);
                        start = i + 1;
                    }
                    line.Write(buffer, start, n - start);
                    if (line.Length > MaxLineBytes) { Fail("Protocol error: packet exceeds 1 MiB without a newline"); return; }
                }
            }
            catch (Exception e)
            {
                if (running) Fail($"Connection lost ({Describe(e)})");
            }
        }

        void EnqueueLine(MemoryStream line)
        {
            // '\n' never occurs inside a UTF-8 multi-byte sequence, so byte-splitting is safe. Trim drops '\r'.
            string json = Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length).Trim();
            line.SetLength(0);
            if (json.Length > 0) inbox.Enqueue(json);
        }

        void Send(object packet)
        {
            var s = stream;
            if (s == null || !running) return;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet) + "\n"); // ToJson is single-line
            try
            {
                lock (writeLock) s.Write(bytes, 0, bytes.Length);
            }
            catch (Exception e)
            {
                Fail($"Send failed ({Describe(e)})");
            }
        }

        void Fail(string reason)
        {
            if (closedByUser) return;
            Interlocked.CompareExchange(ref failureReason, reason, null);
            running = false;
        }

        void CloseSocket()
        {
            running = false;
            var s = stream;
            stream = null;
            try { s?.Close(); } catch { }
            try { client?.Close(); } catch { } // unblocks the reader thread
            client = null;
        }

        static string Describe(Exception e)
        {
            while (e.InnerException != null && (e is AggregateException || e is IOException)) e = e.InnerException;
            return e is SocketException se ? $"{se.SocketErrorCode}" : e.Message;
        }

        // ================================================================== dispatch (main thread)

        static readonly Regex GamePhaseString = new Regex("\"gamePhase\"\\s*:\\s*\"(\\w+)\"");

        void Dispatch(string json)
        {
            var header = JsonUtility.FromJson<PacketHeader>(json);
            switch (header?.type)
            {
                case PacketType.State: HandleState(json); break;
                case PacketType.BellResult: HandleBellResult(JsonUtility.FromJson<BellResPacket>(json)); break;
                case PacketType.GameOver: HandleGameOver(JsonUtility.FromJson<GameOverPacket>(json)); break;
                case PacketType.Welcome: AssignLocalPlayer(JsonUtility.FromJson<WelcomePacket>(json).playerId); break;
                case PacketType.Error:
                    OnStatusChanged?.Invoke($"<color=#FF6B6B>Server: {JsonUtility.FromJson<ErrorPacket>(json).message}</color>");
                    break;
                default:
                    if (warnedTypes.Add(header?.type ?? "<null>"))
                        Debug.LogWarning($"[TcpGameClient] Ignoring unknown packet type '{header?.type}': {json}");
                    break;
            }
        }

        void HandleState(string json)
        {
            // Accept "gamePhase":"Playing" as well as the numeric form.
            json = GamePhaseString.Replace(json, m =>
                Enum.TryParse(m.Groups[1].Value, true, out GamePhase p) ? $"\"gamePhase\":{(int)p}" : m.Value);

            var snap = JsonUtility.FromJson<GameStateSnapshot>(json);
            if (snap.playerStates == null) snap.playerStates = new List<PlayerState>();
            foreach (var p in snap.playerStates) if (p.currentFaceUpCard == null) p.currentFaceUpCard = new CardData();

            if (localPlayerId < 0 && joinName != null)
            {
                var mine = snap.playerStates.FindAll(p => p.playerName == joinName);
                if (mine.Count == 1) AssignLocalPlayer(mine[0].playerId);
            }

            EmitStateDiffEvents(last, snap);
            last = snap;
            PublishState();
        }

        void HandleBellResult(BellResPacket b)
        {
            HitOutcome outcome =
                b.result == BellResultCode.Success ? HitOutcome.Valid :
                b.result == BellResultCode.Penalty ? HitOutcome.FalseRing : HitOutcome.NullHit;
            int bonus = outcome == HitOutcome.Valid ? Math.Max(0, b.bonus) : 0;

            var result = new BellResult
            {
                playerId = b.playerId,
                outcome = outcome,
                rank = b.rank,
                rankPoints = outcome == HitOutcome.Valid ? b.pointsDelta - bonus : 0,
                bonus = bonus,
                scoreDelta = b.pointsDelta,
                stateVersion = b.stateVersion != 0 ? b.stateVersion : last?.stateVersion ?? 0,
            };

            // Log lines (the server sends no separate log events).
            if (outcome == HitOutcome.Valid)
            {
                Emit(GameEventType.BellHit, b.playerId, b.rank, result.rankPoints, null); // rank 0 = server didn't say
                if (bonus > 0) Emit(GameEventType.ConsecutiveBonus, b.playerId, 0, bonus, null);
            }
            else if (outcome == HitOutcome.FalseRing) Emit(GameEventType.Penalty, b.playerId, 0, b.pointsDelta, null);
            else Emit(GameEventType.NullHit, b.playerId, 0, 0, null);

            OnBellResult?.Invoke(result);

            // Patch our copy of the state right away so scores and permissions update before the next STATE.
            if (last != null)
            {
                if (b.remainingPermissions >= 0) last.remainingBellPermissions = b.remainingPermissions;
                if (b.scores != null && b.scores.Length > 0)
                {
                    foreach (var p in last.playerStates)
                        if (p.playerId >= 0 && p.playerId < b.scores.Length) p.score = b.scores[p.playerId];
                }
                else
                {
                    var p = last.FindPlayer(b.playerId);
                    if (p != null) p.score += b.pointsDelta;
                }
                PublishState();
            }
        }

        void HandleGameOver(GameOverPacket g)
        {
            gameOverReceived = true;
            var rankings = g.rankings ?? new List<PlayerState>();
            foreach (var r in rankings)
            {
                var known = last?.FindPlayer(r.playerId);
                if (string.IsNullOrEmpty(r.playerName)) r.playerName = known?.playerName ?? $"Player {r.playerId + 1}";
                if (r.currentFaceUpCard == null) r.currentFaceUpCard = new CardData();
            }
            rankings.Sort((a, b) => b.score.CompareTo(a.score)); // stable enough. The server should already send them sorted.

            if (last != null)
            {
                last.gamePhase = GamePhase.GameOver;
                last.currentTurnPlayerId = -1;
                PublishState();
            }
            Emit(GameEventType.GameEnded, -1, 0, 0,
                rankings.Count > 0 ? $"Game over! Winner: {rankings[0].playerName} ({rankings[0].score} pts)" : "Game over!");
            OnGameOver?.Invoke(new GameOverResult
            {
                winnerPlayerId = rankings.Count > 0 ? rankings[0].playerId : -1,
                rankings = rankings,
            });
        }

        // ================================================================== helpers

        void AssignLocalPlayer(int id)
        {
            if (id == localPlayerId) return;
            localPlayerId = id;
            OnLocalPlayerAssigned?.Invoke(id);
        }

        /// <summary>Hands the UI a private copy with a client-side sequence (TCP is ordered, so arrival order is authoritative).</summary>
        void PublishState()
        {
            var copy = JsonUtility.FromJson<GameStateSnapshot>(JsonUtility.ToJson(last));
            copy.sequence = ++localSequence;
            OnStateUpdated?.Invoke(copy);
        }

        /// <summary>Derives log lines from STATE changes: game start, flips, new bell rounds, disconnects.</summary>
        void EmitStateDiffEvents(GameStateSnapshot prev, GameStateSnapshot now)
        {
            if (now.gamePhase == GamePhase.Playing && (prev == null || prev.gamePhase == GamePhase.Lobby))
                Emit(GameEventType.GameStarted, -1, 0, 0, $"Game started: {now.PlayerCount} players");
            if (prev == null) return;

            foreach (var p in now.playerStates)
            {
                var before = prev.FindPlayer(p.playerId);
                if (p.HasFaceUpCard && (before == null || before.currentFaceUpCard == null || before.currentFaceUpCard.cardId != p.currentFaceUpCard.cardId))
                    Emit(GameEventType.CardRevealed, p.playerId, 0, 0, $"{p.playerName} flips {p.currentFaceUpCard}");
                if (before != null && before.isConnected && !p.isConnected)
                    Emit(GameEventType.PlayerDisconnected, p.playerId, 0, 0, $"{p.playerName} disconnected");
            }

            if (now.stateVersion != prev.stateVersion && now.remainingBellPermissions > 0)
                Emit(GameEventType.BellRoundStarted, -1, 0, 0, $"Bell round #{now.stateVersion}: {now.remainingBellPermissions} permission(s)");
        }

        void Emit(GameEventType type, int playerId, int rank, int delta, string message)
        {
            OnGameEvent?.Invoke(new GameEventMessage
            {
                stateVersion = last?.stateVersion ?? 0,
                eventType = type,
                playerId = playerId,
                rank = rank,
                scoreDelta = delta,
                message = message,
            });
        }
    }
}
