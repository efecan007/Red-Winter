using System;
using System.Collections.Generic;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;

namespace DarkFantasy.Enemies
{
    /// <summary>
    /// Enemy brain: patrol around its post, chase the player once seen, attack when in reach,
    /// stagger when hit, and die. Attacks with a melee swing, or, when it has an
    /// <see cref="EnemyGun"/>, stops at range, aims and shoots. Animates through an Animator
    /// with the player's layout, or through a <see cref="SpriteRig"/> for single-frame art.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public class EnemyController : MonoBehaviour
    {
        private enum Mode { Patrol, Chase, Attack, Hurt, Dead }

        /// <summary>Raised once when any enemy dies. Used to track level progress.</summary>
        public static event Action<EnemyController> AnyDied;

        /// <summary>Counts the kill of something that is not a soldier (a flying robot): the
        /// kill counter goes up; the wave director ignores it (it gets no soldier).</summary>
        public static void ReportOtherKill()
        {
            AnyDied?.Invoke(null);
        }

        [Header("Movement")]
        [SerializeField, Min(0f)] private float patrolSpeed = 1.3f;
        [SerializeField, Min(0f)] private float chaseSpeed = 3.2f;
        [SerializeField, Min(0f)] private float patrolRadius = 3f;
        [SerializeField] private Vector2 patrolPauseRange = new Vector2(1f, 2.5f);

        [Header("Senses")]
        [SerializeField, Min(0f)] private float detectRange = 8f;
        [SerializeField, Min(0f)] private float loseRange = 12f;
        [Tooltip("Ignore the player when they are this much higher or lower (e.g. on a ledge).")]
        [SerializeField, Min(0f)] private float verticalTolerance = 2.5f;

        [Header("Attack")]
        [SerializeField] private MeleeAttack attack = new MeleeAttack
        {
            trigger = AnimatorParams.Attack1Name, duration = 0.75f, hitStart = 0.45f, hitEnd = 0.6f,
            damage = 15f, knockback = 8f, hitboxOffset = new Vector2(1.5f, 0.1f), hitboxSize = new Vector2(2.8f, 2.4f),
            moveMultiplier = 0f, comboOpensAt = 1f, hitShake = 0f
        };
        [Tooltip("Starts a swing when the player is this close horizontally.")]
        [SerializeField, Min(0f)] private float attackRange = 2.2f;
        [SerializeField, Min(0f)] private float attackCooldown = 1.1f;
        [Tooltip("Animation is slowed by this much during the wind-up so the player can read it.")]
        [SerializeField, Range(0.2f, 1f)] private float windUpAnimationSpeed = 0.6f;
        [SerializeField] private LayerMask targetLayers;

        [Header("Ranged (used when a gun is set)")]
        [SerializeField] private EnemyGun gun = null;
        [Tooltip("Pause before the shot, so the player can read it and jump.")]
        [SerializeField, Min(0f)] private float aimTime = 0.5f;
        [SerializeField, Min(0f)] private float afterShotTime = 0.35f;

        [Header("Obstacles")]
        [Tooltip("Jump over low obstacles (e.g. sandbags) in the way, up to this height; 0 = never jump.")]
        [SerializeField, Min(0f)] private float maxJumpHeight = 0f;
        [Tooltip("Extra height cleared above the obstacle's top.")]
        [SerializeField, Min(0f)] private float jumpClearance = 0.6f;

        [Header("Reactions")]
        [SerializeField, Min(0f)] private float hurtStunTime = 0.35f;
        [Tooltip("1 = full knockback, 0 = immovable.")]
        [SerializeField, Range(0f, 1f)] private float knockbackTaken = 0.8f;
        [SerializeField, Min(0f)] private float corpseLifetime = 3f;

        [Header("References")]
        [SerializeField] private Transform visual;
        [SerializeField] private Animator animator;
        [Tooltip("Optional procedural animation for art without animation frames.")]
        [SerializeField] private SpriteRig rig = null;
        [SerializeField] private LayerMask groundLayers;

        private Rigidbody2D _body;
        private Health _health;
        private HitFlash _flash;
        private Collider2D _collider;
        private Transform _player;
        private Health _playerHealth;

        private readonly HashSet<IDamageable> _hitThisSwing = new HashSet<IDamageable>();
        private Mode _mode = Mode.Patrol;
        private int _facing = 1;
        private float _homeX;
        private int _patrolDirection;
        private float _patrolSwitchAt;
        private float _modeStartedAt;
        private float _nextAttackAt;
        private float _destroyAt = float.PositiveInfinity;
        private bool _hunting;
        private float _personalSpace = 1f;
        private bool _shotFired;
        private float _nextJumpAt;

        public bool IsDead => _mode == Mode.Dead;
        private float StunTime => hurtStunTime * Difficulty.SoldierStun;
        private float AimTime => aimTime * Difficulty.SoldierAim;

        /// <summary>
        /// Wave mode: always go after the player wherever they are, instead of guarding a post.
        /// Still only swings when the player is at roughly the same height.
        /// </summary>
        public void Hunt()
        {
            _hunting = true;
            if (_mode == Mode.Patrol)
            {
                SetMode(Mode.Chase);
            }
        }

        /// <summary>
        /// Lets this soldier jump over obstacles up to <paramref name="height"/> tall (and step down
        /// from them on the other side). Set by a level's wave director.
        /// </summary>
        public void EnableObstacleJumping(float height)
        {
            maxJumpHeight = Mathf.Max(0f, height);
        }

        /// <summary>Scales swing damage, e.g. for tougher later waves.</summary>
        public void ScaleDamage(float multiplier)
        {
            attack.damage *= Mathf.Max(0f, multiplier);
            if (gun != null) gun.ScaleDamage(multiplier);
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            _flash = GetComponent<HitFlash>();
            _collider = GetComponent<Collider2D>();
            _body.freezeRotation = true;
            _homeX = transform.position.x;
            // Each knight stops at a slightly different distance so a group fans out.
            _personalSpace = UnityEngine.Random.Range(0.55f, 1f);

            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (visual == null) visual = animator != null ? animator.transform : transform;
            if (rig == null) rig = visual.GetComponent<SpriteRig>();
            if (gun == null) gun = GetComponent<EnemyGun>();
            if (targetLayers.value == 0) targetLayers = GameLayers.Player;
            if (groundLayers.value == 0) groundLayers = GameLayers.Ground;

            // Bodies pass through each other; damage only comes from swings.
            int enemyLayer = LayerMask.NameToLayer(GameLayers.EnemyName);
            int playerLayer = LayerMask.NameToLayer(GameLayers.PlayerName);
            if (enemyLayer >= 0)
            {
                Physics2D.IgnoreLayerCollision(enemyLayer, enemyLayer, true);
                if (playerLayer >= 0) Physics2D.IgnoreLayerCollision(enemyLayer, playerLayer, true);
            }
        }

        private void Start()
        {
            PlayerCombat player = FindFirstObjectByType<PlayerCombat>();
            if (player != null)
            {
                _player = player.transform;
                _playerHealth = player.GetComponent<Health>();
            }

            StartPatrolLeg();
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
            if (_mode == Mode.Dead)
            {
                if (Time.time >= _destroyAt)
                {
                    Destroy(gameObject);
                }

                return;
            }

            if (!GameManager.IsGameplayActive)
            {
                return;
            }

            switch (_mode)
            {
                case Mode.Patrol:
                    if (_hunting ? PlayerAlive() : CanSeePlayer(detectRange)) SetMode(Mode.Chase);
                    else if (Time.time >= _patrolSwitchAt) StartPatrolLeg();
                    break;

                case Mode.Chase:
                    if (_hunting ? !PlayerAlive() : !CanSeePlayer(loseRange)) { SetMode(Mode.Patrol); StartPatrolLeg(); break; }
                    FacePlayer();
                    if (Mathf.Abs(_player.position.x - transform.position.x) <= attackRange && SameHeightAsPlayer() && Time.time >= _nextAttackAt)
                    {
                        StartAttack();
                    }
                    break;

                case Mode.Attack:
                    TickAttack();
                    break;

                case Mode.Hurt:
                    if (Time.time - _modeStartedAt >= StunTime)
                    {
                        SetAction(false);
                        SetMode((_hunting ? PlayerAlive() : CanSeePlayer(loseRange)) ? Mode.Chase : Mode.Patrol);
                    }
                    break;
            }

            UpdateAnimator();
        }

        private void FixedUpdate()
        {
            if (_mode == Mode.Dead || !GameManager.IsGameplayActive)
            {
                StopHorizontal(40f);
                return;
            }

            switch (_mode)
            {
                case Mode.Patrol:
                {
                    float fromHome = transform.position.x - _homeX;
                    if (_patrolDirection != 0 && Mathf.Abs(fromHome) >= patrolRadius && Mathf.Sign(fromHome) == _patrolDirection)
                    {
                        _patrolDirection = 0;
                    }

                    Move(_patrolDirection, patrolSpeed);
                    break;
                }
                case Mode.Chase:
                {
                    float dx = _player.position.x - transform.position.x;
                    // Stop just inside reach rather than walking into the player.
                    int direction = Mathf.Abs(dx) > attackRange * 0.8f * _personalSpace ? (dx > 0f ? 1 : -1) : 0;
                    Move(direction, chaseSpeed * Difficulty.SoldierSpeed);
                    break;
                }
                case Mode.Attack:
                    StopHorizontal(60f);
                    break;
                case Mode.Hurt:
                    StopHorizontal(15f);
                    break;
            }
        }

        // ----------------------------------------------------------- behaviour

        private bool CanSeePlayer(float range)
        {
            if (_player == null || _playerHealth == null || !_playerHealth.IsAlive)
            {
                return false;
            }

            Vector2 delta = _player.position - transform.position;
            return Mathf.Abs(delta.x) <= range && Mathf.Abs(delta.y) <= verticalTolerance;
        }

        private bool PlayerAlive()
        {
            return _player != null && _playerHealth != null && _playerHealth.IsAlive;
        }

        private bool SameHeightAsPlayer()
        {
            return _player != null && Mathf.Abs(_player.position.y - transform.position.y) <= verticalTolerance;
        }

        private void StartPatrolLeg()
        {
            float fromHome = transform.position.x - _homeX;
            if (_patrolDirection != 0 || UnityEngine.Random.value < 0.35f)
            {
                _patrolDirection = 0; // pause
                _patrolSwitchAt = Time.time + UnityEngine.Random.Range(patrolPauseRange.x, patrolPauseRange.y);
                return;
            }

            _patrolDirection = Mathf.Abs(fromHome) > patrolRadius * 0.5f ? -(int)Mathf.Sign(fromHome) : (UnityEngine.Random.value < 0.5f ? -1 : 1);
            _patrolSwitchAt = Time.time + UnityEngine.Random.Range(1.5f, 3f);
        }

        private void StartAttack()
        {
            SetMode(Mode.Attack);
            _hitThisSwing.Clear();
            _shotFired = false;
            SetAction(true);
            AnimatorParams.SetTrigger(animator, attack.trigger);
        }

        private void TickAttack()
        {
            float t = Time.time - _modeStartedAt;

            if (gun != null)
            {
                TickShot(t);
                return;
            }

            if (animator != null)
            {
                animator.speed = t < attack.hitStart ? windUpAnimationSpeed : 1f;
            }

            if (t >= attack.hitStart && t <= attack.hitEnd)
            {
                MeleeHitbox.Strike(gameObject, _facing, attack, targetLayers, _hitThisSwing);
            }

            if (t >= attack.duration)
            {
                EndAttack();
            }
        }

        private void TickShot(float t)
        {
            if (!_shotFired && t >= AimTime)
            {
                _shotFired = true;
                gun.Fire(_facing);
                if (rig != null) rig.Recoil();
            }

            if (t >= AimTime + afterShotTime)
            {
                EndAttack();
            }
        }

        private void EndAttack()
        {
            if (animator != null) animator.speed = 1f;
            SetAction(false);
            _nextAttackAt = Time.time + attackCooldown * Difficulty.SoldierWait;
            SetMode(Mode.Chase);
        }

        private void HandleDamaged(DamageInfo info)
        {
            if (_mode == Mode.Dead)
            {
                return;
            }

            if (_mode == Mode.Attack && animator != null)
            {
                animator.speed = 1f;
            }

            SetMode(Mode.Hurt);
            _nextAttackAt = Mathf.Max(_nextAttackAt, Time.time + StunTime + 0.2f);

            if (info.Knockback > 0f)
            {
                _body.linearVelocity = info.Direction * (info.Knockback * knockbackTaken);
            }

            if (Mathf.Abs(info.Direction.x) > 0.01f)
            {
                SetFacing(info.Direction.x > 0f ? -1 : 1);
            }

            SetAction(true);
            AnimatorParams.SetTrigger(animator, AnimatorParams.Hurt);
            if (rig != null) rig.Hurt();

            if (_flash != null)
            {
                _flash.Flash();
            }
        }

        private void HandleDied()
        {
            SetMode(Mode.Dead);
            _destroyAt = Time.time + corpseLifetime;

            if (animator != null)
            {
                animator.speed = 1f;
            }

            AnimatorParams.ResetTrigger(animator, AnimatorParams.Hurt);
            AnimatorParams.SetTrigger(animator, AnimatorParams.Death);
            if (rig != null) rig.Die();

            SetAction(true);

            // Freeze the body where it fell so the corpse neither blocks nor gets hit.
            _body.linearVelocity = Vector2.zero;
            _body.bodyType = RigidbodyType2D.Kinematic;
            if (_collider != null)
            {
                _collider.enabled = false;
            }

            AnyDied?.Invoke(this);
        }

        // ------------------------------------------------------------- helpers

        private void SetMode(Mode mode)
        {
            _mode = mode;
            _modeStartedAt = Time.time;
        }

        private void FacePlayer()
        {
            if (_player != null)
            {
                float dx = _player.position.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.2f) SetFacing(dx > 0f ? 1 : -1);
            }
        }

