using System.Collections.Generic;
using HalliGalli.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    /// <summary>
    /// Renders the table from GameStateSnapshot: fruit counters, the seats, bell and flip controls.
    /// Only as many seats as players are shown. They are spread evenly, and the local player always sits at seat 0 (bottom).
    /// Keyboard input lives in GameInputController (same GameObject).
    /// </summary>
    public class GameTablePanel : MonoBehaviour
    {
        public FruitCounterBar fruitCounterBar;
        public BellButton bellButton;
        public EventLogFeed eventLog;
        public Button leaveButton;
        public UIManager uiManager;
        [Tooltip("Flips the local player's top card. Keyboard: Enter.")]
        public Button flipButton;
        public TMP_Text flipButtonLabel;
        public TMP_Text debugHintText;
        [Tooltip("8 seats around the table. Seat 0 is the bottom center, then counter-clockwise.")]
        public PlayerSlotView[] playerSlots = new PlayerSlotView[GameRules.MaxPlayers];

        static readonly Color BonusCyan = new Color(0.5f, 1f, 0.95f);
        static readonly Color FlipOrange = new Color(1f, 0.56f, 0.35f);

        readonly Dictionary<int, PlayerSlotView> slotByPlayerId = new Dictionary<int, PlayerSlotView>();
        int lastPlayerCount = -1;

        // Panels are active when the scene loads (UIManager hides them in Start), so Awake always runs
        // and the table keeps listening while hidden. No events are missed before it is shown.
        void Awake()
        {
            if (leaveButton != null) leaveButton.onClick.AddListener(() => uiManager.ReturnToLobby());
            if (flipButton != null) flipButton.onClick.AddListener(() =>
            {
                BellButton.ClearUiSelection();
                GameController.Instance?.RequestFlipCard();
            });
            ResetView();
            var gc = GameController.Instance;
            if (gc == null) return;
            gc.SnapshotApplied += Render;
            gc.GameEventReceived += OnGameEvent;
            gc.BellResultReceived += OnBellResult;
        }

        void OnDestroy()
        {
            var gc = GameController.Instance;
            if (gc == null) return;
            gc.SnapshotApplied -= Render;
            gc.GameEventReceived -= OnGameEvent;
            gc.BellResultReceived -= OnBellResult;
        }

        void OnEnable()
        {
            if (debugHintText != null)
            {
                var gc = GameController.Instance;
                bool on = GameInputController.DebugKeysAvailable && gc != null && gc.AllowsDebugImpersonation;
                debugHintText.gameObject.SetActive(on);
            }
        }

        public void ResetView()
        {
            lastPlayerCount = -1;
            slotByPlayerId.Clear();
            foreach (var s in playerSlots) if (s != null) s.SetEmpty();
            if (eventLog != null) eventLog.Clear();
        }

        void Render(GameStateSnapshot s)
        {
            if (s.PlayerCount != lastPlayerCount) AssignSeats(s);

            int localId = GameController.Instance.LocalPlayerId;
            fruitCounterBar.Render(s);
            foreach (var p in s.playerStates)
                if (slotByPlayerId.TryGetValue(p.playerId, out var slot))
                    slot.Render(p, p.playerId == s.currentTurnPlayerId, p.playerId == localId);

            bellButton.SetInteractable(s.gamePhase == GamePhase.Playing || s.gamePhase == GamePhase.Ending);

            if (flipButton != null)
            {
                bool myTurn = GameController.Instance.IsLocalTurn;
                flipButton.interactable = myTurn;
                if (flipButtonLabel != null)
                    flipButtonLabel.text = !myTurn ? "WAIT"
                        : s.remainingBellPermissions > 0 ? "FLIP (ENTER)  <size=70%><color=#FFB4A8>-15 risk</color></size>"
                        : "FLIP CARD (ENTER)";
            }
        }

        /// <summary>Show exactly PlayerCount seats (2-8), spread evenly, with the local player at seat 0.</summary>
        void AssignSeats(GameStateSnapshot s)
        {
            lastPlayerCount = s.PlayerCount;
            slotByPlayerId.Clear();
            foreach (var slot in playerSlots) slot.SetEmpty();

            // Turn order is by playerId; seat everyone in id order starting from the local player.
            var ordered = new List<PlayerState>(s.playerStates);
            ordered.Sort((a, b) => a.playerId.CompareTo(b.playerId));
            int n = ordered.Count;
            int localIndex = Mathf.Max(0, ordered.FindIndex(p => p.playerId == GameController.Instance.LocalPlayerId));
            for (int i = 0; i < n && i < playerSlots.Length; i++)
            {
                var player = ordered[(localIndex + i) % n];
                int seat = Mathf.RoundToInt(i * (float)playerSlots.Length / n) % playerSlots.Length;
                slotByPlayerId[player.playerId] = playerSlots[seat];
            }
        }

        void OnGameEvent(GameEventMessage evt)
        {
            eventLog.Append(evt, GameController.Instance.CurrentState);
            if (!slotByPlayerId.TryGetValue(evt.playerId, out var slot)) return;
            switch (evt.eventType)
            {
                case GameEventType.BellHit: slot.ShowScorePopup($"+{evt.scoreDelta}", BellButton.ScoreGreen); break;
                case GameEventType.ConsecutiveBonus: slot.ShowScorePopup($"+{evt.scoreDelta} Bonus!", BonusCyan); break;
                case GameEventType.Penalty: slot.ShowScorePopup($"{evt.scoreDelta}", BellButton.PenaltyRed); break;
                case GameEventType.PrematureFlipPenalty: slot.ShowScorePopup($"{evt.scoreDelta} Early flip", FlipOrange); break;
                case GameEventType.NullHit: slot.ShowScorePopup("+0", BellButton.NullYellow); break;
            }
        }

        void OnBellResult(BellResult r) => bellButton.ShowResult(r, r.playerId == GameController.Instance.LocalPlayerId);
    }
}
