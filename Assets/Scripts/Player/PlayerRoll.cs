using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Dodge roll: a quick dash along the ground with invulnerability for most of it, so
    /// bullets fly straight through and enemies can be rolled past. Rolls toward the held
    /// direction, or the way the player faces. Cancels a swing or a raised shield.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Health))]
    public class PlayerRoll : MonoBehaviour, IEvasive
    {
        [Tooltip("Length of the roll; the 8 roll frames are spread over it.")]
        [SerializeField, Min(0.1f)] private float duration = 0.5f;
        [SerializeField, Min(0f)] private float speed = 11f;
        [Tooltip("From this point of the roll (0..1) the player slows down to stand up.")]
        [SerializeField, Range(0f, 1f)] private float slowDownFrom = 0.6f;
        [Tooltip("Invulnerable from the start of the roll until this point (0..1).")]
        [SerializeField, Range(0f, 1f)] private float invulnerableUntil = 0.7f;
        [SerializeField, Min(0f)] private float cooldown = 0.3f;
        [Tooltip("A roll pressed this long before it is possible still happens.")]
        [SerializeField, Min(0f)] private float inputBuffer = 0.15f;
        [SerializeField] private bool groundOnly = true;

        private PlayerController _controller;
        private PlayerCombat _combat;
        private Health _health;
        private Rigidbody2D _body;
        private IPlayerInput _input;
        private Animator _animator;

        private float _startedAt;
        private float _readyAt;
        private float _bufferedUntil = float.NegativeInfinity;
        private int _direction = 1;

        public bool IsRolling { get; private set; }
        public bool IsEvading => IsRolling && Progress < invulnerableUntil;
        public float Progress => Mathf.Clamp01((Time.time - _startedAt) / duration);

        private PlayerRifle _rifle;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            _health = GetComponent<Health>();
            _body = GetComponent<Rigidbody2D>();
            _input = GetComponent<IPlayerInput>();
            _rifle = GetComponent<PlayerRifle>();
            _animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            _health.OnDamaged.AddListener(HandleDamaged);
            _health.OnDied.AddListener(HandleDamaged);
        }

        private void OnDisable()
        {
            _health.OnDamaged.RemoveListener(HandleDamaged);
            _health.OnDied.RemoveListener(HandleDamaged);
            if (IsRolling)
            {
                Finish(true);
            }
        }

        private void Update()
        {
            if (!GameManager.IsGameplayActive)
            {
                return;
            }

            if (_input != null && _input.RollPressed && !_controller.IsClimbing && (_rifle == null || !_rifle.IsOut))
            {
                _bufferedUntil = Time.time + inputBuffer;
            }

            if (IsRolling)
            {
                _health.Invulnerable = IsEvading;
                if (Progress >= 1f)
                {
                    Finish(true);
                }

                return;
            }

            if (Time.time <= _bufferedUntil && CanRoll())
            {
                StartRoll();
            }
        }

        private void FixedUpdate()
        {
            if (!IsRolling || !GameManager.IsGameplayActive)
            {
                return;
            }

            float t = Progress;
            float pace = t < slowDownFrom ? 1f : 1f - Mathf.InverseLerp(slowDownFrom, 1f, t);
            Vector2 velocity = _body.linearVelocity;
            velocity.x = _direction * speed * pace;
            _body.linearVelocity = velocity;
        }

        private bool CanRoll()
        {
            if (Time.time < _readyAt || (_combat != null && (_combat.IsDead || _combat.IsHurt)))
            {
                return false;
            }

            return !groundOnly || _controller.IsGrounded;
        }

        private void StartRoll()
        {
            _bufferedUntil = float.NegativeInfinity;
            if (_combat != null)
            {
                _combat.InterruptAttack();
            }

            float move = _input != null ? _input.Move : 0f;
            _direction = Mathf.Abs(move) > 0.1f ? (move > 0f ? 1 : -1) : _controller.Facing;
            _controller.SetFacing(_direction);

            IsRolling = true;
            _startedAt = Time.time;
            _health.Invulnerable = true;
            _controller.MovementLocked = true;
            _controller.FacingLocked = true;

            SetAction(true);
            AnimatorParams.SetTrigger(_animator, AnimatorParams.Roll);
        }

        /// <param name="restoreControl">False when a hit or death took over the controls.</param>
        private void Finish(bool restoreControl)
        {
            IsRolling = false;
            _health.Invulnerable = false;
            _readyAt = Time.time + cooldown;
            _controller.FacingLocked = false;
            if (restoreControl)
            {
                _controller.MovementLocked = false;
                SetAction(false);
            }
        }

        private void HandleDamaged(DamageInfo _)
        {
            HandleDamaged();
        }

        private void HandleDamaged()
        {
            // Hit after the invulnerable part: the hurt reaction (PlayerCombat) owns the controls now.
            if (IsRolling)
            {
                Finish(false);
            }
        }

        private void SetAction(bool active)
        {
            if (AnimatorParams.HasParameter(_animator, AnimatorParams.Action))
            {
                AnimatorParams.SetBool(_animator, AnimatorParams.Action, active);
            }
        }
    }
}
