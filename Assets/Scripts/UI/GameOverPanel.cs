using System.Collections.Generic;
using HalliGalli.Core;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    public class GameOverPanel : MonoBehaviour
    {
        public RectTransform rowContainer;
        public LeaderboardRow rowPrefab;
        public Button backToLobbyButton;
        public UIManager uiManager;

        readonly List<LeaderboardRow> rows = new List<LeaderboardRow>();

        void Awake() => backToLobbyButton.onClick.AddListener(() => uiManager.ReturnToLobby());

        /// <summary>result.rankings arrives sorted by the server. Equal scores share a rank.</summary>
        public void ShowResults(GameOverResult result, int localPlayerId)
        {
            foreach (var r in rows) Destroy(r.gameObject);
            rows.Clear();

            int rank = 0, prevScore = int.MinValue;
            for (int i = 0; i < result.rankings.Count; i++)
            {
                var p = result.rankings[i];
                if (p.score != prevScore) { rank = i + 1; prevScore = p.score; }
                var row = Instantiate(rowPrefab, rowContainer);
                row.Bind(rank, p, p.playerId == localPlayerId);
                rows.Add(row);
            }
        }
    }
}
