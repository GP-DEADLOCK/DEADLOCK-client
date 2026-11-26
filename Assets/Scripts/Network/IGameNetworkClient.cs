using System;
using HalliGalli.Core;

namespace HalliGalli.Network
{
    /// <summary>
    /// Client-side game connection. Implemented by TcpGameClient (C++ server) and LocalGameSimulator (offline + bots).
    /// The UI only talks to this interface. All events are raised on the Unity main thread, from inside Tick().
    /// </summary>
    public interface IGameNetworkClient
    {
        /// <summary>Authoritative full state (STATE_SNAPSHOT).</summary>
        event Action<GameStateSnapshot> OnStateUpdated;
        /// <summary>Judgment of any player's RingBell (BELL_RESULT).</summary>
        event Action<BellResult> OnBellResult;
        /// <summary>Final rankings (GAME_OVER).</summary>
        event Action<GameOverResult> OnGameOver;

        /// <summary>Everything else for the event log: flips, rounds, penalties... (GAME_EVENT).</summary>
        event Action<GameEventMessage> OnGameEvent;
        event Action<string> OnStatusChanged;
        /// <summary>Which playerId we are (WELCOME, or matched by name in the first STATE).</summary>
        event Action<int> OnLocalPlayerAssigned;
        /// <summary>
        /// The connection ended unexpectedly (refused, timed out, closed by the server, protocol error).
        /// The argument is a human-readable reason. It is NOT raised for a Disconnect() the client asked for.
        /// </summary>
        event Action<string> OnDisconnected;

        bool IsConnected { get; }

        /// <summary>Join the table. TCP: connects if needed, then sends JOIN. Local: deals and starts the game.</summary>
        void SendJoin(string playerName);
        void SendFlipCard(int playerId);
        /// <param name="knownStateVersion">The judgment round the client saw when the player rang.</param>
        void SendRingBell(int playerId, long knownStateVersion);
        void Disconnect();

        /// <summary>Called every frame by GameController on the main thread.</summary>
        void Tick(float deltaTime);
    }

    /// <summary>
    /// Marker: this client accepts actions on behalf of any player (debug keys 1-8 for hot-seat race tests).
    /// Real servers must never implement it.
    /// </summary>
    public interface IDebugImpersonationClient { }
}
