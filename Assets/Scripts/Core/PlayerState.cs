using System;

namespace HalliGalli.Core
{
    [Serializable]
    public class PlayerState
    {
        public int playerId;
        public string playerName;
        public int remainingCards;
        /// <summary>The player's single most recently revealed card. cardId &lt; 0 means no card showing.</summary>
        public CardData currentFaceUpCard = new CardData();
        public int score;
        public bool isConnected = true;

        public bool HasFaceUpCard => currentFaceUpCard != null && !currentFaceUpCard.IsEmpty;
    }
}
