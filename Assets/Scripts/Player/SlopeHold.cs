using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Keeps the hero standing still on stairs and slopes. The hero's collider has no friction (so
    /// he walks up steep stairs freely); without this he would slide down them when standing still.
    /// While he is on the ground, on a slope, and not moving, gravity is paused for him.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(Rigidbody2D))]
    public class SlopeHold : MonoBehaviour
    {
        [Tooltip("Ground steeper than this (degrees) counts as a slope.")]
        [SerializeField, Range(1f, 60f)] private float minAngle = 4f;

        private PlayerController _controller;
        private Rigidbody2D _body;
        private IPlayerInput _input;
        private Collider2D _collider;
        private float _normalGravity;
        private bool _holding;
        private int _groundMask;

        public bool Holding => _holding;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _body = GetComponent<Rigidbody2D>();
            _input = GetComponent<IPlayerInput>();
            foreach (Collider2D c in GetComponents<Collider2D>())
            {
                if (!c.isTrigger) { _collider = c; break; }
            }

            _normalGravity = _body.gravityScale;

            int ground = LayerMask.NameToLayer(GameLayers.GroundName);
            _groundMask = ground >= 0 ? 1 << ground : Physics2D.DefaultRaycastLayers;
        }

        private void OnDisable() => Release();

        private void FixedUpdate()
        {
            bool active = !GameManager.Exists || GameManager.Instance.State == GameState.Playing;
            bool still = active && _input != null && _collider != null
                         && _controller.IsGrounded && !_controller.IsClimbing && !_controller.MovementLocked
                         && Mathf.Abs(_input.Move) < 0.1f && !_input.JumpPressed
                         && _body.linearVelocity.y < 0.5f && OnSlope();
            if (still)
            {
                _holding = true;
                _body.gravityScale = 0f;
                _body.linearVelocity = Vector2.zero;
            }
            else
            {
                Release();
            }
        }

        private bool OnSlope()
        {
            Bounds b = _collider.bounds;
            Vector2 from = new Vector2(b.center.x, b.min.y + 0.3f);
            RaycastHit2D hit = Physics2D.Raycast(from, Vector2.down, 0.7f, _groundMask);
            return hit.collider != null && Vector2.Angle(hit.normal, Vector2.up) >= minAngle;
        }

        private void Release()
        {
            if (!_holding) return;
            _holding = false;
            // A ladder may have taken over gravity meanwhile; it sets its own.
            if (!_controller.IsClimbing && _normalGravity > 0f) _body.gravityScale = _normalGravity;
        }
    }
}
