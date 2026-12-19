using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Translates <see cref="PlayerController"/> state into Animator parameters. Lives on the
    /// sprite child so movement code never references animation and the art can be swapped
    /// (placeholder frames now, final artwork later) without touching gameplay.
    ///
    /// Animator parameters it drives (missing ones are skipped silently):
    ///   State (int)                 PlayerMovementState as int: 0 Idle, 1 Walk, 2 Jump, 3 Fall
    ///   Speed (float)               absolute horizontal speed
    ///   VerticalSpeed (float)       signed vertical speed
    ///   Grounded (bool)
    ///   WalkSpeedMultiplier (float) walk cycle playback speed, scaled with run speed
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class PlayerAnimator : MonoBehaviour
    {
        private static readonly int StateHash = Animator.StringToHash("State");
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int WalkSpeedMultiplierHash = Animator.StringToHash("WalkSpeedMultiplier");

        [SerializeField] private PlayerController controller;

        [Tooltip("Walk cycle playback speed at a crawl and at full run speed.")]
        [SerializeField] private Vector2 walkPlaybackRange = new Vector2(0.6f, 1.2f);

        [Header("Landing squash (procedural, works with any art)")]
        [SerializeField] private bool squashOnLanding = true;
        [SerializeField, Range(0f, 0.5f)] private float squashAmount = 0.12f;
        [SerializeField, Min(0.01f)] private float squashRecoverSpeed = 10f;

        private Animator _animator;
        private bool _hasState, _hasSpeed, _hasVerticalSpeed, _hasGrounded, _hasWalkMultiplier;
        private float _squash;
        private Vector3 _baseScale;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _baseScale = transform.localScale;

            if (controller == null)
            {
                controller = GetComponentInParent<PlayerController>();
            }

            if (controller == null)
            {
                Debug.LogError($"{nameof(PlayerAnimator)} on '{name}' found no {nameof(PlayerController)} in its parents.", this);
                enabled = false;
                return;
            }

            CacheParameters();
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.StateChanged += HandleStateChanged;
            }
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.StateChanged -= HandleStateChanged;
            }
        }

        private void CacheParameters()
        {
            _hasState = _hasSpeed = _hasVerticalSpeed = _hasGrounded = _hasWalkMultiplier = false;

            if (_animator == null || _animator.runtimeAnimatorController == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                if (parameter.nameHash == StateHash) _hasState = true;
                else if (parameter.nameHash == SpeedHash) _hasSpeed = true;
                else if (parameter.nameHash == VerticalSpeedHash) _hasVerticalSpeed = true;
                else if (parameter.nameHash == GroundedHash) _hasGrounded = true;
                else if (parameter.nameHash == WalkSpeedMultiplierHash) _hasWalkMultiplier = true;
            }
        }

        private void LateUpdate()
        {
            Vector2 velocity = controller.Velocity;
            float speed = Mathf.Abs(velocity.x);

            if (_hasState) _animator.SetInteger(StateHash, (int)controller.State);
            if (_hasSpeed) _animator.SetFloat(SpeedHash, speed);
            if (_hasVerticalSpeed) _animator.SetFloat(VerticalSpeedHash, velocity.y);
            if (_hasGrounded) _animator.SetBool(GroundedHash, controller.IsGrounded);

            if (_hasWalkMultiplier)
            {
                float t = controller.MoveSpeed > 0f ? speed / controller.MoveSpeed : 0f;
                _animator.SetFloat(WalkSpeedMultiplierHash, Mathf.Lerp(walkPlaybackRange.x, walkPlaybackRange.y, t));
            }

            ApplySquash();
        }

        private void HandleStateChanged(PlayerMovementState previous, PlayerMovementState current)
        {
            bool landed = previous == PlayerMovementState.Fall
                          && (current == PlayerMovementState.Idle || current == PlayerMovementState.Walk);

            if (landed && squashOnLanding)
            {
                _squash = squashAmount;
            }
        }

        private void ApplySquash()
        {
            _squash = Mathf.MoveTowards(_squash, 0f, squashRecoverSpeed * squashAmount * Time.deltaTime);

            // Preserve the facing sign the controller writes into scale.x.
            float sign = Mathf.Sign(transform.localScale.x);
            transform.localScale = new Vector3(
                sign * Mathf.Abs(_baseScale.x) * (1f + _squash),
                _baseScale.y * (1f - _squash),
                _baseScale.z);
        }
    }
}
