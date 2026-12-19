using UnityEngine;

namespace DarkFantasy.Core
{
    /// <summary>
    /// A single damage event. Passed by value so damage sources stay decoupled from
    /// whatever receives the hit.
    /// </summary>
    public struct DamageInfo
    {
        public float Amount;
        public Vector2 HitPoint;
        /// <summary>Normalised push direction, away from the attacker.</summary>
        public Vector2 Direction;
        public GameObject Source;
        /// <summary>Speed of the push applied to the receiver, in units per second.</summary>
        public float Knockback;

        public DamageInfo(float amount, GameObject source = null, Vector2 hitPoint = default, Vector2 direction = default, float knockback = 0f)
        {
            Amount = amount;
            Source = source;
            HitPoint = hitPoint;
            Direction = direction;
            Knockback = knockback;
        }
    }
}
