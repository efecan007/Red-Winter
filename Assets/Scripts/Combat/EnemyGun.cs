using DarkFantasy.Core;
using UnityEngine;

namespace DarkFantasy.Combat
{
    /// <summary>
    /// Fires <see cref="Bullet"/>s straight ahead from the muzzle and shows a short muzzle flash.
    /// The muzzle offset is in "facing right" space and mirrored for left.
    /// </summary>
    public class EnemyGun : MonoBehaviour
    {
        [SerializeField] private Bullet bulletPrefab = null;
        [SerializeField] private Vector2 muzzleOffset = new Vector2(1.3f, 0.75f);
        [SerializeField, Min(0f)] private float damage = 12f;
        [SerializeField, Min(0f)] private float knockback = 5f;
        [SerializeField] private LayerMask targetLayers;
        [Tooltip("Bullets stop at these (walls, ground).")]
        [SerializeField] private LayerMask blockLayers;
        [Tooltip("Optional sprite shown for a moment on each shot; place it at the muzzle.")]
        [SerializeField] private SpriteRenderer muzzleFlash = null;
        [SerializeField, Min(0f)] private float flashTime = 0.06f;

        private float _flashUntil;

        private void Awake()
        {
            if (targetLayers.value == 0) targetLayers = GameLayers.Player;
            if (blockLayers.value == 0) blockLayers = GameLayers.Ground;
            if (muzzleFlash != null) muzzleFlash.enabled = false;
        }

        public void ScaleDamage(float multiplier)
        {
            damage *= Mathf.Max(0f, multiplier);
        }

        public Vector2 MuzzlePosition(int facing)
        {
            return (Vector2)transform.position + new Vector2(muzzleOffset.x * facing, muzzleOffset.y);
        }

        public void Fire(int facing)
        {
            if (bulletPrefab == null)
            {
                return;
            }

            Bullet bullet = Instantiate(bulletPrefab, MuzzlePosition(facing), Quaternion.identity);
            bullet.Launch(new Vector2(facing, 0f), damage, knockback, gameObject, targetLayers, blockLayers);

            if (muzzleFlash != null)
            {
                muzzleFlash.enabled = true;
                _flashUntil = Time.time + flashTime;
            }
        }

        private void Update()
        {
            if (muzzleFlash != null && muzzleFlash.enabled && Time.time >= _flashUntil)
            {
                muzzleFlash.enabled = false;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            Gizmos.DrawWireSphere(MuzzlePosition(1), 0.1f);
        }
    }
}