        private void Move(int direction, float speed)
        {
            bool grounded = IsGrounded();
            if (direction != 0)
            {
                SetFacing(direction);
                // In the air (jumping an obstacle) he keeps going; on the ground he does not walk off edges.
                if (grounded && !HasGroundAhead(direction))
                {
                    direction = 0;
                }
            }

            Vector2 velocity = _body.linearVelocity;
            velocity.x = Mathf.MoveTowards(velocity.x, direction * speed, 40f * Time.fixedDeltaTime);

            if (direction != 0 && grounded && maxJumpHeight > 0f && Time.time >= _nextJumpAt)
            {
                float height = ObstacleHeightAhead(direction, speed);
                if (height > 0.25f && height <= maxJumpHeight)
                {
                    float gravity = Mathf.Abs(Physics2D.gravity.y * _body.gravityScale);
                    velocity.y = Mathf.Sqrt(2f * gravity * (height + jumpClearance));
                    velocity.x = direction * speed;
                    _nextJumpAt = Time.time + 0.6f;
                }
            }

            _body.linearVelocity = velocity;
        }

        private bool IsGrounded()
        {
            if (_collider == null) return true;
            if (_body.linearVelocity.y > 0.5f) return false;
            Bounds bounds = _collider.bounds;
            var origin = new Vector2(bounds.center.x, bounds.min.y + 0.05f);
            var size = new Vector2(bounds.size.x * 0.8f, 0.05f);
            return Physics2D.BoxCast(origin, size, 0f, Vector2.down, 0.12f, groundLayers).collider != null;
        }

