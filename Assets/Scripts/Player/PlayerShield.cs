using DarkFantasy.CameraSystem;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// The player's shield. Carried on the back; while the block key is held it is raised in
    /// front of the body and stops bullets coming from the front. Blocking slows the player
    /// and cannot be combined with attacking.
    /// With pose frames set, the hero is drawn pulling the shield off his back, holding it and
    /// putting it back, and the shield sprite follows the hands frame by frame. The body frame
    /// is handed to <see cref="HeroRig"/> through <see cref="BodyOverride"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
    public class PlayerShield : MonoBehaviour, IBlocker
    {
        [SerializeField] private SpriteRenderer shield;

        [Header("Poses (local to the flipped visual, feet at 0)")]
        [SerializeField] private Vector2 raisedPosition = new Vector2(0.55f, 0.05f);
        [SerializeField] private int raisedSortingOrder = 11;
        [SerializeField] private Vector2 carriedPosition = new Vector2(-0.28f, 0.45f);
        [SerializeField] private float carriedAngle = 10f;
        [SerializeField, Min(0.1f)] private float carriedScale = 0.85f;
        [SerializeField] private int carriedSortingOrder = 9;
        [SerializeField, Min(0.01f)] private float raiseTime = 0.08f;

        [Header("Draw / hold / put-away frames (optional)")]
        [SerializeField] private Sprite[] poseFrames = new Sprite[0];
        [Tooltip("Per frame: shield bottom-centre x, y (units from the feet), angle, and 1 if it is in front of the body.")]
        [SerializeField] private Vector4[] shieldPoses = new Vector4[0];
        [SerializeField, Min(0.1f)] private float poseShieldScale = 1f;
        [SerializeField] private int[] drawSequence = new int[0];
        [SerializeField] private int holdFrame = -1;
        [SerializeField] private int[] putAwaySequence = new int[0];
        [SerializeField, Min(1f)] private float poseFps = 20f;
        [Tooltip("How much faster than poseFps the shield comes off the back.")]
        [SerializeField, Min(0.1f)] private float drawSpeed = 2.5f;
        [Tooltip("How much faster than poseFps it goes back on.")]
        [SerializeField, Min(0.1f)] private float putAwaySpeed = 1.8f;
        [Tooltip("Bullets are stopped from this step of the draw sequence on (when the shield is in front).")]
        [SerializeField, Min(0)] private int blocksFromDrawStep = 2;

        [Header("Walking with the shield up (optional)")]
        [Tooltip("Body frames of walking behind the raised shield, played while holding it and moving.")]
        [SerializeField] private Sprite[] walkFrames = new Sprite[0];
        [Tooltip("Per walk frame: shield bottom-centre x, y (units from the feet), angle, 1 = in front.")]
        [SerializeField] private Vector4[] walkShieldPoses = new Vector4[0];
        [Tooltip("Walk frames per second at full blocking speed.")]
        [SerializeField, Min(1f)] private float walkFps = 9f;
        [Tooltip("Horizontal speed (units/s) above which the walk frames play.")]
        [SerializeField, Min(0f)] private float walkThreshold = 0.15f;

        [Header("Jumping with the shield up (optional; 8 frames in JumpPhase order)")]
        [SerializeField] private Sprite[] jumpFrames = new Sprite[0];
        [Tooltip("Per jump frame: shield bottom-centre x, y (units from the feet), angle, 1 = in front.")]
        [SerializeField] private Vector4[] jumpShieldPoses = new Vector4[0];

        [Header("Blocking")]
        [SerializeField, Range(0f, 1f)] private float moveMultiplier = 0.4f;
        [SerializeField, Min(0f)] private float blockPush = 2f;
        [SerializeField, Min(0f)] private float blockShake = 0.06f;

        private PlayerController _controller;
        private PlayerCombat _combat;
        private PlayerRoll _roll;
        private PlayerRifle _rifle;
        private IPlayerInput _input;
        private Rigidbody2D _body;
        private CameraFollow2D _cameraFollow;

        private float _raise; // 0 carried .. 1 raised
        private float _kick;  // pushed back after stopping a bullet

        private enum Pose { Carried, Drawing, Holding, PuttingAway }
        private Pose _pose = Pose.Carried;
        private float _poseClock;
        private int _poseFrame = -1;
        private int _walkFrame = -1;    // index into walkFrames while walking with the shield up
        private float _walkClock;
        private readonly JumpPhase _jump = new JumpPhase();
        private int _jumpFrame = -1;    // index into jumpFrames while jumping with the shield up

        private bool UsesFrames => poseFrames != null && poseFrames.Length > 0 && holdFrame >= 0 && holdFrame < poseFrames.Length;

        /// <summary>Body frame to show while drawing, holding or putting away the shield; null otherwise.</summary>
        public Sprite BodyOverride => !UsesFrames ? null
            : _jumpFrame >= 0 ? jumpFrames[_jumpFrame]
            : _walkFrame >= 0 ? walkFrames[_walkFrame]
            : _poseFrame >= 0 && _poseFrame < poseFrames.Length ? poseFrames[_poseFrame] : null;

        private bool HasJump => jumpFrames != null && jumpFrames.Length == JumpPhase.FrameCount
                                && jumpShieldPoses != null && jumpShieldPoses.Length == jumpFrames.Length;

        private bool HasWalk => walkFrames != null && walkFrames.Length > 0 && walkShieldPoses != null && walkShieldPoses.Length == walkFrames.Length;

        public bool IsBlocking { get; private set; }

        /// <summary>The shield sprite; <see cref="HeroRig"/> moves it with the back in the attack frames.</summary>
        public SpriteRenderer Renderer => shield;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            _roll = GetComponent<PlayerRoll>();
            _input = GetComponent<IPlayerInput>();
            _rifle = GetComponent<PlayerRifle>();
            _body = GetComponent<Rigidbody2D>();
        }

        private void Start()
        {
            if (UnityEngine.Camera.main != null)
            {
                _cameraFollow = UnityEngine.Camera.main.GetComponent<CameraFollow2D>();
            }

            ApplyPose();
        }

        private void OnDisable()
        {
            SetBlocking(false);
        }

        private void Update()
        {
            bool wantsBlock = _input != null && _input.BlockHeld && GameManager.IsGameplayActive
                             && (_controller == null || !_controller.IsClimbing);
            bool canBlock = !_combat.IsDead && !_combat.IsHurt && !_combat.IsAttacking && (_roll == null || !_roll.IsRolling)
                            && (_rifle == null || !_rifle.IsOut);
            SetBlocking(wantsBlock && canBlock);
            _kick = Mathf.MoveTowards(_kick, 0f, Time.deltaTime * 1.5f);

            if (UsesFrames)
            {
                UpdateFramePose(wantsBlock && canBlock, canBlock);
                return;
            }

            float target = IsBlocking ? 1f : 0f;
            _raise = Mathf.MoveTowards(_raise, target, Time.deltaTime / raiseTime);
            ApplyPose();
        }

        public bool TryBlock(Vector2 hitPoint, Vector2 direction)
        {
            // Only bullets flying at the shield's face: those moving against the way we face.
            if (!IsBlocking || direction.x * _controller.Facing >= 0f || !ShieldInFront())
            {
                return false;
            }

            _kick = 0.15f;
            if (_body != null && blockPush > 0f)
            {
                Vector2 velocity = _body.linearVelocity;
                velocity.x += Mathf.Sign(direction.x) * blockPush;
                _body.linearVelocity = velocity;
            }

            if (_cameraFollow != null && blockShake > 0f)
            {
                _cameraFollow.Shake(blockShake, 0.08f);
            }

            return true;
        }

        private bool ShieldInFront()
        {
            if (!UsesFrames)
            {
                return true;
            }

            return _pose == Pose.Holding
                   || (_pose == Pose.Drawing && Mathf.FloorToInt(_poseClock * poseFps) >= blocksFromDrawStep);
        }

        private void UpdateFramePose(bool block, bool canBlock)
        {
            if (!canBlock && !block && (_combat.IsDead || _combat.IsHurt || _combat.IsAttacking || (_roll != null && _roll.IsRolling)))
            {
                // Interrupted: straight back to carrying, no animation.
                _pose = Pose.Carried;
            }

            switch (_pose)
            {
                case Pose.Carried:
                    if (block) { _pose = Pose.Drawing; _poseClock = 0f; }
                    break;
                case Pose.Drawing:
                    if (!block) { _pose = Pose.PuttingAway; _poseClock = 0f; }
                    else if (_poseClock * poseFps >= drawSequence.Length) _pose = Pose.Holding;
                    break;
                case Pose.Holding:
                    if (!block) { _pose = Pose.PuttingAway; _poseClock = 0f; }
                    break;
                case Pose.PuttingAway:
                    if (block) { _pose = Pose.Drawing; _poseClock = 0f; }
                    else if (_poseClock * poseFps >= putAwaySequence.Length) _pose = Pose.Carried;
                    break;
            }

            _poseClock += Time.deltaTime * (_pose == Pose.PuttingAway ? putAwaySpeed : drawSpeed);
            int step = Mathf.FloorToInt(_poseClock * poseFps);
            _poseFrame = _pose switch
            {
                Pose.Drawing => drawSequence.Length > 0 ? drawSequence[Mathf.Min(step, drawSequence.Length - 1)] : holdFrame,
                Pose.Holding => holdFrame,
                Pose.PuttingAway => putAwaySequence.Length > 0 ? putAwaySequence[Mathf.Min(step, putAwaySequence.Length - 1)] : -1,
                _ => -1
            };

            // Holding the shield up in the air or landing: the jump-behind-the-shield frames.
            int jumpPhase = HasJump ? _jump.Update(_controller, Time.deltaTime) : -1;
            _jumpFrame = _pose == Pose.Holding ? jumpPhase : -1;

            // Holding the shield up and moving along the ground: the walk-behind-the-shield frames.
            _walkFrame = -1;
            if (_jumpFrame < 0 && _pose == Pose.Holding && HasWalk && _controller != null && _controller.IsGrounded
                && Mathf.Abs(_controller.Velocity.x) > walkThreshold)
            {
                float full = Mathf.Max(0.01f, _controller.MoveSpeed * moveMultiplier);
                _walkClock += Time.deltaTime * walkFps * Mathf.Clamp(Mathf.Abs(_controller.Velocity.x) / full, 0.5f, 1.3f);
                _walkFrame = Mathf.FloorToInt(_walkClock) % walkFrames.Length;
            }
            else
            {
                _walkClock = 0f;
            }

            if (shield == null)
            {
                return;
            }

            Transform tr = shield.transform;
            if (_jumpFrame >= 0 || _walkFrame >= 0)
            {
                Vector4 pose = _jumpFrame >= 0 ? jumpShieldPoses[_jumpFrame] : walkShieldPoses[_walkFrame];
                tr.localPosition = new Vector3(pose.x - _kick, pose.y, 0f);
                tr.localRotation = Quaternion.Euler(0f, 0f, pose.z);
                tr.localScale = new Vector3(poseShieldScale, poseShieldScale, 1f);
                shield.sortingOrder = raisedSortingOrder;
            }
            else if (_poseFrame >= 0 && _poseFrame < shieldPoses.Length)
            {
                Vector4 pose = shieldPoses[_poseFrame];
                tr.localPosition = new Vector3(pose.x - _kick, pose.y, 0f);
                tr.localRotation = Quaternion.Euler(0f, 0f, pose.z);
                tr.localScale = new Vector3(poseShieldScale, poseShieldScale, 1f);
                shield.sortingOrder = pose.w > 0.5f ? raisedSortingOrder : carriedSortingOrder;
            }
            else
            {
                tr.localPosition = carriedPosition;
                tr.localRotation = Quaternion.Euler(0f, 0f, carriedAngle);
                tr.localScale = new Vector3(carriedScale, carriedScale, 1f);
                shield.sortingOrder = carriedSortingOrder;
            }

            shield.enabled = _roll == null || !_roll.IsRolling;
        }

        private void SetBlocking(bool blocking)
        {
            if (blocking == IsBlocking)
            {
                return;
            }

            IsBlocking = blocking;
            if (_controller != null && !_combat.IsAttacking)
            {
                _controller.MoveSpeedMultiplier = blocking ? moveMultiplier : 1f;
            }
        }

        private void ApplyPose()
        {
            if (shield == null)
            {
                return;
            }

            float t = Mathf.SmoothStep(0f, 1f, _raise);
            Transform tr = shield.transform;
            Vector2 position = Vector2.Lerp(carriedPosition, raisedPosition, t);
            position.x -= _kick;
            tr.localPosition = position;
            tr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(carriedAngle, 0f, t));
            float scale = Mathf.Lerp(carriedScale, 1f, t);
            tr.localScale = new Vector3(scale, scale, 1f);
            shield.sortingOrder = t > 0.5f ? raisedSortingOrder : carriedSortingOrder;
            // The roll frames have no shield on them; hide it rather than leave it hanging in the air.
            shield.enabled = _roll == null || !_roll.IsRolling;
        }
    }
}
