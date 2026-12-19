using DarkFantasy.Core;
using UnityEngine;

namespace DarkFantasy.Combat
{
    /// <summary>
    /// A straight-flying bullet. Each frame it sweeps the distance it travels with a small
    /// circle, so it cannot tunnel through anything; it damages the first target it touches
    /// and stops at walls and ground. Needs no Rigidbody.
    /// </summary>
    public class Bullet : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float speed = 16f;
        [SerializeField, Min(0.1f)] private float lifetime = 1.6f;
        [SerializeField, Min(0.01f)] private float radius = 0.08f;

        private Vector2 _direction = Vector2.right;
        private float _damage;
        private float _knockback;
        private GameObject _source;
        private LayerMask _targets;
        private LayerMask _blockers;
        private float _dieAt;

        /// <summary>Overrides the prefab's speed (the hero's rifle shoots faster than the soldiers).</summary>
        public void SetSpeed(float value)
        {
            speed = Mathf.Max(0.1f, value);
        }

        public void Launch(Vector2 direction, float damage, float knockback, GameObject source, LayerMask targets, LayerMask blockers)
        {
            _direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
            _damage = damage;
            _knockback = knockback;
            _source = source;
            _targets = targets;
            _blockers = blockers;
            _dieAt = Time.time + lifetime;
            transform.right = _direction;
        }

        private void Update()
        {
            if (Time.time >= _dieAt)
            {
                Destroy(gameObject);
                return;
            }

            float step = speed * Time.deltaTime;
            if (step <= 0f)
            {
                return; // paused
            }

            Vector2 position = transform.position;
            RaycastHit2D hit = FirstHit(position, step);
            if (hit.collider != null)
            {
                if ((_targets.value & (1 << hit.collider.gameObject.layer)) != 0)
                {
                    IBlocker blocker = hit.collider.GetComponentInParent<IBlocker>();
                    if (blocker != null && blocker.TryBlock(hit.point, _direction))
                    {
                        Ricochet(hit.point);
                        return;
                    }

                    IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                    target?.TakeDamage(new DamageInfo(_damage, _source, hit.point, _direction, _knockback));
                }

                Destroy(gameObject);
                return;
            }

            transform.position = position + _direction * step;
        }

        private static readonly RaycastHit2D[] Hits = new RaycastHit2D[8];

        /// <summary>The nearest hit along this step, skipping targets that are dodging (rolling).</summary>
        private RaycastHit2D FirstHit(Vector2 position, float step)
        {
            int count = Physics2D.CircleCastNonAlloc(position, radius, _direction, Hits, step, _targets | _blockers);
            RaycastHit2D best = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = Hits[i];
                if (best.collider != null && hit.distance >= best.distance)
                {
                    continue;
                }

                IEvasive evasive = hit.collider.GetComponentInParent<IEvasive>();
                if (evasive != null && evasive.IsEvading)
                {
                    continue;
                }

                best = hit;
            }

            return best;
        }

        /// <summary>Glances off a shield: flies back and up, touching nothing, then vanishes.</summary>
        private void Ricochet(Vector2 point)
        {
            _direction = new Vector2(-Mathf.Sign(_direction.x) * 0.8f, 0.6f).normalized;
            _targets = 0;
            _blockers = 0;
            _dieAt = Time.time + 0.22f;
            transform.position = point + new Vector2(Mathf.Sign(_direction.x) * 0.05f, 0f);
            transform.right = _direction;
        }
    }
}
