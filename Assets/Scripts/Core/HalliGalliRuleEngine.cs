using System;
using System.Collections.Generic;
using System.Linq;

namespace HalliGalli.Core
{
    // =====================================================================================
    // Pure C# rule engine. NO UnityEngine dependency: it mirrors the C++20 server logic 1:1
    // and can be unit-tested, run headless, or swapped for server packets.
    // All mutations go through Flip() / HitBell() / ForceFinish(). Read state via CreateSnapshot().
    // =====================================================================================

    /// <summary>Tunable rule values. Keep in sync with the server config.</summary>
    [Serializable]
    public class RuleConfig
    {
        /// <summary>Points by hit order inside one judgment round. Ranks past the end reuse the last value.</summary>
        public int[] hitRankScores = { 30, 20, 15, 10, 5 };
        public int consecutiveHitBonus = 10;
        public int falseRingPenalty = 10;
        public int prematureFlipPenalty = 15;
        public int setSize = 5;

        public static int CardsPerPlayer(int playerCount) => playerCount == 2 ? 28 : playerCount == 3 ? 18 : 14;

        public int RankScore(int rank) => hitRankScores[Math.Min(rank, hitRankScores.Length) - 1];
    }

    public enum FlipOutcome { Flipped, GameNotRunning, UnknownPlayer, NotYourTurn, NoCards }

    public enum HitOutcome
    {
        Valid = 0,      // permission consumed, rank points (+ optional consecutive bonus)
        NullHit = 1,    // sets exist but permissions are exhausted: 0 pts, no penalty
        StaleVersion = 2, // sets exist, permissions remain, but the client judged an older round: 0 pts, no penalty
        FalseRing = 3,  // no fruit is a positive multiple of 5: penalty
        GameNotRunning,
        UnknownPlayer,
    }

    public readonly struct FlipResult
    {
        public readonly FlipOutcome Outcome;
        public readonly CardData Card;
        public readonly int PenaltyApplied;       // 0 or -prematureFlipPenalty
        public readonly bool NewJudgmentRound;    // completedSets changed -> stateVersion++
        public FlipResult(FlipOutcome o, CardData c = null, int penalty = 0, bool newRound = false)
        { Outcome = o; Card = c; PenaltyApplied = penalty; NewJudgmentRound = newRound; }
    }

    public readonly struct HitResult
    {
        public readonly HitOutcome Outcome;
        public readonly int Rank;        // 1-based rank in the current judgment round (Valid only)
        public readonly int RankPoints;
        public readonly int Bonus;       // consecutive-hit bonus (Valid only)
        public int TotalDelta => RankPoints + Bonus;
        public HitResult(HitOutcome o, int rank = 0, int points = 0, int bonus = 0)
        { Outcome = o; Rank = rank; RankPoints = points; Bonus = bonus; }
    }

    public class HalliGalliRuleEngine
    {
        /// <summary>Classic per-fruit count distribution (14 cards). Decks cycle through it, so every card has 1-5 fruits.</summary>
        static readonly int[] CountPattern = { 1, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 5 };

        public RuleConfig Config { get; }
        /// <summary>Raised synchronously for every judgment/notification (same shape as server GAME_EVENT packets).</summary>
        public event Action<GameEventMessage> EventRaised;

        readonly List<PlayerState> players = new List<PlayerState>();
        readonly List<Queue<CardData>> hands = new List<Queue<CardData>>();
        readonly int[] fruitTotals = new int[FruitTypeExtensions.FruitTypeCount];
        int[] completedSets = new int[FruitTypeExtensions.FruitTypeCount];
        Random rng;

        int currentTurnIndex = -1;
        int hitRankInRound;
        int lastValidHitterId = -1;
        int consecutiveHits;

        public GamePhase Phase { get; private set; } = GamePhase.Lobby;
        /// <summary>Judgment-round version. Increments ONLY when completedSets changes. Bell hits must quote it.</summary>
        public long StateVersion { get; private set; }
        /// <summary>Increments on every state mutation, for snapshot ordering. It is not part of the rules.</summary>
        public long Sequence { get; private set; }
        public int RemainingBellPermissions { get; private set; }
        public int PlayerCount => players.Count;
        public int ActiveFruitCount { get; private set; }
        public int CurrentTurnPlayerId => currentTurnIndex >= 0 ? players[currentTurnIndex].playerId : -1;
        public int CompletedSetsSum => completedSets.Sum();
        public IReadOnlyList<int> FruitTotals => fruitTotals;
        public IReadOnlyList<int> CompletedSets => completedSets;

