using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Everything the player character needs to know about intent. Keeping this behind an
    /// interface means the movement code never touches a device, so rebinding, gamepads
    /// or AI-driven dummies can be swapped in later without touching the controller.
    /// </summary>
    public interface IPlayerInput
    {
        /// <summary>Horizontal move axis in the -1..1 range.</summary>
        float Move { get; }

        /// <summary>True while the run key (Shift) is held: he runs instead of walking.</summary>
        bool RunHeld { get; }

        /// <summary>Up / down on ladders (also used with jump to drop through a platform): -1..1.</summary>
        float Climb { get; }

        /// <summary>True on the frame the jump key went down.</summary>
        bool JumpPressed { get; }

        /// <summary>True while the jump key is held (used for variable jump height).</summary>
        bool JumpHeld { get; }

        /// <summary>True on the frame the attack key went down. Unused until the combat stage.</summary>
        bool AttackPressed { get; }

        /// <summary>True on the frame the roll (dodge) key went down.</summary>
        bool RollPressed { get; }

        /// <summary>True while the block (shield) key is held.</summary>
        bool BlockHeld { get; }

        /// <summary>True while the rifle key (U) is held: rifle out, firing.</summary>
        bool FireHeld { get; }

        /// <summary>World-space point the player is aiming at.</summary>
        Vector2 AimWorldPoint { get; }
    }
}
