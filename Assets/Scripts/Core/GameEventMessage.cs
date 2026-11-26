using System;

namespace HalliGalli.Core
{
    /// <summary>Kinds of server judgment / notification events. Serialized as ints.</summary>
    public enum GameEventType
    {
        Info = 0,
        CardRevealed = 1,
        BellHit = 2,              // valid hit; rank = order in the judgment round
        ConsecutiveBonus = 3,     // rank = consecutive-hit streak length
        Penalty = 4,              // False Ring (no fruit is a positive multiple of 5)
        PlayerEliminated = 5,
        PlayerDisconnected = 6,
        GameStarted = 7,
        GameEnded = 8,
        NullHit = 9,              // sets exist but no permissions left (or stale version): 0 pts
        PrematureFlipPenalty = 10,
        BellRoundStarted = 11,    // completedSets changed -> new permissions
        PermissionsExpired = 12,
    }

    /// <summary>A real-time judgment result pushed by the server, shown in the EventLogFeed.</summary>
    [Serializable]
    public class GameEventMessage
    {
        public long stateVersion;
        public GameEventType eventType;
        public int playerId = -1;
        public int rank;        // for BellHit: 1 = first hit
        public int scoreDelta;
        public string message;  // optional server-provided text; client formats one if empty
    }
}