        /// <summary>
        /// Height (above his feet) of a solid thing just ahead at knee level, or 0 when the way is clear.
        /// Walls too tall to jump come back taller than <see cref="maxJumpHeight"/>.
        /// </summary>
        private float ObstacleHeightAhead(int direction, float speed)
        {
            Bounds bounds = _collider.bounds;
            float feet = bounds.min.y;
            var knee = new Vector2(bounds.center.x, feet + 0.3f);
            float look = bounds.extents.x + 0.45f + speed * 0.12f;
            RaycastHit2D wall = Physics2D.Raycast(knee, new Vector2(direction, 0f), look, groundLayers);
            if (wall.collider == null) return 0f;

            float top = feet + maxJumpHeight + 0.5f;
            var above = new Vector2(wall.point.x + direction * 0.1f, top);
            RaycastHit2D surface = Physics2D.Raycast(above, Vector2.down, top - feet, groundLayers);
            if (surface.collider == null) return 0f;
            return surface.point.y - feet;
        }

        private void StopHorizontal(float deceleration)
        {
            Vector2 velocity = _body.linearVelocity;
            velocity.x = Mathf.MoveTowards(velocity.x, 0f, deceleration * Time.fixedDeltaTime);
            _body.linearVelocity = velocity;
        }

        private bool HasGroundAhead(int direction)
        {
            if (_collider == null)
            {
                return true;
            }

            Bounds bounds = _collider.bounds;
            var origin = new Vector2(bounds.center.x + direction * (bounds.extents.x + 0.2f), bounds.min.y + 0.1f);
            // A soldier that jumps obstacles may also step down from them.
            float drop = Mathf.Max(0.6f, maxJumpHeight + 0.2f);
            return Physics2D.Raycast(origin, Vector2.down, drop, groundLayers).collider != null;
        }

