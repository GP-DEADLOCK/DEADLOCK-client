using System;
using System.Text;

namespace HalliGalli.Core
{
    /// <summary>
    /// A single card. fruitCounts is always length 5 and indexed by (int)FruitType,
    /// so it maps 1:1 onto a fixed-size array in the C++ server (std::array&lt;int,5&gt;).
    /// </summary>
    [Serializable]
    public class CardData
    {
        public int cardId = -1;
        public int[] fruitCounts = new int[FruitTypeExtensions.FruitTypeCount];

        public CardData() { }

        public CardData(int cardId, FruitType fruit, int count)
        {
            this.cardId = cardId;
            fruitCounts[(int)fruit] = count;
        }

        public bool IsEmpty => cardId < 0;

        public int GetCount(FruitType fruit)
        {
            int i = (int)fruit;
            return fruitCounts != null && i < fruitCounts.Length ? fruitCounts[i] : 0;
        }

        public override string ToString()
        {
            if (IsEmpty) return "(none)";
            var sb = new StringBuilder();
            for (int i = 0; i < FruitTypeExtensions.FruitTypeCount; i++)
            {
                int c = GetCount((FruitType)i);
                if (c <= 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(c).Append(' ').Append((FruitType)i);
            }
            return sb.Length > 0 ? sb.ToString() : "(blank)";
        }
    }
}
