using HalliGalli.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalliGalli.UI
{
    /// <summary>
    /// One seat at the table: name, deck pile (+count), face-up card, score, turn highlight.
    /// Clicking the LOCAL player's deck pile flips a card on their turn.
    /// </summary>
    public class PlayerSlotView : MonoBehaviour
    {
        public CanvasGroup canvasGroup;
        public Image background;
        public Image turnHighlight;
        public TMP_Text nameText;
        public TMP_Text scoreText;
        public GameObject disconnectedBadge;
        public FaceUpCardView faceUpCard;

        [Header("Deck pile")]
        public Button deckButton;
        public GameObject deckStack;       // card backs; hidden when the hand is empty
        public TMP_Text deckCountText;
        public Image deckGlow;             // pulses when it's the local player's turn (click me)

        [Header("Popups")]
        public FloatingText popupTemplate;

        static readonly Color LocalTint = new Color32(0x2B, 0x4A, 0x6F, 0xFF);
        static readonly Color OtherTint = new Color32(0x24, 0x2D, 0x3C, 0xFF);

        bool isTurn, isLocal, localTurn;
        float pulse;
        int popupStagger;
        float lastPopupTime;

        void Awake()
        {
            if (deckButton != null)
                deckButton.onClick.AddListener(() =>
                {
                    BellButton.ClearUiSelection();
                    if (isLocal) GameController.Instance?.RequestFlipCard();
                });
        }

        public void SetEmpty()
        {
            gameObject.SetActive(false);
            isTurn = false;
        }

        public void Render(PlayerState p, bool turn, bool local)
        {
            gameObject.SetActive(true);
            isLocal = local;
            isTurn = turn;
            localTurn = local && turn;

            nameText.text = local ? $"{p.playerName} <size=70%><color=#7FC8FF>(You)</color></size>" : p.playerName;
            scoreText.text = $"<b>{p.score}</b><size=55%> pts</size>";
            background.color = local ? LocalTint : OtherTint;
            disconnectedBadge.SetActive(!p.isConnected);
            canvasGroup.alpha = p.isConnected ? 1f : 0.45f;
            turnHighlight.enabled = turn;

            deckStack.SetActive(p.remainingCards > 0);
            deckCountText.text = p.remainingCards.ToString();
            deckButton.interactable = localTurn;
            if (deckGlow != null) deckGlow.enabled = localTurn;

            faceUpCard.Show(p.currentFaceUpCard);
        }

        /// <summary>Floating "+30" / "+10 Bonus!" / "-15" over this seat. Rapid popups are staggered so they don't overlap.</summary>
        public void ShowScorePopup(string text, Color color)
        {
            if (popupTemplate == null) return;
            popupStagger = Time.time - lastPopupTime < 0.4f ? popupStagger + 1 : 0;
            lastPopupTime = Time.time;
            FloatingText.Spawn(popupTemplate, text, color, new Vector2(0, -32f * popupStagger), popupStagger * 0.12f);
        }

        void Update()
        {
            if (!isTurn) return;
            pulse += Time.deltaTime * 4f;
            float k = 0.5f + 0.5f * Mathf.Sin(pulse);
            var c = turnHighlight.color; c.a = 0.6f + 0.4f * k; turnHighlight.color = c;
            if (localTurn && deckGlow != null)
            {
                var g = deckGlow.color; g.a = 0.35f + 0.65f * k; deckGlow.color = g;
            }
        }
    }
}
