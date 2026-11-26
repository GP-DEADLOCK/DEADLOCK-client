using System;
using System.Collections.Generic;
using HalliGalli.Core;
using HalliGalli.Network;
using Random = UnityEngine.Random;

namespace HalliGalli.Simulation
{
    /// <summary>
    /// Offline stand-in for the C++ server: an IGameNetworkClient that hosts HalliGalliRuleEngine locally,
    /// so the game is fully playable with no network. All rules stay in the engine. This class only
    ///  - runs AI bots that flip on their turn and race to ring when a multiple of 5 appears,
    ///  - runs the host's end-of-game grace timer for pending bell judgments,
    ///  - emits the same STATE / BELL_RESULT / GAME_OVER / GAME_EVENT messages a server would.
    /// It also accepts actions on behalf of any player (debug keys 1-8), so it implements IDebugImpersonationClient.
    /// </summary>
    public class LocalGameSimulator : IGameNetworkClient, IDebugImpersonationClient
    {
        public event Action<GameStateSnapshot> OnStateUpdated;
        public event Action<BellResult> OnBellResult;
        public event Action<GameOverResult> OnGameOver;
        public event Action<GameEventMessage> OnGameEvent;
        public event Action<string> OnStatusChanged;
        public event Action<int> OnLocalPlayerAssigned;
        /// <summary>An in-process game cannot lose its connection.</summary>
        public event Action<string> OnDisconnected { add { } remove { } }

        // ---- bot tuning
        public float BotFlipDelay = 1.3f;
        /// <summary>A bot waits this long for open permissions to be used before it flips anyway (and takes the -15).</summary>
        public float BotMaxWaitForPermissions = 2.5f;
        public float BotHitChance = 0.8f;
        public float BotDoubleHitChance = 0.3f;
        public float BotFalseRingChance = 0.01f;
        public float MinReaction = 0.35f, MaxReaction = 1.5f;
        /// <summary>Host grace period for pending bell judgments after the last card is flipped.</summary>
        public float EndingGraceSeconds = 3f;

        const int LocalPlayerId = 0;
        static readonly string[] BotNames = { "Ari", "Bo", "Cleo", "Dex", "Eun", "Fin", "Gus" };

        readonly HalliGalliRuleEngine engine = new HalliGalliRuleEngine();
        readonly int playerCount;
        readonly bool botsRingBell;

        struct BotRing { public float time; public int playerId; public long knownVersion; }
        readonly List<BotRing> pendingRings = new List<BotRing>();
        readonly List<BotRing> dueRings = new List<BotRing>();

        bool started;
        float clock;
        int turnOwnerSeen = -1;
        float turnStartedAt;
        long roundSeen;
        float endingDeadline = -1f;
        long publishedSequence = -1;
        bool gameOverSent;

        public bool IsConnected => started && !gameOverSent;
        public HalliGalliRuleEngine Engine => engine;

        /// <param name="botsRingBell">false = "manual race" mode: bots still flip, but only the tester rings (keys 1-8).</param>
        public LocalGameSimulator(int playerCount, bool botsRingBell = true)
        {
            this.playerCount = Math.Max(GameRules.MinPlayers, Math.Min(GameRules.MaxPlayers, playerCount));
            this.botsRingBell = botsRingBell;
            if (!botsRingBell) BotMaxWaitForPermissions = 6f; // give the tester time to stage races
        }

        // ------------------------------------------------------------------ IGameNetworkClient

        public void SendJoin(string playerName)
        {
            if (started) return;
            started = true;
            engine.EventRaised += e => OnGameEvent?.Invoke(e);

            string localName = string.IsNullOrWhiteSpace(playerName) ? "You" : playerName.Trim();
            var names = new List<string>();
            for (int p = 0; p < playerCount; p++) names.Add(p == LocalPlayerId ? localName : BotNames[(p - 1) % BotNames.Length]);

            OnLocalPlayerAssigned?.Invoke(LocalPlayerId);
            OnStatusChanged?.Invoke($"Local game: {playerCount} players{(botsRingBell ? "" : " (manual bell race)")}");
            engine.Setup(names);
            roundSeen = engine.StateVersion;
            AfterAction();
        }

        public void SendFlipCard(int playerId)
        {
            engine.Flip(playerId);
            AfterAction();
        }

        public void SendRingBell(int playerId, long knownStateVersion)
        {
            Ring(playerId, knownStateVersion);
            AfterAction();
        }

