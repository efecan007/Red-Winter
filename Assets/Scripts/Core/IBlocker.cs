using UnityEngine;

namespace DarkFantasy.Core
{
    /// <summary>
    /// Something that can stop a projectile before it does damage, such as a raised shield.
    /// Projectiles ask it first; when it returns true they bounce off harmlessly.
    /// </summary>
    public interface IBlocker
    {
        bool TryBlock(Vector2 hitPoint, Vector2 direction);
    }
}
