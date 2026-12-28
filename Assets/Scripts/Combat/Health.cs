using DarkFantasy.Core;
using UnityEngine;
using UnityEngine.Events;

namespace DarkFantasy.Combat
{
    /// <summary>
    /// Reusable hit points container. Goes on the player, on enemies and on
    /// breakable props alike; listeners react through the UnityEvents.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float invulnerabilityAfterHit = 0.1f;

        [Header("Events")]
        public UnityEvent<float, float> OnHealthChanged = new UnityEvent<float, float>();
        public UnityEvent<DamageInfo> OnDamaged = new UnityEvent<DamageInfo>();
        public UnityEvent OnDied = new UnityEvent();

        private float _current;
        private float _invulnerableUntil;

        public float Max => maxHealth;
        public float Current => _current;
        public float Normalized => maxHealth <= 0f ? 0f : _current / maxHealth;
        public bool IsAlive => _current > 0f;
        public float InvulnerabilityAfterHit => invulnerabilityAfterHit;

        /// <summary>While true, all damage is ignored (e.g. during a dodge roll).</summary>
        public bool Invulnerable { get; set; }

        /// <summary>Scales incoming damage, e.g. a boss's armour. 1 = normal.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        /// <summary>Damage never takes health below this (0 = it can kill), e.g. a boss that must
        /// reach a story beat before he can fall.</summary>
        public float Floor { get; set; }

        private void Awake()
        {
            _current = maxHealth;
        }

        private void Start()
        {
            OnHealthChanged.Invoke(_current, maxHealth);
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive || info.Amount <= 0f || Invulnerable || Time.time < _invulnerableUntil)
            {
                return;
            }

            _invulnerableUntil = Time.time + invulnerabilityAfterHit;
            info.Amount *= Mathf.Max(0f, DamageMultiplier) * DifficultyScale();
            _current = Mathf.Max(Mathf.Max(0f, Floor), _current - info.Amount);

            OnDamaged.Invoke(info);
            OnHealthChanged.Invoke(_current, maxHealth);

            if (!IsAlive)
            {
                OnDied.Invoke();
            }
        }

        private float DifficultyScale()
        {
            int side = 1 << gameObject.layer;
            if ((side & GameLayers.Player) != 0) return Difficulty.HeroDamageTaken;
            return side == 1 << LayerMask.NameToLayer(GameLayers.EnemyName) ? Difficulty.EnemyDamageTaken : 1f;
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f)
            {
                return;
            }

            _current = Mathf.Min(maxHealth, _current + amount);
            OnHealthChanged.Invoke(_current, maxHealth);
        }

        /// <summary>Changes the maximum, e.g. to make later waves tougher. Optionally refills.</summary>
        public void SetMaxHealth(float value, bool refill)
        {
            maxHealth = Mathf.Max(1f, value);
            _current = refill ? maxHealth : Mathf.Min(_current, maxHealth);
            OnHealthChanged.Invoke(_current, maxHealth);
        }

        /// <summary>Sets the current points (kept above 0) without damage events, e.g. a fight carried on into the next scene.</summary>
        public void SetCurrent(float value)
        {
            _current = Mathf.Clamp(value, 1f, maxHealth);
            OnHealthChanged.Invoke(_current, maxHealth);
        }

        /// <summary>Refills to full without firing damage events. Used on respawn.</summary>
        public void ResetHealth()
        {
            _current = maxHealth;
            _invulnerableUntil = 0f;
            OnHealthChanged.Invoke(_current, maxHealth);
        }
    }
}
