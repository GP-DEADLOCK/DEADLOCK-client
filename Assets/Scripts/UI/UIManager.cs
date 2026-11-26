using System.Collections;
using HalliGalli.Core;
using UnityEngine;

namespace HalliGalli.UI
{
    /// <summary>Switches between the Lobby, GameTable and GameOver panels.</summary>
    public class UIManager : MonoBehaviour
    {
        public LobbyPanel lobbyPanel;
        public GameTablePanel gameTablePanel;
        public GameOverPanel gameOverPanel;
        [Tooltip("Seconds the final board stays visible before the leaderboard appears.")]
        public float gameOverDelay = 1.5f;

        Coroutine pendingGameOver;

        void Start()
        {
            ShowLobby();
            var gc = GameController.Instance;
            if (gc == null) return;
            gc.SnapshotApplied += OnSnapshot;
            gc.GameOverReceived += OnGameOver;
            gc.SessionLost += OnSessionLost;
        }

        void OnDestroy()
        {
            var gc = GameController.Instance;
            if (gc == null) return;
            gc.SnapshotApplied -= OnSnapshot;
            gc.GameOverReceived -= OnGameOver;
            gc.SessionLost -= OnSessionLost;
        }

        /// <summary>Connection dropped: return to the lobby with the reason, unless the final results are already up or on their way.</summary>
        void OnSessionLost(string reason)
        {
            bool resultsShowing = gameOverPanel.gameObject.activeSelf || pendingGameOver != null;
            if (resultsShowing)
            {
                lobbyPanel.ShowStatus($"<color=#9AA6B8>{reason}</color>");
                return;
            }
            gameTablePanel.ResetView();
            ShowLobby();
            lobbyPanel.ShowStatus($"<color=#FF6B6B>Disconnected: {reason}</color>");
        }

        void OnSnapshot(GameStateSnapshot s)
        {
            if (s.gamePhase == GamePhase.Lobby) ShowLobby();
            else if (!gameOverPanel.gameObject.activeSelf) Show(gameTablePanel.gameObject); // Playing / Ending / final board
        }

        void OnGameOver(GameOverResult result)
        {
            if (pendingGameOver != null) StopCoroutine(pendingGameOver);
            pendingGameOver = StartCoroutine(ShowGameOverAfterDelay(result));
        }

        IEnumerator ShowGameOverAfterDelay(GameOverResult result)
        {
            yield return new WaitForSeconds(gameOverDelay);
            pendingGameOver = null;
            Show(gameOverPanel.gameObject);
            gameOverPanel.ShowResults(result, GameController.Instance.LocalPlayerId);
        }

        public void ShowLobby() => Show(lobbyPanel.gameObject);

        public void ReturnToLobby()
        {
            if (pendingGameOver != null) { StopCoroutine(pendingGameOver); pendingGameOver = null; }
            GameController.Instance?.EndSession();
            gameTablePanel.ResetView();
            ShowLobby();
        }

        void Show(GameObject panel)
        {
            lobbyPanel.gameObject.SetActive(panel == lobbyPanel.gameObject);
            gameTablePanel.gameObject.SetActive(panel == gameTablePanel.gameObject);
            gameOverPanel.gameObject.SetActive(panel == gameOverPanel.gameObject);
        }
    }
}