        public void Disconnect() => started = false;

        public void Tick(float dt)
        {
            if (!started || gameOverSent) return;
            clock += dt;

            ProcessBotRings();
            if (engine.Phase == GamePhase.Playing) DriveBotFlip();

            if (engine.Phase == GamePhase.Ending)
            {
                if (endingDeadline < 0f) endingDeadline = clock + EndingGraceSeconds;
                else if (clock >= endingDeadline) engine.ForceFinish();
            }
            AfterAction();
        }

        // ------------------------------------------------------------------ judgment -> BELL_RESULT

        void Ring(int playerId, long knownVersion)
        {
            var r = engine.HitBell(playerId, knownVersion);
            if (r.Outcome == HitOutcome.GameNotRunning || r.Outcome == HitOutcome.UnknownPlayer) return;
            OnBellResult?.Invoke(new BellResult
            {
                playerId = playerId,
                outcome = r.Outcome,
                rank = r.Rank,
                rankPoints = r.RankPoints,
                bonus = r.Bonus,
                scoreDelta = r.Outcome == HitOutcome.FalseRing ? -engine.Config.falseRingPenalty : r.TotalDelta,
                stateVersion = engine.StateVersion,
            });
        }

        // ------------------------------------------------------------------ bots

        void DriveBotFlip()
        {
            int turn = engine.CurrentTurnPlayerId;
            if (turn != turnOwnerSeen) { turnOwnerSeen = turn; turnStartedAt = clock; }
            if (turn == LocalPlayerId || turn < 0) return;

            float elapsed = clock - turnStartedAt;
            bool permissionsOpen = engine.RemainingBellPermissions > 0;
            // Bots hold their flip while permissions are open (to avoid the premature-flip penalty), up to a limit.
            if (elapsed >= BotFlipDelay && (!permissionsOpen || elapsed >= BotFlipDelay + BotMaxWaitForPermissions))
                engine.Flip(turn);
        }

        void ProcessBotRings()
        {
            dueRings.Clear();
            for (int i = pendingRings.Count - 1; i >= 0; i--)
            {
                if (clock < pendingRings[i].time) continue;
                dueRings.Add(pendingRings[i]);
                pendingRings.RemoveAt(i);
            }
            dueRings.Sort((a, b) => a.time.CompareTo(b.time));
            foreach (var r in dueRings) Ring(r.playerId, r.knownVersion);
        }

        void OnNewJudgmentRound()
        {
            pendingRings.Clear(); // bots see the board change and drop reactions to the old one
            if (!botsRingBell) return;

            if (engine.CompletedSetsSum == 0)
            {
                // Occasional jumpy bot rings on a non-multiple (false ring).
                for (int p = 0; p < playerCount; p++)
                    if (p != LocalPlayerId && Random.value < BotFalseRingChance)
                        Schedule(p, Random.Range(0.2f, 0.8f));
                return;
            }
            if (engine.RemainingBellPermissions <= 0) return;

            for (int p = 0; p < playerCount; p++)
            {
                if (p == LocalPlayerId || Random.value > BotHitChance) continue;
                float t = Random.Range(MinReaction, MaxReaction);
                Schedule(p, t);
                if (Random.value < BotDoubleHitChance) Schedule(p, t + Random.Range(0.1f, 0.35f)); // greedy double ring
            }
        }

        void Schedule(int playerId, float delay) =>
            pendingRings.Add(new BotRing { time = clock + delay, playerId = playerId, knownVersion = engine.StateVersion });

        // ------------------------------------------------------------------ output

        void AfterAction()
        {
            if (!started) return;
            if (engine.StateVersion != roundSeen)
            {
                roundSeen = engine.StateVersion;
                OnNewJudgmentRound();
            }

            if (engine.Sequence != publishedSequence)
            {
                publishedSequence = engine.Sequence;
                OnStateUpdated?.Invoke(engine.CreateSnapshot());
            }

            if (engine.Phase == GamePhase.GameOver && !gameOverSent)
            {
                gameOverSent = true;
                var rankings = engine.CreateSnapshot().playerStates; // sorted by score at GameOver
                OnGameOver?.Invoke(new GameOverResult
                {
                    winnerPlayerId = rankings.Count > 0 ? rankings[0].playerId : -1,
                    rankings = rankings,
                });
            }
        }
    }
}
