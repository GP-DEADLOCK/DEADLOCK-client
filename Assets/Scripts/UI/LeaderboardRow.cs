using HalliGalli.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    public class LeaderboardRow : MonoBehaviour
    {
        public Image background;
        public TMP_Text rankText;
        public TMP_Text nameText;
        public TMP_Text cardsText;
        public TMP_Text scoreText;

        static readonly Color[] MedalColors =
        {
            new Color32(0xFF, 0xD5, 0x4A, 0xFF),
            new Color32(0xC9, 0xD3, 0xDF, 0xFF),
            new Color32(0xD8, 0x95, 0x5A, 0xFF),
        };

        public void Bind(int rank, PlayerState p, bool isLocal)
        {
            rankText.text = GameRules.Ordinal(rank);
            rankText.color = rank <= 3 ? MedalColors[rank - 1] : new Color(0.7f, 0.75f, 0.82f);
            nameText.text = isLocal ? $"{p.playerName} <color=#7FC8FF>(You)</color>" : p.playerName;
            cardsText.text = $"{p.remainingCards} cards left";
            scoreText.text = $"{p.score} pts";
            background.color = isLocal ? new Color32(0x2B, 0x4A, 0x6F, 0xFF) : new Color32(0x24, 0x2D, 0x3C, 0xFF);
        }
    }
}
