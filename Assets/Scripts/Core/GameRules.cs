namespace HalliGalli.Core
{
    /// <summary>Shared constants. Scoring values are in RuleConfig (HalliGalliRuleEngine.cs).</summary>
    public static class GameRules
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 8;
        public const int SetSize = 5;

        public static string Ordinal(int rank)
        {
            if (rank % 100 >= 11 && rank % 100 <= 13) return rank + "th";
            switch (rank % 10)
            {
                case 1: return rank + "st";
                case 2: return rank + "nd";
                case 3: return rank + "rd";
                default: return rank + "th";
            }
        }
    }
}
