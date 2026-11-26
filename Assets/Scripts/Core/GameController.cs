using System;
using HalliGalli.Network;
using UnityEngine;

namespace HalliGalli.Core
{
    /// <summary>
    /// Owns the active IGameNetworkClient (local simulator or TCP server), keeps the latest
    /// authoritative snapshot, and re-broadcasts state/results to the UI on the main thread.
    /// </summary>
    [DefaultExecutionOrder(-100)] // Instance must exist before UI panels subscribe in Awake
    public class GameController : MonoBehaviour
    {
        public static GameController Instance { get; private set; }

        public event Action<GameStateSnapshot> SnapshotApplied;
        public event Action<GameEventMessage> GameEventReceived;
        public event Action<BellResult> BellResultReceived;
        public event Action<GameOverResult> GameOverReceived;
        public event Action<string> StatusChanged;
        /// <summary>The connection dropped unexpectedly. The session is already torn down. The argument is the reason.</summary>
        public event Action<string> SessionLost;

        public bool HasSession => Client != null;

        public GameStateSnapshot CurrentState { get; private set; }
        public int LocalPlayerId { get; private set; } = -1;
        public IGameNetworkClient Client { get; private set; }

        /// <summary>True when debug keys may act for other players (local simulator only).</summary>
        public bool AllowsDebugImpersonation => Client is IDebugImpersonationClient;

        public bool IsLocalTurn => CurrentState != null && CurrentState.gamePhase == GamePhase.Playing
                                   && CurrentState.currentTurnPlayerId == LocalPlayerId;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            EndSession();
            if (Instance == this) Instance = null;
        }

        void Update() => Client?.Tick(Time.deltaTime);

        public void StartSession(IGameNetworkClient client, string playerName)
        {
            EndSession();
            CurrentState = null;
            LocalPlayerId = -1;
            Client = client;
            client.OnStateUpdated += ApplySnapshot;
            client.OnGameEvent += OnGameEvent;
            client.OnBellResult += OnBellResult;
            client.OnGameOver += OnGameOver;
            client.OnStatusChanged += OnStatus;
            client.OnLocalPlayerAssigned += OnLocalPlayerAssigned;
            client.OnDisconnected += OnDisconnected;
            client.SendJoin(playerName);
        }

        public void EndSession()
        {
            if (Client == null) return;
            var c = Client;
            Client = null;
            c.OnStateUpdated -= ApplySnapshot;
            c.OnGameEvent -= OnGameEvent;
            c.OnBellResult -= OnBellResult;
            c.OnGameOver -= OnGameOver;
            c.OnStatusChanged -= OnStatus;
            c.OnLocalPlayerAssigned -= OnLocalPlayerAssigned;
            c.OnDisconnected -= OnDisconnected;
            c.Disconnect();
        }

        void OnDisconnected(string reason)
        {
            EndSession();
            SessionLost?.Invoke(reason);
        }

        // ------------------------------------------------------------------ player actions

        /// <summary>Local player's RingBell (Spacebar or Bell click). The server judges it.</summary>
        public void RequestRingBell() => RingBellAs(LocalPlayerId);

        /// <summary>Debug keys 1-8: ring the bell on behalf of any player (local simulator only).</summary>
        public void DebugRingBellAs(int playerId)
        {
            if (AllowsDebugImpersonation) RingBellAs(playerId);
        }

        void RingBellAs(int playerId)
        {
            if (Client == null || CurrentState == null) return;
            if (CurrentState.gamePhase != GamePhase.Playing && CurrentState.gamePhase != GamePhase.Ending) return;
            Client.SendRingBell(playerId, CurrentState.stateVersion);
        }

        /// <summary>Local player's FlipCard (Enter or deck click). Only sent on their turn.</summary>
        public void RequestFlipCard()
        {
            if (Client == null || !IsLocalTurn) return;
            Client.SendFlipCard(LocalPlayerId);
        }

        // ------------------------------------------------------------------ inbound

        void ApplySnapshot(GameStateSnapshot snapshot)
        {
            if (snapshot == null) return;
            if (CurrentState != null && snapshot.sequence <= CurrentState.sequence) return; // stale / out of order
            CurrentState = snapshot;
            SnapshotApplied?.Invoke(snapshot);
        }

        void OnLocalPlayerAssigned(int id) => LocalPlayerId = id;
        void OnGameEvent(GameEventMessage evt) => GameEventReceived?.Invoke(evt);
        void OnBellResult(BellResult r) => BellResultReceived?.Invoke(r);
        void OnGameOver(GameOverResult r) => GameOverReceived?.Invoke(r);
        void OnStatus(string status) => StatusChanged?.Invoke(status);
    }
}
