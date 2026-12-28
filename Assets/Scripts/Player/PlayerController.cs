using System;
using DarkFantasy.Core;
using UnityEngine;
using UnityEngine.Serialization;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Rigidbody2D driven side-on movement: walk, run (Shift), jump with variable height, sprite facing
    /// and the Idle / Walk / Jump / Fall locomotion state. Reads intent through
    /// <see cref="IPlayerInput"/> only, so it has no idea which device is driving it.
    /// Visuals are handled separately by <see cref="PlayerAnimator"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        private const float MoveDeadZone = 0.01f;
        private const float WalkSpeedThreshold = 0.1f;
        private const float VerticalSpeedThreshold = 0.01f;

        [Header("Movement")]
        [Tooltip("Top walking speed in units per second.")]
        [SerializeField, Min(0f)] private float moveSpeed = 6f;
        [Tooltip("Running (Shift held) is this many times the walking speed.")]
        [SerializeField, Min(1f)] private float runMultiplier = 1.5f;
        [Tooltip("How fast the player reaches top speed (units/s²).")]
        [SerializeField, Min(0f)] private float acceleration = 60f;
        [Tooltip("How fast the player stops when there is no input (units/s²).")]
        [SerializeField, Min(0f)] private float deceleration = 80f;
        [Tooltip("Fraction of acceleration available while airborne, for less twitchy air control.")]
        [SerializeField, Range(0f, 1f)] private float airControl = 0.8f;

        [Header("Jump")]
        [Tooltip("Upward velocity applied at the start of a jump. Higher means a higher jump.")]
        [FormerlySerializedAs("jumpVelocity")]
        [SerializeField, Min(0f)] private float jumpForce = 12f;
        [Tooltip("Upward velocity is multiplied by this when the jump key is released early.")]
        [SerializeField, Range(0f, 1f)] private float jumpCutMultiplier = 0.5f;
        [Tooltip("Extra gravity while falling, so jumps feel weighty instead of floaty.")]
        [SerializeField, Min(0f)] private float fallGravityMultiplier = 1.6f;
        [SerializeField, Min(0f)] private float maxFallSpeed = 20f;
        [Tooltip("A jump pressed this long before landing still fires on landing.")]
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.1f;
        [Tooltip("Minimum time between two jumps. Stops a second jump while the ground probe still touches the floor right after take-off.")]
        [SerializeField, Min(0f)] private float jumpCooldown = 0.15f;

        [Header("References")]
        [SerializeField] private GroundSensor groundSensor;
        [Tooltip("Transform that gets mirrored when turning. Use the sprite child, not the root, so colliders stay put.")]
        [SerializeField] private Transform visualRoot;

        private Rigidbody2D _body;
        private IPlayerInput _input;
        private float _baseGravityScale;
        private float _jumpBufferedUntil = float.NegativeInfinity;
        private float _lastJumpTime = float.NegativeInfinity;
        private bool _jumpCutApplied;
        private bool _wasGrounded;
        private int _facing = 1;

        /// <summary>Raised whenever <see cref="State"/> changes, with (previous, current).</summary>
        public event Action<PlayerMovementState, PlayerMovementState> StateChanged;

        /// <summary>-1 when facing left, +1 when facing right. Used later for aiming the staff.</summary>
        public int Facing => _facing;

        public bool IsGrounded => ScriptedVelocity.HasValue || (groundSensor != null && groundSensor.IsGrounded);

        /// <summary>Set while a cutscene walks the hero by hand (body switched off): the rig then
        /// animates this speed, and he counts as standing on the floor.</summary>
        public Vector2? ScriptedVelocity { get; set; }

        public PlayerMovementState State { get; private set; } = PlayerMovementState.Idle;

        public Vector2 Velocity => ScriptedVelocity ?? (_body != null ? _body.linearVelocity : Vector2.zero);

        /// <summary>Walking speed; running goes above it.</summary>
        public float MoveSpeed => moveSpeed;

        /// <summary>True while he runs. Starts on the ground; a jump keeps the run going.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>0 at walking speed or below, 1 at full running speed.</summary>
        public float Run01 => runMultiplier > 1f && moveSpeed > 0f
            ? Mathf.Clamp01((Mathf.Abs(Velocity.x) / moveSpeed - 1f) / (runMultiplier - 1f))
            : 0f;

        public float JumpForce => jumpForce;

        /// <summary>
        /// While true (hurt, dead) input is ignored: no running, jumping or turning, and the
        /// body keeps whatever velocity knockback gave it, slowly braking to a stop.
        /// </summary>
        public bool MovementLocked { get; set; }

        /// <summary>Scales run speed, e.g. slowed down mid-swing. 1 = normal.</summary>
        public float MoveSpeedMultiplier { get; set; } = 1f;

        /// <summary>Stops input from turning the character, e.g. while a swing is committed.</summary>
        public bool FacingLocked { get; set; }

        /// <summary>Set by <see cref="PlayerLadder"/> while on a ladder: this controller then leaves the body alone.</summary>
        public bool IsClimbing { get; set; }

        /// <summary>Turns the character to face left (-1) or right (+1) regardless of input.</summary>
        public void SetFacing(int direction)
        {
            if (direction == 0 || direction == _facing)
            {
                return;
            }

            _facing = direction > 0 ? 1 : -1;
            ApplyFacingToVisual();
        }

        private void Reset()
        {
            // Sensible defaults when the component is first added in the editor.
            Rigidbody2D body = GetComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            ConfigureBody(body);

            CapsuleCollider2D capsule = GetComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(0.55f, 1.74f);
            capsule.offset = Vector2.zero;
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            ConfigureBody(_body);
            _baseGravityScale = _body.gravityScale;
            EnsureFrictionlessCollider();

            _input = GetComponent<IPlayerInput>();

            if (groundSensor == null)
            {
                groundSensor = GetComponentInChildren<GroundSensor>();
            }

            if (visualRoot == null)
            {
                visualRoot = transform;
            }

            if (_input == null)
            {
                Debug.LogError($"{nameof(PlayerController)} on '{name}' found no {nameof(IPlayerInput)} component.", this);
            }

            if (groundSensor == null)
            {
                Debug.LogError($"{nameof(PlayerController)} on '{name}' has no {nameof(GroundSensor)}; jumping is disabled.", this);
            }
        }

        private void Update()
        {
            if (_input == null || IsPaused())
            {
                return;
            }

            if (IsClimbing)
            {
                return;
            }

            // Down + jump means "drop through the platform" (PlayerLadder), not a jump.
            if (_input.JumpPressed && !MovementLocked && _input.Climb > -0.5f)
            {
                _jumpBufferedUntil = Time.time + jumpBufferTime;
            }

            if (!MovementLocked && !FacingLocked)
            {
                UpdateFacing(_input.Move);
            }
        }

        private void FixedUpdate()
        {
            if (_input == null || IsPaused())
            {
                return;
            }

            if (IsClimbing)
            {
                // The ladder moves the body; a jump pressed on it must not fire after letting go.
                CancelJump();
                SetState(PlayerMovementState.Idle);
                IsRunning = false;
                _wasGrounded = false;
                return;
            }

            UpdateRunning();
            ApplyHorizontalMovement(_input.Move);
            ApplyJump();
            ApplyBetterGravity();
            UpdateState();
        }

        /// <summary>Forgets a buffered jump (the key was used for something else, e.g. a ladder).</summary>
        public void CancelJump()
        {
            _jumpBufferedUntil = float.NegativeInfinity;
        }

        private bool IsPaused()
        {
            // The manager is optional so the player prefab still works in an empty test scene.
            return Managers.GameManager.Exists && Managers.GameManager.Instance.State != GameState.Playing;
        }

        private static void ConfigureBody(Rigidbody2D body)
        {
            body.bodyType = RigidbodyType2D.Dynamic;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void EnsureFrictionlessCollider()
        {
            // Without this the player sticks to walls when pushing into them mid-air.
            Collider2D bodyCollider = GetComponent<Collider2D>();
            if (bodyCollider != null && bodyCollider.sharedMaterial == null)
            {
                bodyCollider.sharedMaterial = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };
            }
        }

        private void UpdateRunning()
        {
            // No running mid-swing or behind the raised shield (both slow him down).
            bool wants = _input.RunHeld && Mathf.Abs(_input.Move) > MoveDeadZone
                         && !MovementLocked && MoveSpeedMultiplier >= 1f;
            bool grounded = IsGrounded;
            IsRunning = wants && (grounded || IsRunning);

            // Running off the top of a slope must not throw him into the air.
            if (IsRunning && _wasGrounded && !grounded && Time.time - _lastJumpTime > jumpCooldown
                && _body.linearVelocity.y > 0f)
            {
                _body.linearVelocity = new Vector2(_body.linearVelocity.x, 0f);
            }

            _wasGrounded = grounded;
        }

        private void ApplyHorizontalMovement(float moveAxis)
        {
            Vector2 velocity = _body.linearVelocity;

            if (MovementLocked)
            {
                // Let knockback carry, but do not slide forever on the frictionless collider.
                velocity.x = Mathf.MoveTowards(velocity.x, 0f, deceleration * 0.2f * Time.fixedDeltaTime);
                _body.linearVelocity = velocity;
                return;
            }

            float target = moveAxis * moveSpeed * MoveSpeedMultiplier * (IsRunning ? runMultiplier : 1f);
            float rate = Mathf.Abs(target) > MoveDeadZone ? acceleration : deceleration;

            if (!IsGrounded)
            {
                rate *= airControl;
            }

            velocity.x = Mathf.MoveTowards(velocity.x, target, rate * Time.fixedDeltaTime);
            _body.linearVelocity = velocity;
        }

        private void ApplyJump()
        {
            bool wantsJump = Time.time <= _jumpBufferedUntil;
            if (!wantsJump || !CanJump())
            {
                return;
            }

            _jumpBufferedUntil = float.NegativeInfinity;
            _lastJumpTime = Time.time;
            _jumpCutApplied = false;
            groundSensor.ConsumeGrounded();

            Vector2 velocity = _body.linearVelocity;
            velocity.y = jumpForce;
            _body.linearVelocity = velocity;
        }

        private bool CanJump()
        {
            // No sensor means we can never know we are grounded: refuse rather than allow infinite jumps.
            if (groundSensor == null || MovementLocked)
            {
                return false;
            }

            if (Time.time - _lastJumpTime < jumpCooldown)
            {
                return false;
            }

            return groundSensor.IsGrounded || groundSensor.HasCoyoteTime;
        }

        private void ApplyBetterGravity()
        {
            Vector2 velocity = _body.linearVelocity;

            if (velocity.y > 0f && !_input.JumpHeld && !_jumpCutApplied && !IsGrounded && !MovementLocked)
            {
                // Released early: shorten the arc once instead of floating to the apex.
                velocity.y *= jumpCutMultiplier;
                _jumpCutApplied = true;
                _body.linearVelocity = velocity;
            }

            _body.gravityScale = velocity.y < 0f ? _baseGravityScale * fallGravityMultiplier : _baseGravityScale;

            if (velocity.y < -maxFallSpeed)
            {
                velocity.y = -maxFallSpeed;
                _body.linearVelocity = velocity;
            }
        }

        private void UpdateState()
        {
            Vector2 velocity = _body.linearVelocity;
            PlayerMovementState next;

            // Right after take-off the probe can still touch the floor, so rising speed wins.
            if (IsGrounded && velocity.y <= VerticalSpeedThreshold)
            {
                next = Mathf.Abs(velocity.x) > WalkSpeedThreshold ? PlayerMovementState.Walk : PlayerMovementState.Idle;
            }
            else
            {
                next = velocity.y > VerticalSpeedThreshold ? PlayerMovementState.Jump : PlayerMovementState.Fall;
            }

            SetState(next);
        }

        private void SetState(PlayerMovementState next)
        {
            if (next == State)
            {
                return;
            }

            PlayerMovementState previous = State;
            State = next;
            StateChanged?.Invoke(previous, next);
        }

        private void UpdateFacing(float moveAxis)
        {
            if (Mathf.Abs(moveAxis) < MoveDeadZone)
            {
                return;
            }

            int wanted = moveAxis > 0f ? 1 : -1;
            if (wanted == _facing)
            {
                return;
            }

            _facing = wanted;
            ApplyFacingToVisual();
        }

        private void ApplyFacingToVisual()
        {
            if (visualRoot == null)
            {
                return;
            }

            Vector3 scale = visualRoot.localScale;
            scale.x = Mathf.Abs(scale.x) * _facing;
            visualRoot.localScale = scale;
        }
    }
}
