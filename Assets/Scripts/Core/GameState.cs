namespace BlockOut.Core
{
    /// <summary>
    /// High-level lifecycle states controlled by <see cref="Managers.GameManager"/>.
    /// </summary>
    public enum GameState
    {
        None = 0,
        Loading = 1,
        Playing = 2,
        Won = 4,
        Lost = 5,
        MainMenu = 6,
        Auth = 7,
        Matchmaking = 8,
        RankedResult = 9
    }
}
