using System.Collections.Generic;
using DarkFantasy.CameraSystem;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Player melee: a three-swing combo (press attack again during a swing to chain into the
    /// next), plus reactions to being hit (knockback, stagger, blinking invulnerability) and death.
    /// Movement stays in <see cref="PlayerController"/>; this only locks or slows it.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Health))]
    public class PlayerCombat : MonoBehaviour
    {
        [Header("Attacks")]
        [SerializeField] private MeleeAttack[] combo = DefaultCombo();
        [SerializeField] private LayerMask targetLayers;
        [Tooltip("An attack pressed this long before it can start still fires.")]
        [SerializeField, Min(0f)] private float attackBufferTime = 0.2f;
        [Tooltip("After a swing ends, the next press continues the combo if it comes within this time.")]
        [SerializeField, Min(0f)] private float comboGraceTime = 0.25f;
        [Tooltip("Plays every sword swing this much faster than its combo timings (wind-up, hit and recovery).")]
        [SerializeField, Min(0.1f)] private float attackSpeed = 1.4f;

        [Header("Getting hit")]
        [SerializeField, Min(0f)] private float hurtStunTime = 0.35f;
        [SerializeField, Min(0f)] private float hurtShake = 0.25f;

        [Header("Death")]
        [SerializeField, Min(0f)] private float gameOverDelay = 1.6f;

        private PlayerController _controller;
        private Health _health;
        private Rigidbody2D _body;
        private IPlayerInput _input;
        private Animator _animator;
        private HitFlash _flash;
        private CameraFollow2D _cameraFollow;
        private PlayerShield _shield;
        private PlayerRoll _roll;
        private PlayerRifle _rifle;

        private readonly HashSet<IDamageable> _hitThisSwing = new HashSet<IDamageable>();
        private int _attackIndex = -1;
        private int _lastAttackIndex = -1;
        // Cycle mode (UseMoves): each press plays the next move in order, round and round.
        private bool _cycle;
        private int _cycleNext;
        private float _attackStartedAt;
        private float _lastAttackEndedAt = float.NegativeInfinity;
        private float _attackBufferedUntil = float.NegativeInfinity;
        private float _hurtEndsAt;
        private bool _hurt;
        private bool _dead;
        private float _gameOverAt = float.PositiveInfinity;

        public bool IsAttacking => _attackIndex >= 0;
        public bool IsDead => _dead;
        public bool IsHurt => _hurt;

        /// <summary>Index of the swing in progress (0..2), or -1.</summary>
        public int AttackIndex => _attackIndex;
        /// <summary>Seconds since the current swing started.</summary>
        /// <summary>Time into the current swing, in combo-timing seconds (sped up by attackSpeed).</summary>
        public float AttackTime => IsAttacking ? (Time.time - _attackStartedAt) * attackSpeed : 0f;
        public MeleeAttack CurrentAttack => IsAttacking ? combo[_attackIndex] : default;
        public float HurtStunTime => hurtStunTime;

        /// <summary>Swaps in another set of sword moves. With <paramref name="cycle"/>, every attack
        /// press plays the next move in order and after the last one starts again from the first,
        /// however long the pause between presses.</summary>
        public void UseMoves(MeleeAttack[] moves, bool cycle)
        {
            if (moves == null || moves.Length == 0) return;
            CancelAttack();
            combo = moves;
            _cycle = cycle;
            _cycleNext = 0;
            _lastAttackIndex = -1;
        }

        /// <summary>Adds moves after the current ones; from then on every attack press plays the next
        /// move in order, round and round. Returns the index of the first added move.</summary>
        public int AppendMoves(MeleeAttack[] moves)
        {
            int first = combo != null ? combo.Length : 0;
            if (moves == null || moves.Length == 0) return first;
            CancelAttack();
            var all = new MeleeAttack[first + moves.Length];
            if (first > 0) System.Array.Copy(combo, all, first);
            System.Array.Copy(moves, 0, all, first, moves.Length);
            combo = all;
            _cycle = true;
            _cycleNext = 0;
            _lastAttackIndex = -1;
            return first;
        }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _health = GetComponent<Health>();
            _body = GetComponent<Rigidbody2D>();
            _input = GetComponent<IPlayerInput>();
            _animator = GetComponentInChildren<Animator>();
            _flash = GetComponent<HitFlash>();
            _shield = GetComponent<PlayerShield>();
            _roll = GetComponent<PlayerRoll>();
            _rifle = GetComponent<PlayerRifle>();

            if (targetLayers.value == 0)
            {
                targetLayers = GameLayers.Enemy;
            }
        }

        private void Start()
        {
            if (UnityEngine.Camera.main != null)
            {
                _cameraFollow = UnityEngine.Camera.main.GetComponent<CameraFollow2D>();
            }
        }

        private void OnEnable()
        {
            _health = _health != null ? _health : GetComponent<Health>();
            _health.OnDamaged.AddListener(HandleDamaged);
            _health.OnDied.AddListener(HandleDied);
        }

        private void OnDisable()
        {
            _health.OnDamaged.RemoveListener(HandleDamaged);
            _health.OnDied.RemoveListener(HandleDied);
        }

        private void Update()
        {
            if (_dead)
            {
                if (Time.time >= _gameOverAt && GameManager.Exists)
                {
                    _gameOverAt = float.PositiveInfinity;
                    GameManager.Instance.EndGame("ÖLDÜN", false);
                }

                return;
            }

            if (!GameManager.IsGameplayActive)
            {
                return;
            }

            if (_input != null && _input.AttackPressed && !_controller.IsClimbing && (_rifle == null || !_rifle.IsOut))
            {
                _attackBufferedUntil = Time.time + attackBufferTime;
            }

            if (_hurt && Time.time >= _hurtEndsAt)
            {
                _hurt = false;
                _controller.MovementLocked = false;
                SetAction(false);
            }

            if (IsAttacking)
            {
                TickAttack();
            }
            else if ((_shield != null && _shield.IsBlocking) || (_roll != null && _roll.IsRolling))
            {
                // No swinging from behind the shield.
                _attackBufferedUntil = float.NegativeInfinity;
            }
            else if (!_hurt && Time.time <= _attackBufferedUntil)
            {
                if (_cycle)
                {
                    StartAttack(_cycleNext);
                }
                else
                {
                    bool continueCombo = Time.time - _lastAttackEndedAt <= comboGraceTime && _lastAttackIndex + 1 < combo.Length;
                    StartAttack(continueCombo ? _lastAttackIndex + 1 : 0);
                }
            }
        }

        private void TickAttack()
        {
            MeleeAttack attack = combo[_attackIndex];
            float t = (Time.time - _attackStartedAt) * attackSpeed;

            if (t >= attack.hitStart && t <= attack.hitEnd)
            {
                int hits = MeleeHitbox.Strike(gameObject, _controller.Facing, attack, targetLayers, _hitThisSwing);
                if (hits > 0 && _cameraFollow != null)
                {
                    _cameraFollow.Shake(attack.hitShake, 0.12f);
                }
            }

            bool hasNext = _cycle || _attackIndex + 1 < combo.Length;
            bool canChain = hasNext && t >= attack.comboOpensAt && Time.time <= _attackBufferedUntil;
            if (canChain)
            {
                StartAttack(_cycle ? _cycleNext : _attackIndex + 1);
                return;
            }

            if (t >= attack.duration)
            {
                EndAttack();
            }
        }

        private void StartAttack(int index)
        {
            if (combo == null || combo.Length == 0)
            {
                return;
            }

            _attackBufferedUntil = float.NegativeInfinity;

            // Let the player turn at the start of each swing, then commit to that direction.
            float move = _input != null ? _input.Move : 0f;
            if (Mathf.Abs(move) > 0.1f)
            {
                _controller.SetFacing(move > 0f ? 1 : -1);
            }

            _attackIndex = index;
            _cycleNext = (index + 1) % combo.Length;
            _attackStartedAt = Time.time;
            _hitThisSwing.Clear();

            MeleeAttack attack = combo[index];
            _controller.FacingLocked = true;
            _controller.MoveSpeedMultiplier = attack.moveMultiplier;

            SetAction(true);
            AnimatorParams.SetTrigger(_animator, attack.trigger);
        }

        private void EndAttack()
        {
            _lastAttackIndex = _attackIndex;
            _lastAttackEndedAt = Time.time;
            _attackIndex = -1;
            _controller.FacingLocked = false;
            _controller.MoveSpeedMultiplier = 1f;
            SetAction(false);
        }

        /// <summary>Stops a swing at once, e.g. to roll out of it.</summary>
        public void InterruptAttack()
        {
            CancelAttack();
        }

        private void CancelAttack()
        {
            if (IsAttacking)
            {
                EndAttack();
                _lastAttackIndex = -1;
            }

            _attackBufferedUntil = float.NegativeInfinity;
        }

        private void HandleDamaged(DamageInfo info)
        {
            if (_dead)
            {
                return;
            }

            CancelAttack();

            _hurt = true;
            _hurtEndsAt = Time.time + hurtStunTime;
            _controller.MovementLocked = true;

            if (info.Knockback > 0f)
            {
                _body.linearVelocity = info.Direction * info.Knockback;
            }

            if (Mathf.Abs(info.Direction.x) > 0.01f)
            {
                // Face the attacker, as if recoiling from the blow.
                _controller.SetFacing(info.Direction.x > 0f ? -1 : 1);
            }

            SetAction(true);
            AnimatorParams.SetTrigger(_animator, AnimatorParams.Hurt);

            if (_flash != null)
            {
                _flash.Flash();
                _flash.Blink(_health.InvulnerabilityAfterHit);
            }

            if (_cameraFollow != null)
            {
                _cameraFollow.Shake(hurtShake, 0.2f);
            }
        }

        private void HandleDied()
        {
            _dead = true;
            CancelAttack();
            _controller.MovementLocked = true;
            _gameOverAt = Time.time + gameOverDelay;

            SetAction(true);
            AnimatorParams.ResetTrigger(_animator, AnimatorParams.Hurt);
            AnimatorParams.SetTrigger(_animator, AnimatorParams.Death);

            if (_flash != null)
            {
                _flash.StopAll();
            }
        }

        private void SetAction(bool active)
        {
            // Checked every time: the controller can be assigned or rebuilt after Awake.
            if (AnimatorParams.HasParameter(_animator, AnimatorParams.Action))
            {
                AnimatorParams.SetBool(_animator, AnimatorParams.Action, active || _dead);
            }
        }

        private static MeleeAttack[] DefaultCombo()
        {
            // Timings match the Fantasy Warrior sheets played at 14 fps.
            return new[]
            {
                new MeleeAttack
                {
                    trigger = AnimatorParams.Attack1Name, duration = 0.5f, hitStart = 0.26f, hitEnd = 0.4f,
                    damage = 20f, knockback = 5f, hitboxOffset = new Vector2(1.5f, 0.1f), hitboxSize = new Vector2(3f, 2.4f),
                    moveMultiplier = 0.15f, comboOpensAt = 0.3f, hitShake = 0.08f
                },
                new MeleeAttack
                {
                    trigger = AnimatorParams.Attack2Name, duration = 0.5f, hitStart = 0.12f, hitEnd = 0.3f,
                    damage = 25f, knockback = 6f, hitboxOffset = new Vector2(0.7f, 0.2f), hitboxSize = new Vector2(4.6f, 2.6f),
                    moveMultiplier = 0.15f, comboOpensAt = 0.28f, hitShake = 0.1f
                },
                new MeleeAttack
                {
                    trigger = AnimatorParams.Attack3Name, duration = 0.58f, hitStart = 0.27f, hitEnd = 0.42f,
                    damage = 40f, knockback = 10f, hitboxOffset = new Vector2(1.7f, 0.4f), hitboxSize = new Vector2(3.6f, 3.2f),
                    moveMultiplier = 0f, comboOpensAt = 1f, hitShake = 0.2f
                }
            };
        }

        private void OnDrawGizmosSelected()
        {
            if (combo == null)
            {
                return;
            }

            int facing = _controller != null ? _controller.Facing : 1;
            for (int i = 0; i < combo.Length; i++)
            {
                MeleeHitbox.DrawGizmo(transform, facing, combo[i], i == _attackIndex ? Color.red : new Color(1f, 0.5f, 0f, 0.5f));
            }
        }
    }
}
