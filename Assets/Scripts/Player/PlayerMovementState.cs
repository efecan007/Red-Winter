namespace DarkFantasy.Player
{
    /// <summary>
    /// Locomotion state of the player, derived from physics every FixedUpdate.
    /// The integer values are what the Animator's "State" parameter receives, so do not
    /// reorder them without updating the animator controller.
    /// </summary>
    public enum PlayerMovementState
    {
        Idle = 0,
        Walk = 1,
        Jump = 2,
        Fall = 3
    }
}
