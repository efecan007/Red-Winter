using System.Collections.Generic;
using DarkFantasy.Core;
using UnityEngine;

namespace DarkFantasy.Combat
{
    /// <summary>
    /// Shape and numbers of one melee swing. Offset is in the attacker's local space with
    /// +x meaning "in front", so it mirrors automatically with facing.
    /// </summary>
    [System.Serializable]
    public struct MeleeAttack
    {
        [Tooltip("Animator trigger to fire.")]
        public string trigger;
        [Min(0.05f)] public float duration;
        [Tooltip("Seconds after the swing starts when the blade can hit.")]
        public float hitStart;
        public float hitEnd;
        [Min(0f)] public float damage;
        [Min(0f)] public float knockback;
        public Vector2 hitboxOffset;
        public Vector2 hitboxSize;
        [Tooltip("Fraction of run speed allowed while swinging.")]
        [Range(0f, 1f)] public float moveMultiplier;
        [Tooltip("From this time on, an attack press chains into the next swing.")]
        public float comboOpensAt;
        [Tooltip("Camera shake on a successful hit.")]
        [Min(0f)] public float hitShake;
    }

    /// <summary>
    /// Overlap test for melee swings. Each target is hit at most once per swing, which the
    /// caller tracks with <paramref name="alreadyHit"/>.
    /// </summary>
    public static class MeleeHitbox
    {
        private static readonly List<Collider2D> Results = new List<Collider2D>(16);

        public static Vector2 WorldCenter(Transform attacker, int facing, Vector2 offset)
        {
            return (Vector2)attacker.position + new Vector2(offset.x * facing, offset.y);
        }

        /// <returns>Number of targets damaged by this call.</returns>
        public static int Strike(GameObject attacker, int facing, MeleeAttack attack, LayerMask targets, HashSet<IDamageable> alreadyHit)
        {
            Vector2 center = WorldCenter(attacker.transform, facing, attack.hitboxOffset);
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(targets);

            Results.Clear();
            Physics2D.OverlapBox(center, attack.hitboxSize, 0f, filter, Results);

            int hits = 0;
            foreach (Collider2D collider in Results)
            {
                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive || alreadyHit.Contains(target))
                {
                    continue;
                }

                if (target is Component component && component.gameObject == attacker)
                {
                    continue;
                }

                alreadyHit.Add(target);

                float side = collider.bounds.center.x - attacker.transform.position.x;
                float pushX = Mathf.Abs(side) > 0.05f ? Mathf.Sign(side) : facing;
                var direction = new Vector2(pushX, 0.45f).normalized;

                target.TakeDamage(new DamageInfo(attack.damage, attacker, collider.ClosestPoint(center), direction, attack.knockback));
                hits++;
            }

            return hits;
        }

        public static void DrawGizmo(Transform attacker, int facing, MeleeAttack attack, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(WorldCenter(attacker, facing, attack.hitboxOffset), attack.hitboxSize);
        }
    }
}
