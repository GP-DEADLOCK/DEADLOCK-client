namespace HalliGalli.Core
{
    /// <summary>
    /// Fruit kinds on Halli Galli cards. The numeric values are part of the wire protocol:
    /// fruitTotals[] / completedSets[] / CardData.fruitCounts[] are indexed by (int)FruitType.
    /// 2-4 players use the first 4 fruits; 5-8 players use all 5.
    /// </summary>
    public enum FruitType
    {
        Banana = 0,
        Strawberry = 1,
        Grape = 2,
        Lemon = 3,
        Apple = 4,
    }

    public static class FruitTypeExtensions
    {
        public const int FruitTypeCount = 5;

        /// <summary>Number of fruit kinds in play for a given player count.</summary>
        public static int ActiveFruitCount(int playerCount) => playerCount >= 5 ? 5 : 4;

        public static bool IsActive(this FruitType fruit, int playerCount) => (int)fruit < ActiveFruitCount(playerCount);
    }
}
