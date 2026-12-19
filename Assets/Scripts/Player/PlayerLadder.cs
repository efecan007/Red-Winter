using System.Collections.Generic;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Ladders and one-way platforms. Up (W / ↑) at the foot of a ladder, or down (S / ↓) on top
    /// of one, grabs it; up/down climbs and the player steps off at either end. Space jumps off.
    /// Down + jump on a one-way platform (a collider with a PlatformEffector2D) drops through it.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Rigidbody2D))]
    public class PlayerLadder : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float climbSpeed = 4.5f;
        [SerializeField, Min(0f)] private float jumpOffSpeed = 7f;
        [Tooltip("How long a platform is ignored after dropping through it.")]
        [SerializeField, Min(0.05f)] private float dropThroughTime = 0.4f;

        private PlayerController _controller;
        private Rigidbody2D _body;
        private IPlayerInput _input;
        private PlayerRoll _roll;
        private PlayerCombat _combat;
        private Collider2D[] _bodyColliders;
        private readonly List<Collider2D> _platforms = new List<Collider2D>();
        private readonly List<Collider2D> _dropping = new List<Collider2D>();
        private float _dropEndsAt;
        private Ladder _ladder;
        private float _gravityScale;

        public bool IsClimbing => _ladder != null;

        private float Feet
        {
            get
            {
                float min = float.PositiveInfinity;
                foreach (Collider2D c in _bodyColliders)
                {
                    min = Mathf.Min(min, c.bounds.min.y);
                }

                return float.IsInfinity(min) ? transform.position.y : min;
            }
        }

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _body = GetComponent<Rigidbody2D>();
            _input = GetComponent<IPlayerInput>();
            _roll = GetComponent<PlayerRoll>();
            _combat = GetComponent<PlayerCombat>();

            var solid = new List<Collider2D>();
            foreach (Collider2D c in GetComponents<Collider2D>())
            {
                if (!c.isTrigger)
                {
                    solid.Add(c);
                }
            }

            _bodyColliders = solid.ToArray();
        }

        private void Start()
        {
            foreach (PlatformEffector2D effector in FindObjectsByType<PlatformEffector2D>(FindObjectsSortMode.None))
            {
                foreach (Collider2D c in effector.GetComponents<Collider2D>())
                {
                    if (c.usedByEffector)
                    {
                        _platforms.Add(c);
                    }
                }
            }
        }

        private void OnDisable()
        {
            if (IsClimbing)
            {
                Release();
            }

            EndDrop();
        }

        private void Update()
        {
            if (_dropping.Count > 0 && Time.time >= _dropEndsAt)
            {
                EndDrop();
            }

            if (_input == null || !GameManager.IsGameplayActive)
            {
                return;
            }

            if (IsClimbing)
            {
                // Hit or knocked back: fall off.
                if (_controller.MovementLocked)
                {
                    Release();
                    return;
                }

                // Space jumps off (W is also "jump", but on a ladder it means climb).
                if (_input.JumpPressed && Mathf.Abs(_input.Climb) < 0.5f)
                {
                    Release();
                    _body.linearVelocity = new Vector2(_input.Move * 4f, jumpOffSpeed);
                }

                return;
            }

            bool busy = _controller.MovementLocked || (_roll != null && _roll.IsRolling) || (_combat != null && _combat.IsAttacking);
            if (busy)
            {
                return;
            }

            if (_input.Climb > 0.5f)
            {
                Ladder ladder = FindLadder(true);
                if (ladder != null)
                {
                    Grab(ladder);
                }
            }
            else if (_input.Climb < -0.5f)
            {
                Ladder ladder = FindLadder(false);
                if (ladder != null)
                {
                    Grab(ladder);
                }
                else if (_input.JumpPressed && _controller.IsGrounded)
                {
                    DropThrough();
                }
            }
        }

        private void FixedUpdate()
        {
            if (!IsClimbing)
            {
                return;
            }

            if (!GameManager.IsGameplayActive)
            {
                _body.linearVelocity = Vector2.zero;
                return;
            }

            float climb = Mathf.Abs(_input.Climb) > 0.1f ? Mathf.Sign(_input.Climb) : 0f;
            Vector2 position = _body.position;
            position.x = Mathf.MoveTowards(position.x, _ladder.X, 8f * Time.fixedDeltaTime);
            _body.position = position;
            _body.gravityScale = 0f;
            _body.linearVelocity = new Vector2(0f, climb * climbSpeed);

            float feet = Feet;
            if (climb > 0f && feet >= _ladder.TopY)
            {
                // Step onto the platform at the top.
                _body.position += new Vector2(0f, _ladder.TopY + 0.03f - feet);
                Release();
            }
            else if (climb < 0f && feet <= _ladder.BottomY)
            {
                _body.position += new Vector2(0f, _ladder.BottomY + 0.03f - feet);
                Release();
            }
        }

        private Ladder FindLadder(bool up)
        {
            float feet = Feet;
            float x = _body.position.x;
            foreach (Ladder ladder in Ladder.Active)
            {
                if (Mathf.Abs(x - ladder.X) > ladder.GrabRange)
                {
                    continue;
                }

                bool fits = up
                    ? feet >= ladder.BottomY - 0.3f && feet < ladder.TopY - 0.2f
                    : feet > ladder.BottomY + 0.2f && feet <= ladder.TopY + 0.3f;
                if (fits)
                {
                    return ladder;
                }
            }

            return null;
        }

        private void Grab(Ladder ladder)
        {
            _ladder = ladder;
            _gravityScale = _body.gravityScale;
            _controller.IsClimbing = true;
            _controller.CancelJump();
            _body.linearVelocity = Vector2.zero;
            _body.gravityScale = 0f;
            // Pass through the platforms the ladder goes through.
            SetIgnored(_platforms, true);
        }

        private void Release()
        {
            _ladder = null;
            _controller.IsClimbing = false;
            _controller.CancelJump();
            _body.gravityScale = _gravityScale > 0f ? _gravityScale : _body.gravityScale;
            _body.linearVelocity = new Vector2(_body.linearVelocity.x, 0f);
            SetIgnored(_platforms, false);
        }

        private void DropThrough()
        {
            float feet = Feet;
            float x = _body.position.x;
            foreach (Collider2D platform in _platforms)
            {
                Bounds b = platform.bounds;
                if (platform.GetComponent<NoDropThrough>() != null)
                {
                    continue;
                }

                if (x >= b.min.x && x <= b.max.x && Mathf.Abs(b.max.y - feet) < 0.25f)
                {
                    _dropping.Add(platform);
                }
            }

            if (_dropping.Count == 0)
            {
                return;
            }

            _controller.CancelJump();
            SetIgnored(_dropping, true);
            _dropEndsAt = Time.time + dropThroughTime;
            _body.linearVelocity = new Vector2(_body.linearVelocity.x, -2f);
        }

        private void EndDrop()
        {
            // Keep ignoring platforms the ladder still needs passing through.
            if (!IsClimbing)
            {
                SetIgnored(_dropping, false);
            }

            _dropping.Clear();
        }

        private void SetIgnored(List<Collider2D> platforms, bool ignore)
        {
            foreach (Collider2D platform in platforms)
            {
                if (platform == null)
                {
                    continue;
                }

                foreach (Collider2D own in _bodyColliders)
                {
                    Physics2D.IgnoreCollision(own, platform, ignore);
                }
            }
        }
    }
}
