namespace HalliGalli.Core
{
    /// <summary>Serialized as an int in JSON packets (JsonUtility enum behaviour): Lobby=0, Playing=1, Ending=2, GameOver=3.</summary>
    public enum GamePhase
    {
        Lobby = 0,
        Playing = 1,
        Ending = 2,
        GameOver = 3,
    }
}
