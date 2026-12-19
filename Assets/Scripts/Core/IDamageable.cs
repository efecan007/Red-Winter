namespace DarkFantasy.Core
{
    /// <summary>
    /// Anything that can take damage. Implemented by <see cref="Combat.Health"/> so that
    /// weapons, hazards and spells never need to know what they just hit.
    /// </summary>
    public interface IDamageable
    {
        bool IsAlive { get; }

        void TakeDamage(DamageInfo info);
    }
}