        private void SetFacing(int direction)
        {
            if (direction == 0 || direction == _facing)
            {
                return;
            }

            _facing = direction;
            Vector3 scale = visual.localScale;
            scale.x = Mathf.Abs(scale.x) * _facing;
            visual.localScale = scale;
        }

        private void SetAction(bool active)
        {
            // Checked every time: the controller can be assigned or rebuilt after Awake.
            if (AnimatorParams.HasParameter(animator, AnimatorParams.Action))
            {
                AnimatorParams.SetBool(animator, AnimatorParams.Action, active || _mode == Mode.Dead);
            }
        }

        private void UpdateAnimator()
        {
            if (rig != null)
            {
                rig.SetMoving(Mathf.Abs(_body.linearVelocity.x) / Mathf.Max(chaseSpeed, 0.01f));
            }

            if (animator == null || !AnimatorParams.IsReady(animator))
            {
                return;
            }

            float speed = Mathf.Abs(_body.linearVelocity.x);
            animator.SetInteger(AnimatorParams.State, speed > 0.1f ? (int)PlayerMovementState.Walk : (int)PlayerMovementState.Idle);
            animator.SetFloat(AnimatorParams.Speed, speed);
            animator.SetFloat(AnimatorParams.WalkSpeedMultiplier, Mathf.Lerp(0.6f, 1.1f, speed / Mathf.Max(chaseSpeed, 0.01f)));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, new Vector3(detectRange * 2f, verticalTolerance * 2f, 0f));
            MeleeHitbox.DrawGizmo(transform, _facing, attack, Color.red);
        }
    }
}
