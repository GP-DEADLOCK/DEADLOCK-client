using System;
using System.Collections.Generic;

namespace HalliGalli.Core
{
    /// <summary>
    /// Judgment of one RingBell request (BELL_RESULT packet). Sent for every player's ring, so all
    /// clients can show bell feedback. scoreDelta = rankPoints + bonus (or the negative penalty).
    /// </summary>
    [Serializable]
    public class BellResult
    {
        public int playerId;
        public HitOutcome outcome;   // serialized as int: Valid=0, NullHit=1, StaleVersion=2, FalseRing=3
        public int rank;
        public int rankPoints;
        public int bonus;
        public int scoreDelta;
        public long stateVersion;    // judgment round the server evaluated against

        public bool IsScore => outcome == HitOutcome.Valid;
        public bool IsPenalty => outcome == HitOutcome.FalseRing;
        public bool IsNull => outcome == HitOutcome.NullHit || outcome == HitOutcome.StaleVersion;
    }

    /// <summary>Final standings (GAME_OVER packet). rankings is already sorted by score, descending.</summary>
    [Serializable]
    public class GameOverResult
    {
        public int winnerPlayerId = -1;
        public List<PlayerState> rankings = new List<PlayerState>();
    }
}
