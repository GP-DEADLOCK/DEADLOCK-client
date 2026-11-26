using System.Collections.Generic;
using HalliGalli.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    /// <summary>Scrolling feed of server judgment results, newest at the bottom.</summary>
    public class EventLogFeed : MonoBehaviour
    {
        public TMP_Text logText;
        public ScrollRect scrollRect;
        public int maxLines = 60;
        public bool showCardReveals = true;

        readonly Queue<string> lines = new Queue<string>();

        public void Clear()
        {
            lines.Clear();
            logText.text = string.Empty;
        }

        public void Append(GameEventMessage evt, GameStateSnapshot state)
        {
            if (evt.eventType == GameEventType.CardRevealed && !showCardReveals) return;
            AppendLine(Format(evt, state));
        }

        public void AppendLine(string line)
        {
            lines.Enqueue(line);
            while (lines.Count > maxLines) lines.Dequeue();
            logText.text = string.Join("\n", lines);
            Canvas.ForceUpdateCanvases();
            if (scrollRect != null) scrollRect.verticalNormalizedPosition = 0f;
        }

        static string Format(GameEventMessage e, GameStateSnapshot s)
        {
            string name = s?.FindPlayer(e.playerId)?.playerName ?? (e.playerId >= 0 ? $"Player {e.playerId}" : "");
            string who = $"<b>{name}</b>";
            switch (e.eventType)
            {
                case GameEventType.BellHit:
                    return e.rank > 0
                        ? $"<color=#FFD54A>{who} {GameRules.Ordinal(e.rank)} Hit {Signed(e.scoreDelta)}</color>"
                        : $"<color=#FFD54A>{who} Hit {Signed(e.scoreDelta)}</color>";
                case GameEventType.ConsecutiveBonus:
                    return $"<color=#7CFF9B>{who} Consecutive Bonus {Signed(e.scoreDelta)}</color>";
                case GameEventType.Penalty:
                    return $"<color=#FF6B6B>{who} False Ring Penalty {Signed(e.scoreDelta)}</color>";
                case GameEventType.PrematureFlipPenalty:
                    return $"<color=#FF8F5A>{who} Premature Flip Penalty {Signed(e.scoreDelta)}</color>";
                case GameEventType.NullHit:
                    return $"<color=#8A96A8>{Text(e, $"{name} Null Hit +0")}</color>";
                case GameEventType.BellRoundStarted:
                    return $"<color=#FFD54A>» {Text(e, "New bell round")}</color>";
                case GameEventType.PermissionsExpired:
                    return $"<color=#6F7B8C><i>{Text(e, "Permissions expired")}</i></color>";
                case GameEventType.Info:
                    return $"<color=#7FC8FF>{Text(e, "")}</color>";
                case GameEventType.CardRevealed:
                    return $"<color=#8A96A8>{Text(e, $"{name} reveals a card")}</color>";
                case GameEventType.PlayerEliminated:
                case GameEventType.PlayerDisconnected:
                    return $"<color=#C59BFF>{Text(e, $"{name} left")}</color>";
                case GameEventType.GameStarted:
                case GameEventType.GameEnded:
                    return $"<color=#7FC8FF><b>{Text(e, e.eventType.ToString())}</b></color>";
                default:
                    return Text(e, "");
            }
        }

        static string Text(GameEventMessage e, string fallback) => string.IsNullOrEmpty(e.message) ? fallback : e.message;
        static string Signed(int v) => v >= 0 ? $"+{v}" : v.ToString();
    }
}
