using System.Collections.Generic;
using DarkFantasy.Core;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Reusable "am I standing on something" probe. An overlap box just under the owner's
    /// feet, so it works for the player, enemies or anything else that walks.
    /// Runs before the default execution order so movement scripts read a fresh result.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GroundSensor : MonoBehaviour
    {
        [SerializeField] private Vector2 offset = new Vector2(0f, -0.9f);
        [SerializeField] private Vector2 size = new Vector2(0.5f, 0.12f);
        [SerializeField] private LayerMask groundLayers;
        [SerializeField, Min(0f)] private float coyoteTime = 0.1f;

        private readonly List<Collider2D> _hits = new List<Collider2D>(4);
        private ContactFilter2D _filter;
        private Rigidbody2D _ownBody;
        private float _lastGroundedTime = float.NegativeInfinity;

        /// <summary>True while the probe actually overlaps ground this frame.</summary>
        public bool IsGrounded { get; private set; }

        /// <summary>True for a short grace window after leaving the ground, for forgiving jumps.</summary>
        public bool HasCoyoteTime => Time.time - _lastGroundedTime <= coyoteTime;

        private void Awake()
        {
            _ownBody = GetComponentInParent<Rigidbody2D>();

            if (groundLayers.value == 0)
            {
                groundLayers = GameLayers.Ground;
            }

            if (groundLayers.value == 0)
            {
                // The "Ground" layer is not defined in Project Settings > Tags and Layers.
                // Fall back to everything so the game stays playable; our own colliders are skipped below.
                groundLayers = Physics2D.DefaultRaycastLayers;
                Debug.LogWarning(
                    $"{nameof(GroundSensor)} on '{name}': layer '{GameLayers.GroundName}' does not exist, probing all layers. " +
                    "Run 'Dark Fantasy > Player > Configure Layers' to fix.", this);
            }

            _filter = new ContactFilter2D { useTriggers = false };
            _filter.SetLayerMask(groundLayers);
        }

        private void FixedUpdate()
        {
            Vector2 center = (Vector2)transform.position + offset;
            Physics2D.OverlapBox(center, size, 0f, _filter, _hits);

            IsGrounded = false;
            foreach (Collider2D hit in _hits)
            {
                if (_ownBody != null && hit.attachedRigidbody == _ownBody)
                {
                    continue;
                }

                IsGrounded = true;
                break;
            }

            if (IsGrounded)
            {
                _lastGroundedTime = Time.time;
            }
        }

        /// <summary>Clears the coyote window, e.g. right after a jump is consumed.</summary>
        public void ConsumeGrounded()
        {
            _lastGroundedTime = float.NegativeInfinity;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = IsGrounded ? Color.green : Color.red;
            Gizmos.DrawWireCube((Vector2)transform.position + offset, size);
        }
    }
}
