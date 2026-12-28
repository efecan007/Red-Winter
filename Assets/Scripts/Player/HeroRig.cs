using DarkFantasy.Combat;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Animates a single-picture hero in code: walk bob and lean, jump lean, a sword in the
    /// front fist that swings with each combo hit (plus the slash effects from the original
    /// warrior sheets), a spin for the dodge roll, a recoil when hurt and a fall on death.
    /// Sits on the player's Visual, which the controller flips by scale; it only writes the
    /// Visual's position and rotation, so the landing squash (scale) still works.
    /// </summary>
    public class HeroRig : MonoBehaviour
    {
        [SerializeField] private PlayerController controller;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private PlayerRoll roll;
        [SerializeField] private PlayerShield shield;
        [SerializeField] private PlayerRifle rifle;

        [Header("Sword")]
        [SerializeField] private Transform swordPivot;
        [Tooltip("Sword rotation at rest; the art itself points slightly down-forward.")]
        [SerializeField] private float swordRestAngle = -12f;
        [Tooltip("Per combo hit: wind-up angle and follow-through angle of the sword.")]
        [SerializeField] private Vector2[] swingAngles = { new Vector2(140f, -40f), new Vector2(190f, 10f), new Vector2(115f, -60f) };

        [Header("Slash effects (one strip per combo hit, played at the warrior's 14 fps)")]
        [SerializeField] private SpriteRenderer effect;
        [SerializeField] private Sprite[] attack1Effect = new Sprite[0];
        [SerializeField] private Sprite[] attack2Effect = new Sprite[0];
        [SerializeField] private Sprite[] attack3Effect = new Sprite[0];
        [SerializeField, Min(1f)] private float effectFps = 14f;

        [Header("Frames (optional; without them the single picture is moved in code)")]
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private Sprite idleSprite;
        [SerializeField] private Sprite[] walkFrames = new Sprite[0];
        [Tooltip("Where the sword fist is in each walk frame, from the feet, in units.")]
        [SerializeField] private Vector2[] walkFists = new Vector2[0];
        [SerializeField] private Vector2 idleFist = new Vector2(0.88f, 1.4f);
        [SerializeField, Min(1f)] private float walkFps = 10f;
        [SerializeField] private Sprite[] rollFrames = new Sprite[0];

        [Header("Jump frames (optional; 8 frames in JumpPhase order)")]
        [SerializeField] private Sprite[] jumpFrames = new Sprite[0];
        [Tooltip("Per jump frame: sword fist x, y (units from the feet) and sword rotation.")]
        [SerializeField] private Vector3[] jumpSwordPoses = new Vector3[0];
        [Tooltip("Per jump frame: the carried shield's bottom-centre x, y (units from the feet) and angle, following the back.")]
        [SerializeField] private Vector3[] jumpShieldPoses = new Vector3[0];

        [Header("Attack frames (optional; without them the sword is swung in code)")]
        [SerializeField] private Sprite[] attackFrames = new Sprite[0];
        [Tooltip("Per attack frame: sword grip x, y (units from the feet), sword rotation, and 1 if the sword is in front of the body.")]
        [SerializeField] private Vector4[] attackSwordPoses = new Vector4[0];
        [Tooltip("Per attack frame: the carried shield's bottom-centre x, y (units from the feet) and angle.")]
        [SerializeField] private Vector3[] attackShieldPoses = new Vector3[0];
        [Tooltip("One entry per combo hit: frames before, during and after the hit window.")]
        [SerializeField] private AttackSequence[] attackSequences = new AttackSequence[0];
        [Tooltip("With attack frames, per combo hit: where the slash effect goes so it follows the sword tip: x, y (units from the feet), angle, scale.")]
        [SerializeField] private Vector4[] attackEffectPlacements = new Vector4[0];
        [SerializeField] private int swordFrontOrder = 11;
        [SerializeField] private int swordBehindOrder = 9;

        [System.Serializable]
        public struct AttackSequence
        {
            public int[] windUp;
            public int[] strike;
            public int[] recover;
        }

        [Header("Body")]
        [Tooltip("Height of the hero picture in units; the roll spins around its middle.")]
        [SerializeField, Min(0.1f)] private float bodyHeight = 2.9f;
        [SerializeField] private float walkBob = 0.07f;
        [SerializeField] private float walkLean = 5f;
        [Tooltip("Running: the walk frames step this many times faster.")]
        [SerializeField, Min(1f)] private float runStepRate = 1.6f;
        [Tooltip("Running: extra forward lean (degrees).")]
        [SerializeField] private float runLean = 7f;
        [SerializeField] private float stepsPerSecond = 4.5f;
        [Tooltip("Climbing speed (units/s) at which the walk frames step at full rate on a ladder.")]
        [SerializeField, Min(0.1f)] private float climbFrameSpeed = 4f;
        [SerializeField, Range(0f, 0.5f)] private float landingSquash = 0.12f;
        [SerializeField, Min(0.01f)] private float squashRecoverSpeed = 10f;

        private Vector3 _basePosition;
        private float _phase;
        private float _deadSince = -1f;
        private float _squash;
        private float _walkClock;
        private SpriteRenderer _swordRenderer;
        private Vector3 _baseScale;
        private SpriteRenderer _shieldRenderer;
        private int _attackFrame = -1;   // index into attackFrames while one is shown
        // On: the attack frames are drawn with the sword and its slash in them, so the separate
        // sword, the slash effect and what hangs on the back are hidden while they show.
        private bool _framesCarrySword;

        private bool _keepEffects;
        // Drawn moves added after the usual swings (AppendAttackFrames): attack frames from this
        // index on carry their own sword; moves from _drawnMoveFrom on use _drawnEffects.
        private int _drawnSwordFrom = -1;
        private int _drawnMoveFrom = -1;
        private Sprite[][] _drawnEffects = new Sprite[0][];

        private readonly JumpPhase _jump = new JumpPhase();
        private int _jumpPhaseFrame = -1;  // what the jump sheet would show now
        private int _jumpFrame = -1;       // the jump frame actually on the body this frame

        // Dancing (the dance room): these frames loop and nothing else is drawn.
        private Sprite[] _danceFrames;
        private int[] _danceSequence;
        private float[] _danceDurations;
        private int _danceStep;
        private float _danceClock;

        /// <summary>Loops <paramref name="frames"/> in the order of <paramref name="sequence"/>, each step
        /// shown for its duration (s), until <see cref="StopDance"/>. Sword, shield and rifle are hidden.</summary>
        public void StartDance(Sprite[] frames, int[] sequence, float[] durations)
        {
            if (frames == null || frames.Length == 0 || sequence == null || sequence.Length == 0
                || durations == null || durations.Length != sequence.Length)
            {
                return;
            }

            _danceFrames = frames;
            _danceSequence = sequence;
            _danceDurations = durations;
            _danceStep = 0;
            _danceClock = 0f;
        }

        public void StopDance()
        {
            _danceFrames = null;
        }

        public bool IsDancing => _danceFrames != null;

        private void UpdateDance()
        {
            _danceClock += Time.deltaTime;
            for (int guard = 0; guard < _danceSequence.Length && _danceClock >= Mathf.Max(0.01f, _danceDurations[_danceStep]); guard++)
            {
                _danceClock -= Mathf.Max(0.01f, _danceDurations[_danceStep]);
                _danceStep = (_danceStep + 1) % _danceSequence.Length;
            }

            int frame = Mathf.Clamp(_danceSequence[_danceStep], 0, _danceFrames.Length - 1);
            if (body != null) body.sprite = _danceFrames[frame];
            transform.localPosition = _basePosition;
            transform.localRotation = Quaternion.identity;
            _squash = 0f;
            float sign = Mathf.Sign(transform.localScale.x);
            transform.localScale = new Vector3(sign * Mathf.Abs(_baseScale.x), _baseScale.y, _baseScale.z);
            if (_swordRenderer != null) _swordRenderer.enabled = false;
            if (effect != null) effect.enabled = false;
            // The rifle on the back follows the shield's visibility.
            if (_shieldRenderer != null) _shieldRenderer.enabled = false;
        }

        private bool HasJump => jumpFrames != null && jumpFrames.Length == JumpPhase.FrameCount
                                && jumpSwordPoses != null && jumpSwordPoses.Length == jumpFrames.Length;

        /// <summary>Swaps in other attack frames (one sequence per move). With
        /// <paramref name="framesCarrySword"/> the frames bring their own sword. Optional cyan slash
        /// strips per move (move 1, move 2) are placed with <paramref name="effectPlacements"/>
        /// (x, y from the feet, angle, scale); without them no slash effect plays.</summary>
        public void UseAttackFrames(Sprite[] frames, AttackSequence[] sequences, bool framesCarrySword,
                                    Sprite[] move1Effect = null, Sprite[] move2Effect = null, Vector4[] effectPlacements = null)
        {
            attackFrames = frames ?? new Sprite[0];
            attackSequences = sequences ?? new AttackSequence[0];
            attackSwordPoses = new Vector4[0];
            attackShieldPoses = new Vector3[0];
            _framesCarrySword = framesCarrySword;
            _keepEffects = effectPlacements != null && effectPlacements.Length > 0;
            attackEffectPlacements = _keepEffects ? effectPlacements : new Vector4[0];
            if (_keepEffects)
            {
                attack1Effect = move1Effect ?? new Sprite[0];
                attack2Effect = move2Effect ?? new Sprite[0];
            }
        }

        /// <summary>Adds drawn moves after the usual swings: moves from <paramref name="firstMove"/> on
        /// play these frames (which carry their own sword) with their own cyan slash strip each,
        /// placed by <paramref name="effectPlacements"/> (x, y from the feet, angle, scale).</summary>
        public void AppendAttackFrames(int firstMove, Sprite[] frames, AttackSequence[] sequences,
                                       Sprite[][] effects, Vector4[] effectPlacements)
        {
            if (frames == null || frames.Length == 0 || sequences == null || sequences.Length == 0) return;

            int frameOffset = attackFrames != null ? attackFrames.Length : 0;
            var allFrames = new Sprite[frameOffset + frames.Length];
            if (frameOffset > 0) System.Array.Copy(attackFrames, allFrames, frameOffset);
            System.Array.Copy(frames, 0, allFrames, frameOffset, frames.Length);
            attackFrames = allFrames;

            // Usual swings without drawn frames keep an empty sequence (the sword swings in code).
            var allSequences = new AttackSequence[firstMove + sequences.Length];
            for (int i = 0; i < firstMove && attackSequences != null && i < attackSequences.Length; i++) allSequences[i] = attackSequences[i];
            for (int i = 0; i < sequences.Length; i++)
            {
                allSequences[firstMove + i] = new AttackSequence
                {
                    windUp = Offset(sequences[i].windUp, frameOffset),
                    strike = Offset(sequences[i].strike, frameOffset),
                    recover = Offset(sequences[i].recover, frameOffset),
                };
            }

            attackSequences = allSequences;

            var placements = new Vector4[firstMove + sequences.Length];
            for (int i = 0; i < placements.Length; i++) placements[i] = new Vector4(0f, 0f, 0f, 1f);
            for (int i = 0; i < firstMove && attackEffectPlacements != null && i < attackEffectPlacements.Length; i++) placements[i] = attackEffectPlacements[i];
            for (int i = 0; effectPlacements != null && i < effectPlacements.Length && i < sequences.Length; i++) placements[firstMove + i] = effectPlacements[i];
            attackEffectPlacements = placements;

            _drawnSwordFrom = frameOffset;
            _drawnMoveFrom = firstMove;
            _drawnEffects = effects ?? new Sprite[0][];
        }

        private static int[] Offset(int[] frames, int offset)
        {
            if (frames == null) return new int[0];
            var result = new int[frames.Length];
            for (int i = 0; i < frames.Length; i++) result[i] = frames[i] + offset;
            return result;
        }

        /// <summary>True if this attack frame brings its own sword (a drawn move).</summary>
        private bool FrameCarriesSword(int frame)
        {
            if (frame < 0) return false;
            return _framesCarrySword || (_drawnSwordFrom >= 0 && frame >= _drawnSwordFrom);
        }

        private void Awake()
        {
            _basePosition = transform.localPosition;
            _baseScale = transform.localScale;
            if (controller == null) controller = GetComponentInParent<PlayerController>();
            if (combat == null) combat = GetComponentInParent<PlayerCombat>();
            if (roll == null) roll = GetComponentInParent<PlayerRoll>();
            if (shield == null) shield = GetComponentInParent<PlayerShield>();
            if (rifle == null) rifle = GetComponentInParent<PlayerRifle>();
            _shieldRenderer = shield != null ? shield.Renderer : null;
            if (body == null) body = GetComponent<SpriteRenderer>();
            if (swordPivot != null) _swordRenderer = swordPivot.GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            if (controller != null) controller.StateChanged += HandleStateChanged;
        }

        private void OnDisable()
        {
            if (controller != null) controller.StateChanged -= HandleStateChanged;
        }

        private void HandleStateChanged(PlayerMovementState previous, PlayerMovementState current)
        {
            // The drawn landing frames squat by themselves.
            if (previous == PlayerMovementState.Fall && (current == PlayerMovementState.Idle || current == PlayerMovementState.Walk) && !HasJump)
            {
                _squash = landingSquash;
            }
        }

        private void LateUpdate()
        {
            if (controller == null)
            {
                return;
            }

            if (_danceFrames != null)
            {
                UpdateDance();
                return;
            }

            int facing = controller.Facing;
            float lean = 0f;          // degrees, positive = leaning forward
            Vector2 offset = Vector2.zero;
            float swordAngle = swordRestAngle;

            // Walk: bob and lean in step with the speed.
            Vector2 velocity = controller.Velocity;
            // On a ladder the walk frames step in time with the climbing speed instead.
            bool climbing = controller.IsClimbing;
            float speed01 = climbing
                ? Mathf.Clamp01(Mathf.Abs(velocity.y) / climbFrameSpeed)
                : controller.MoveSpeed > 0f ? Mathf.Clamp01(Mathf.Abs(velocity.x) / controller.MoveSpeed) : 0f;
            bool walking = (climbing || controller.IsGrounded) && speed01 > 0.05f;
            bool hasWalk = walkFrames != null && walkFrames.Length > 0;
            float run01 = climbing || controller.MovementLocked ? 0f : controller.Run01;
            float stepRate = Mathf.Lerp(1f, runStepRate, run01);
            if (walking)
            {
                _phase += Time.deltaTime * stepsPerSecond * Mathf.PI * Mathf.Lerp(0.6f, 1f, speed01) * stepRate;
                // Drawn walk frames already step and bob; only a little lean on top.
                float motion = hasWalk ? 0.25f : 1f;
                offset.y += Mathf.Abs(Mathf.Sin(_phase)) * walkBob * speed01 * motion;
                lean += (walkLean * speed01 + Mathf.Sin(_phase * 2f) * 1.5f * speed01) * motion;
                lean += runLean * run01;
                swordAngle += Mathf.Sin(_phase) * 6f * speed01;
            }
            else if (!controller.IsGrounded && !climbing && !HasJump)
            {
                lean += Mathf.Clamp(-velocity.y * 0.6f, -6f, 8f);
            }
            else
            {
                // Breathing at rest.
                offset.y += Mathf.Sin(Time.time * 2.2f) * 0.015f;
                swordAngle += Mathf.Sin(Time.time * 2.2f) * 2f;
            }

            _attackFrame = PickAttackFrame();
            _jumpPhaseFrame = HasJump ? _jump.Update(controller, Time.deltaTime) : -1;
            _jumpFrame = -1;
            UpdateAttack(ref lean, ref offset, ref swordAngle);

            if (combat != null && combat.IsHurt)
            {
                lean -= 12f;
            }

            bool rifleOut = rifle != null && rifle.IsOut;
            if (rifleOut)
            {
                offset.x -= rifle.Kick;
            }

            bool rolling = roll != null && roll.IsRolling;
            bool hasRoll = rollFrames != null && rollFrames.Length > 0;
            Vector2 fist = UpdateFrames(walking && hasWalk, Mathf.Lerp(0.5f, 1f, speed01) * stepRate, rolling && hasRoll);

            float spin = 0f;
            if (rolling && hasRoll)
            {
                lean = 0f;   // the roll frames do the turning
            }
            else if (rolling)
            {
                // A full forward turn over most of the roll, around the middle of the body.
                spin = -360f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(roll.Progress / 0.8f));
                lean = 0f;
            }

            float angle;
            if (combat != null && combat.IsDead)
            {
                if (_deadSince < 0f) _deadSince = Time.time;
                float t = Mathf.Clamp01((Time.time - _deadSince) / 0.45f);
                angle = 90f * t * t * facing; // topples backwards
                if (effect != null) effect.enabled = false;
            }
            else
            {
                _deadSince = -1f;
                angle = (-lean + spin) * facing;
            }

            // Rotate around the feet, except for the roll which turns around the middle.
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
            Vector3 pivot = spin != 0f ? new Vector3(0f, bodyHeight * 0.5f, 0f) : Vector3.zero;
            Vector3 position = _basePosition + new Vector3(offset.x * facing, offset.y, 0f) + pivot - rotation * pivot;
            transform.localPosition = position;
            transform.localRotation = rotation;

            if (swordPivot != null)
            {
                swordPivot.localRotation = Quaternion.Euler(0f, 0f, swordAngle);
                swordPivot.localPosition = fist;
                // The roll frames show the hero tucked up with empty hands.
                // The shield frames need both hands on the shield.
                bool shieldFrame = shield != null && shield.BodyOverride != null;
                if (_swordRenderer != null)
                {
                    // With the rifle in his hands the sword is put away.
                    _swordRenderer.enabled = !(rolling && hasRoll) && !shieldFrame && !rifleOut;
                    bool behind = _attackFrame >= 0 && _attackFrame < attackSwordPoses.Length && attackSwordPoses[_attackFrame].w < 0.5f;
                    _swordRenderer.sortingOrder = behind ? swordBehindOrder : swordFrontOrder;
                }

                if (_attackFrame >= 0 && _attackFrame < attackSwordPoses.Length)
                {
                    swordPivot.localRotation = Quaternion.Euler(0f, 0f, attackSwordPoses[_attackFrame].z);
                }
                else if (_jumpFrame >= 0)
                {
                    swordPivot.localRotation = Quaternion.Euler(0f, 0f, jumpSwordPoses[_jumpFrame].z);
                }
            }

            // In the jump frames the back moves too; the carried shield (and the rifle behind it) follow.
            if (_shieldRenderer != null && _jumpFrame >= 0 && _jumpFrame < jumpShieldPoses.Length)
            {
                Vector3 pose = jumpShieldPoses[_jumpFrame];
                _shieldRenderer.transform.localPosition = new Vector3(pose.x, pose.y, 0f);
                _shieldRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, pose.z);
            }

            // The shield hangs on the back; in the attack frames the back moves, so the shield follows it.
            // PlayerShield puts it back on its own next frame.
            if (_shieldRenderer != null && _attackFrame >= 0 && _attackFrame < attackShieldPoses.Length)
            {
                Vector3 pose = attackShieldPoses[_attackFrame];
                _shieldRenderer.transform.localPosition = new Vector3(pose.x, pose.y, 0f);
                _shieldRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, pose.z);
            }

            if (FrameCarriesSword(_attackFrame))
            {
                // The drawn move has its own sword (its slash too, unless cyan effects were given); the shield (and with it the rifle on
                // the back, which follows the shield) would not match the turning body.
                if (_swordRenderer != null) _swordRenderer.enabled = false;
                if (effect != null && !_keepEffects && _drawnSwordFrom < 0) effect.enabled = false;
                if (_shieldRenderer != null) _shieldRenderer.enabled = false;
            }

            // Landing squash; keeps the facing sign the controller writes into scale.x.
            _squash = Mathf.MoveTowards(_squash, 0f, squashRecoverSpeed * landingSquash * Time.deltaTime);
            float sign = Mathf.Sign(transform.localScale.x);
            transform.localScale = new Vector3(sign * Mathf.Abs(_baseScale.x) * (1f + _squash), _baseScale.y * (1f - _squash), _baseScale.z);
        }

        /// <summary>Picks the body frame; returns where the sword fist is in it.</summary>
        private Vector2 UpdateFrames(bool walking, float walkRate, bool rolling)
        {
            if (body == null)
            {
                return idleFist;
            }

            bool attacking = combat != null && combat.IsAttacking;
            Sprite rifleFrame = rifle != null ? rifle.BodyOverride : null;
            if (rifleFrame != null && (combat == null || !combat.IsDead))
            {
                body.sprite = rifleFrame;
                _walkClock = 0f;
                return idleFist;
            }

            if (_attackFrame >= 0)
            {
                body.sprite = attackFrames[_attackFrame];
                _walkClock = 0f;
                return _attackFrame < attackSwordPoses.Length ? (Vector2)attackSwordPoses[_attackFrame] : idleFist;
            }

            if (rolling)
            {
                int frame = Mathf.Min(rollFrames.Length - 1, Mathf.FloorToInt(roll.Progress * rollFrames.Length));
                body.sprite = rollFrames[frame];
                return idleFist;
            }

            Sprite shieldPose = shield != null ? shield.BodyOverride : null;
            if (shieldPose != null && !attacking && (combat == null || !combat.IsDead))
            {
                body.sprite = shieldPose;
                _walkClock = 0f;
                return idleFist;
            }

            if (_jumpPhaseFrame >= 0 && !attacking && (combat == null || !combat.IsDead))
            {
                _jumpFrame = _jumpPhaseFrame;
                body.sprite = jumpFrames[_jumpFrame];
                _walkClock = 0f;
                return jumpSwordPoses[_jumpFrame];
            }

            if (walking && !attacking && (combat == null || !combat.IsDead))
            {
                _walkClock += Time.deltaTime * walkFps * walkRate;
                int frame = Mathf.FloorToInt(_walkClock) % walkFrames.Length;
                body.sprite = walkFrames[frame];
                return frame < walkFists.Length ? walkFists[frame] : idleFist;
            }

            _walkClock = 0f;
            if (idleSprite != null)
            {
                body.sprite = idleSprite;
            }

            return idleFist;
        }

        /// <summary>The drawn attack frame for this moment of the current combo hit, or -1.</summary>
        private int PickAttackFrame()
        {
            if (combat == null || !combat.IsAttacking || combat.IsDead || attackFrames == null || attackFrames.Length == 0)
            {
                return -1;
            }

            int index = combat.AttackIndex;
            if (attackSequences == null || index < 0 || index >= attackSequences.Length)
            {
                return -1;
            }

            AttackSequence sequence = attackSequences[index];
            MeleeAttack attack = combat.CurrentAttack;
            float t = combat.AttackTime;
            float hitStart = Mathf.Max(0.01f, attack.hitStart);
            float hitEnd = Mathf.Max(hitStart + 0.01f, attack.hitEnd);
            float end = Mathf.Max(hitEnd + 0.01f, attack.duration);
            int frame;
            if (t < hitStart) frame = Step(sequence.windUp, t / hitStart);
            else if (t < hitEnd) frame = Step(sequence.strike, (t - hitStart) / (hitEnd - hitStart));
            else frame = Step(sequence.recover, (t - hitEnd) / (end - hitEnd));
            return frame >= 0 && frame < attackFrames.Length && attackFrames[frame] != null ? frame : -1;
        }

        private static int Step(int[] frames, float progress)
        {
            if (frames == null || frames.Length == 0)
            {
                return -1;
            }

            return frames[Mathf.Clamp(Mathf.FloorToInt(progress * frames.Length), 0, frames.Length - 1)];
        }

        private void UpdateAttack(ref float lean, ref Vector2 offset, ref float swordAngle)
        {
            if (combat == null || !combat.IsAttacking)
            {
                if (effect != null) effect.enabled = false;
                return;
            }

            int index = Mathf.Clamp(combat.AttackIndex, 0, swingAngles.Length - 1);
            MeleeAttack attack = combat.CurrentAttack;
            float t = combat.AttackTime;
            Vector2 swing = swingAngles[index];

            float windUpEnd = Mathf.Max(0.01f, attack.hitStart);
            float strikeEnd = Mathf.Max(windUpEnd + 0.01f, attack.hitEnd);
            if (_attackFrame >= 0)
            {
                float k = t < windUpEnd ? 0f : t < strikeEnd ? (t - windUpEnd) / (strikeEnd - windUpEnd)
                    : 1f - Mathf.Clamp01((t - strikeEnd) / Mathf.Max(0.05f, attack.duration - strikeEnd));
                offset.x += 0.1f * k;
            }
            else if (t < windUpEnd)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / windUpEnd);
                swordAngle = Mathf.Lerp(swordAngle, swing.x, k);
                lean -= 6f * k;
            }
            else if (t < strikeEnd)
            {
                float k = 1f - Mathf.Pow(1f - (t - windUpEnd) / (strikeEnd - windUpEnd), 2f);
                swordAngle = Mathf.Lerp(swing.x, swing.y, k);
                lean += Mathf.Lerp(-6f, index == 2 ? 14f : 8f, k);
                offset.x += 0.12f * k;
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - strikeEnd) / Mathf.Max(0.05f, attack.duration - strikeEnd)));
                swordAngle = Mathf.Lerp(swing.y, swordAngle, k);
                lean += Mathf.Lerp(index == 2 ? 14f : 8f, 0f, k);
                offset.x += 0.12f * (1f - k);
            }

            if (effect != null)
            {
                // The effects were drawn around the warrior; with the hero's frames they are moved,
                // turned and sized so the arc runs along the path of the sword tip.
                int move = combat.AttackIndex;
                bool placed = _attackFrame >= 0 && move >= 0 && move < attackEffectPlacements.Length;
                Vector4 placement = placed ? attackEffectPlacements[move] : new Vector4(0f, 0f, 0f, 1f);
                Transform fx = effect.transform;
                fx.localPosition = new Vector3(placement.x, placement.y, 0f);
                fx.localRotation = Quaternion.Euler(0f, 0f, placement.z);
                fx.localScale = new Vector3(placement.w, placement.w, 1f);

                Sprite[] frames = index == 0 ? attack1Effect : index == 1 ? attack2Effect : attack3Effect;
                int drawn = _drawnMoveFrom >= 0 ? combat.AttackIndex - _drawnMoveFrom : -1;
                if (drawn >= 0) frames = drawn < _drawnEffects.Length ? _drawnEffects[drawn] : null;
                int frame = Mathf.FloorToInt(t * effectFps);
                bool show = frames != null && frame < frames.Length && frames[frame] != null;
                effect.enabled = show;
                if (show)
                {
                    effect.sprite = frames[frame];
                }
            }
        }
    }
}