        public HalliGalliRuleEngine(RuleConfig config = null) => Config = config ?? new RuleConfig();

        // ------------------------------------------------------------------ 1. setup & dealing

        /// <summary>Creates players (ids 0..n-1 in turn order), builds a balanced deck, shuffles and deals equally.</summary>
        public void Setup(IList<string> playerNames, int? seed = null)
        {
            int n = playerNames.Count;
            if (n < GameRules.MinPlayers || n > GameRules.MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(playerNames), $"Halli Galli needs {GameRules.MinPlayers}-{GameRules.MaxPlayers} players, got {n}");

            rng = seed.HasValue ? new Random(seed.Value) : new Random();
            int fruits = FruitTypeExtensions.ActiveFruitCount(n);
            int perPlayer = RuleConfig.CardsPerPlayer(n);
            var deck = BuildBalancedDeck(n * perPlayer, fruits);
            Shuffle(deck);

            var dealt = new List<IList<CardData>>();
            for (int p = 0; p < n; p++) dealt.Add(new List<CardData>(perPlayer));
            for (int i = 0; i < deck.Count; i++) dealt[i % n].Add(deck[i]); // total is n*perPlayer, so equal hands

            SetupWithHands(playerNames, dealt);
        }

        /// <summary>Setup with explicit hands (index 0 = top card). Use it for server-dealt games and deterministic tests.</summary>
        public void SetupWithHands(IList<string> playerNames, IList<IList<CardData>> dealtHands)
        {
            if (playerNames.Count != dealtHands.Count) throw new ArgumentException("One hand per player required");
            players.Clear();
            hands.Clear();
            Array.Clear(fruitTotals, 0, fruitTotals.Length);
            completedSets = new int[FruitTypeExtensions.FruitTypeCount];
            ActiveFruitCount = FruitTypeExtensions.ActiveFruitCount(playerNames.Count);

            for (int p = 0; p < playerNames.Count; p++)
            {
                hands.Add(new Queue<CardData>(dealtHands[p]));
                players.Add(new PlayerState
                {
                    playerId = p,
                    playerName = playerNames[p],
                    remainingCards = dealtHands[p].Count,
                    currentFaceUpCard = new CardData(),
                    score = 0,
                    isConnected = true,
                });
            }

            RemainingBellPermissions = 0;
            ResetRoundTracking();
            StateVersion = 1;
            Sequence = 1;
            Phase = GamePhase.Playing;
            currentTurnIndex = -1;
            if (!AdvanceTurnFrom(-1)) { Finish(); return; }

            Emit(GameEventType.GameStarted, -1, 0, 0,
                $"Game started: {players.Count} players, {ActiveFruitCount} fruits, {players[0].remainingCards} cards each");
        }

        public static List<CardData> BuildBalancedDeck(int totalCards, int activeFruits)
        {
            // Round-robin fruit type, and each fruit walks the 1-5 count pattern, so fruits and counts stay even.
            var deck = new List<CardData>(totalCards);
            for (int i = 0; i < totalCards; i++)
            {
                var fruit = (FruitType)(i % activeFruits);
                int count = CountPattern[(i / activeFruits) % CountPattern.Length];
                deck.Add(new CardData(i, fruit, count));
            }
            return deck;
        }

