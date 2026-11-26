using System;
using System.Collections.Generic;

namespace HalliGalli.Core
{
    /// <summary>
    /// Authoritative full-state packet. Field names are the JSON keys the C++ server must emit
    /// (Unity JsonUtility: public fields only, enums as ints, no dictionaries).
    /// </summary>
    [Serializable]
    public class GameStateSnapshot
    {
        /// <summary>Judgment-round version: increments only when completedSets changes. Bell hits must quote it.</summary>
        public long stateVersion;
        /// <summary>Monotonic per-snapshot counter. Clients drop snapshots with a sequence &lt;= the one they hold.</summary>
        public long sequence;
        public int currentTurnPlayerId = -1;
        /// <summary>Total of each fruit across all face-up cards, indexed by FruitType.</summary>
        public int[] fruitTotals = new int[FruitTypeExtensions.FruitTypeCount];
        /// <summary>Completed sets (multiples of 5) per fruit, indexed by FruitType.</summary>
        public int[] completedSets = new int[FruitTypeExtensions.FruitTypeCount];
        public int remainingBellPermissions;
        public List<PlayerState> playerStates = new List<PlayerState>();
        public GamePhase gamePhase = GamePhase.Lobby;

        public int PlayerCount => playerStates?.Count ?? 0;
        public int ActiveFruitCount => FruitTypeExtensions.ActiveFruitCount(PlayerCount);

        public PlayerState FindPlayer(int playerId)
        {
            if (playerStates == null) return null;
            foreach (var p in playerStates) if (p.playerId == playerId) return p;
            return null;
        }
    }
}
