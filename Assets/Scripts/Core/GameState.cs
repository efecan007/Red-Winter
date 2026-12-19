namespace DarkFantasy.Core
{
    /// <summary>High level run state, owned by the GameManager.</summary>
    public enum GameState
    {
        Booting,
        Playing,
        Paused,
        GameOver,
        /// <summary>A story scene (comic) is on screen; gameplay waits for it.</summary>
        Cutscene
    }
}