        void Shuffle(List<CardData> deck)
        {
            for (int i = deck.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
        }

        // ------------------------------------------------------------------ 2. flipping (replacement)

        public FlipResult Flip(int playerId)
        {
            if (Phase != GamePhase.Playing) return new FlipResult(FlipOutcome.GameNotRunning);
            int idx = IndexOf(playerId);
            if (idx < 0) return new FlipResult(FlipOutcome.UnknownPlayer);
            if (idx != currentTurnIndex) return new FlipResult(FlipOutcome.NotYourTurn);
            if (hands[idx].Count == 0) return new FlipResult(FlipOutcome.NoCards);

            var player = players[idx];

            // 4. Premature Flip Penalty: flipping while permissions are still open.
            int penalty = 0;
            if (RemainingBellPermissions > 0)
            {
                penalty = -Config.prematureFlipPenalty;
                player.score += penalty;
                Emit(GameEventType.PrematureFlipPenalty, playerId, 0, penalty, null);
            }

            // REPLACE the previous face-up card (no accumulation).
            var card = hands[idx].Dequeue();
            player.currentFaceUpCard = card;
            player.remainingCards = hands[idx].Count;
            Emit(GameEventType.CardRevealed, playerId, 0, 0, $"{player.playerName} flips {card}");

            bool newRound = EvaluateBoard();

            if (!AdvanceTurnFrom(currentTurnIndex)) BeginEnding();
            Sequence++;
            return new FlipResult(FlipOutcome.Flipped, card, penalty, newRound);
        }

        bool AdvanceTurnFrom(int fromIndex)
        {
            for (int step = 1; step <= players.Count; step++)
            {
                int next = ((fromIndex + step) % players.Count + players.Count) % players.Count;
                if (hands[next].Count > 0) { currentTurnIndex = next; return true; }
            }
            currentTurnIndex = -1;
            return false;
        }

        // ------------------------------------------------------------------ 3. bell permission generation

        /// <summary>Recomputes totals from visible cards. Opens a new judgment round only if completedSets changed.</summary>
        bool EvaluateBoard()
        {
            Array.Clear(fruitTotals, 0, fruitTotals.Length);
            foreach (var p in players)
            {
                if (!p.HasFaceUpCard) continue;
                for (int f = 0; f < fruitTotals.Length; f++) fruitTotals[f] += p.currentFaceUpCard.GetCount((FruitType)f);
            }

            var newSets = new int[fruitTotals.Length];
            for (int f = 0; f < fruitTotals.Length; f++)
                newSets[f] = fruitTotals[f] > 0 && fruitTotals[f] % Config.setSize == 0 ? fruitTotals[f] / Config.setSize : 0;

            if (newSets.SequenceEqual(completedSets)) return false; // unchanged: keep the existing permissions as they are

            if (RemainingBellPermissions > 0)
                Emit(GameEventType.PermissionsExpired, -1, 0, 0, $"{RemainingBellPermissions} unused bell permission(s) expired");

            completedSets = newSets;
            StateVersion++;
            ResetRoundTracking();
            RemainingBellPermissions = newSets.Sum();
            if (RemainingBellPermissions > 0)
                Emit(GameEventType.BellRoundStarted, -1, 0, 0, $"Bell round #{StateVersion}: {RemainingBellPermissions} permission(s)");
            return true;
        }

        void ResetRoundTracking()
        {
            hitRankInRound = 0;
            lastValidHitterId = -1;
            consecutiveHits = 0;
        }

        // ------------------------------------------------------------------ 4. bell judgment

        /// <param name="knownStateVersion">The judgment-round version the client saw when it rang.</param>
        public HitResult HitBell(int playerId, long knownStateVersion)
        {
            if (Phase != GamePhase.Playing && Phase != GamePhase.Ending) return new HitResult(HitOutcome.GameNotRunning);
            int idx = IndexOf(playerId);
            if (idx < 0) return new HitResult(HitOutcome.UnknownPlayer);
            var player = players[idx];
            Sequence++;

            // False Ring: no fruit is a positive multiple of 5.
            if (CompletedSetsSum == 0)
            {
                player.score -= Config.falseRingPenalty;
                Emit(GameEventType.Penalty, playerId, 0, -Config.falseRingPenalty, null);
                return new HitResult(HitOutcome.FalseRing);
            }

            // Null hit: the condition exists but every permission has been consumed.
            if (RemainingBellPermissions == 0)
            {
                Emit(GameEventType.NullHit, playerId, 0, 0, null);
                return new HitResult(HitOutcome.NullHit);
            }

            // Version mismatch: the player reacted to a previous board. Treated like a null hit (0 pts, no penalty).
            if (knownStateVersion != StateVersion)
            {
                Emit(GameEventType.NullHit, playerId, 0, 0, $"{player.playerName} rang for an old board (v{knownStateVersion} vs v{StateVersion}) +0");
                return new HitResult(HitOutcome.StaleVersion);
            }

            // Valid hit.
            RemainingBellPermissions--;
            hitRankInRound++;
            int points = Config.RankScore(hitRankInRound);
            player.score += points;
            Emit(GameEventType.BellHit, playerId, hitRankInRound, points, null);

            if (lastValidHitterId == playerId) consecutiveHits++;
            else { lastValidHitterId = playerId; consecutiveHits = 1; }

            int bonus = 0;
            if (consecutiveHits >= 2)
            {
                bonus = Config.consecutiveHitBonus;
                player.score += bonus;
                Emit(GameEventType.ConsecutiveBonus, playerId, consecutiveHits, bonus, null);
            }

            if (Phase == GamePhase.Ending && RemainingBellPermissions == 0) Finish();
            return new HitResult(HitOutcome.Valid, hitRankInRound, points, bonus);
        }

        // ------------------------------------------------------------------ 5. game end

        void BeginEnding()
        {
            if (RemainingBellPermissions > 0)
            {
                // Every hand is empty, but bell judgments are still pending: accept hits until the permissions are used or ForceFinish().
                Phase = GamePhase.Ending;
                Emit(GameEventType.Info, -1, 0, 0, $"All cards flipped. {RemainingBellPermissions} final bell permission(s) open");
            }
            else Finish();
        }

        /// <summary>Ends the game now (e.g. the host's grace timer for pending judgments expired). Leftover permissions expire.</summary>
        public void ForceFinish()
        {
            if (Phase == GamePhase.GameOver) return;
            Sequence++;
            Finish();
        }

        void Finish()
        {
            if (RemainingBellPermissions > 0)
                Emit(GameEventType.PermissionsExpired, -1, 0, 0, $"{RemainingBellPermissions} unused bell permission(s) expired");
            RemainingBellPermissions = 0;
            currentTurnIndex = -1;
            Phase = GamePhase.GameOver;
            var winner = GetRankings().FirstOrDefault();
            Emit(GameEventType.GameEnded, winner?.playerId ?? -1, 0, 0,
                winner != null ? $"Game over! Winner: {winner.playerName} ({winner.score} pts)" : "Game over!");
        }

        /// <summary>Players sorted by final score (desc). Ties keep turn order (stable sort).</summary>
        public List<PlayerState> GetRankings() => players.OrderByDescending(p => p.score).ThenBy(p => p.playerId).ToList();

        // ------------------------------------------------------------------ snapshot

        /// <summary>Deep copy of the public state, in the GameStateSnapshot wire shape. At GameOver, players are sorted by score.</summary>
        public GameStateSnapshot CreateSnapshot()
        {
            var source = Phase == GamePhase.GameOver ? GetRankings() : players;
            return new GameStateSnapshot
            {
                stateVersion = StateVersion,
                sequence = Sequence,
                currentTurnPlayerId = CurrentTurnPlayerId,
                fruitTotals = (int[])fruitTotals.Clone(),
                completedSets = (int[])completedSets.Clone(),
                remainingBellPermissions = RemainingBellPermissions,
                gamePhase = Phase,
                playerStates = source.Select(Clone).ToList(),
            };
        }

        static PlayerState Clone(PlayerState p) => new PlayerState
        {
            playerId = p.playerId,
            playerName = p.playerName,
            remainingCards = p.remainingCards,
            score = p.score,
            isConnected = p.isConnected,
            currentFaceUpCard = new CardData { cardId = p.currentFaceUpCard.cardId, fruitCounts = (int[])p.currentFaceUpCard.fruitCounts.Clone() },
        };

        // ------------------------------------------------------------------ helpers

        int IndexOf(int playerId) => players.FindIndex(p => p.playerId == playerId);

        void Emit(GameEventType type, int playerId, int rank, int delta, string message)
        {
            EventRaised?.Invoke(new GameEventMessage
            {
                stateVersion = StateVersion,
                eventType = type,
                playerId = playerId,
                rank = rank,
                scoreDelta = delta,
                message = message,
            });
        }
    }
}
