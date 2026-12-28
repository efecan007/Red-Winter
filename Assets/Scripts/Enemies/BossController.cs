using System;
using DarkFantasy.CameraSystem;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DarkFantasy.Enemies
{
    /// <summary>
    /// The Komutan boss. Waits on the top walkway until the player comes near, then hunts them
    /// over the whole map: he drops through walkways or walks off their ends to reach a player
    /// below, and leaps up onto the walkway of a player above. He mixes sabre swings up close
    /// with pistol volleys from range (aimed up or down when the player is on another level). Ordinary hits do not interrupt him and
    /// only chip his health; every hit fills his stagger meter, and when it is full he reels
    /// for a moment and takes far more damage. Below half health he enters phase 2: faster,
    /// a two-swing combo and three-shot volleys. The root's pivot is at his feet.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public class BossController : MonoBehaviour
    {
        private enum Mode { Dormant, Roar, Idle, Walk, Sword, Draw, Shoot, Stagger, Leap, Drop, Perch, Descend, Dead }

        public static BossController Active { get; private set; }

        /// <summary>The fight began (the player reached the walkway); the health bar appears.</summary>
        public event Action FightStarted;
        public event Action<int> PhaseChanged;
        public event Action Died;

        [Header("World")]
        [SerializeField] private float worldLeft = 0f;
        [SerializeField] private float worldRight = 35.5f;
        [Tooltip("Wakes up when the player comes this close horizontally (or hits him).")]
        [SerializeField, Min(0f)] private float wakeDistance = 9f;
        [Tooltip("Height differences below this count as the same level.")]
        [SerializeField, Min(0.1f)] private float sameLevelTolerance = 1.2f;
        [SerializeField] private LayerMask groundLayers;

        [Header("Leap (up to a higher walkway)")]
        [SerializeField, Min(0f)] private float leapCrouchTime = 0.32f;
        [Tooltip("How far above the landing spot the arc peaks.")]
        [SerializeField, Min(0.2f)] private float leapClearance = 1.3f;
        [Tooltip("Lands this far short of the player, not on top of them.")]
        [SerializeField, Min(0f)] private float leapLandOffset = 1.3f;
        [Tooltip("Only leaps when the player is this close sideways; farther away he walks over first.")]
        [SerializeField, Min(1f)] private float maxLeapDistance = 6f;
        [SerializeField, Min(0f)] private float dropThroughTime = 0.45f;

        [Header("Art")]
        [SerializeField] private Transform visual = null;
        [SerializeField] private SpriteRenderer body = null;
        [SerializeField] private Sprite idleSprite = null;
        [SerializeField] private Sprite[] walkFrames = new Sprite[0];
        [SerializeField] private Sprite[] swordFrames = new Sprite[0];
        [SerializeField] private Sprite[] drawFrames = new Sprite[0];
        [SerializeField] private Sprite[] shootFrames = new Sprite[0];
        [SerializeField, Min(1f)] private float walkFps = 10f;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkSpeed = 2.4f;
        [SerializeField, Min(0f)] private float maxWalkTime = 2.2f;

        [Header("Sabre")]
        [SerializeField, Min(0f)] private float swordRange = 2.6f;
        [Tooltip("Seconds each of the 8 sabre frames is shown; the first two are the wind-up.")]
        [SerializeField] private float[] swordFrameTimes = { 0.24f, 0.24f, 0.06f, 0.07f, 0.08f, 0.12f, 0.12f, 0.14f };
        [SerializeField] private int firstHitFrame = 2;
        [SerializeField] private int lastHitFrame = 4;
        [SerializeField, Min(0f)] private float swordDamage = 22f;
        [SerializeField, Min(0f)] private float swordKnockback = 9f;
        [SerializeField] private Vector2 swordHitboxOffset = new Vector2(1.6f, 1.4f);
        [SerializeField] private Vector2 swordHitboxSize = new Vector2(3.1f, 2.6f);

        [Header("Pistol")]
        [SerializeField] private Bullet bulletPrefab = null;
        [Tooltip("Barrel tip relative to the feet, facing right.")]
        [SerializeField] private Vector2 muzzleOffset = new Vector2(0.95f, 2.35f);
        [SerializeField, Min(0f)] private float bulletDamage = 14f;
        [SerializeField, Min(0f)] private float bulletKnockback = 5f;
        [Tooltip("Draw frames per second: the draw is the warning that a volley is coming.")]
        [SerializeField, Min(1f)] private float drawFps = 11f;
        [SerializeField, Min(1f)] private float shootFps = 10f;
        [Tooltip("Steepest downward aim, in degrees, when the player is below the walkway.")]
        [SerializeField, Range(0f, 80f)] private float maxAimAngle = 45f;

        [Header("Toughness")]
        [Tooltip("Damage taken multiplier while armoured (normal).")]
        [SerializeField, Min(0f)] private float armouredDamage = 1.6f;
        [Tooltip("Damage taken multiplier while staggered.")]
        [SerializeField, Min(0f)] private float staggeredDamage = 4f;
        [Tooltip("Stagger meter gained per hit taken (1 = full).")]
        [SerializeField, Range(0.01f, 1f)] private float staggerPerHit = 0.085f;
        [SerializeField, Min(0f)] private float staggerDecayPerSecond = 0.02f;
        [SerializeField, Min(0.1f)] private float staggerTime = 2.6f;

        [Header("Pacing")]
        [SerializeField] private Vector2 thinkTime = new Vector2(0.45f, 0.8f);
        [SerializeField, Range(0.1f, 1f)] private float phase2Threshold = 0.5f;
        [Tooltip("Phase 2 speeds animations and movement up by this factor.")]
        [SerializeField, Min(1f)] private float phase2Speed = 1.3f;
        [SerializeField, Min(0f)] private float roarTime = 1.4f;
        [SerializeField, Min(0f)] private float victoryDelay = 3f;

        [Header("Messages")]
        [SerializeField] private string introMessage = "BOSS: KOMUTAN";
        [SerializeField] private string staggerMessage = "SERSEM KALDI!";
        [SerializeField] private string phase2Message = "EVRE 2: ÖFKE!";
        [Tooltip("Banner when he falls; empty shows none (Level 2 shows its outro comic instead).")]
        [SerializeField] private string deathMessage = "";
        [SerializeField] private string victoryMessage = "ZAFER!";
        [Tooltip("Scene loaded after he falls. Empty: the run ends with the victory screen.")]
        [SerializeField] private string nextScene = "";
        [Tooltip("Comic shown after he falls, before the next scene (or the victory screen).")]
        [SerializeField] private UI.ComicCutscene outro = null;
        [Tooltip("Optional comic shown once when he drops to the phase 2 threshold; phase 2 starts when it closes.")]
        [SerializeField] private UI.ComicCutscene rageComic = null;
        [Tooltip("Optional: the scene the fight moves to when the rage comic closes (phase 2 is fought there).")]
        [SerializeField] private string phase2Scene = "";
        [Tooltip("On: this is the second half of a fight begun in another scene - he starts in phase 2 with the health he had there.")]
        [SerializeField] private bool continuesFight = false;
        [Header("Castle waves (optional)")]
        [Tooltip("Reinforcements he calls: at the first threshold he leaps up to his perch (untouchable) while wave 1 fights; when it is down he jumps back in, angrier (phase 3). At the second threshold wave 2 comes while he fights on, angrier still (phase 4).")]
        [SerializeField] private BossWaves waves = null;
        [SerializeField, Range(0f, 1f)] private float wave1Threshold = 0.4f;
        [SerializeField, Range(0f, 1f)] private float wave2Threshold = 0.1f;
        [Tooltip("Where he stands during wave 1 (feet), on the platform below.")]
        [SerializeField] private Vector2 perchPoint = Vector2.zero;
        [Tooltip("His perch: only he stands on it, the hero passes through.")]
        [SerializeField] private Collider2D perchPlatform = null;
        [SerializeField, Min(1f)] private float phase3Speed = 1.55f;
        [SerializeField, Min(1f)] private float phase4Speed = 1.8f;
        [SerializeField] private string wave1Message = "KOMUTAN: ASKERLER, SALDIRIN!";
        [SerializeField] private string phase3Message = "EVRE 3: KUDURMUŞ ÖFKE!";
        [SerializeField] private string phase4Message = "EVRE 4: SON ÖFKE!";
        [SerializeField] private string wave2Message = "SON DALGA!";
        [Tooltip("With waves: shown once he and every enemy in the hall are down; the run ends after it.")]
        [SerializeField] private UI.ComicCutscene finale = null;
        [Tooltip("Rolled after the finale comic, before the victory screen.")]
        [SerializeField] private UI.EndCredits credits = null;

        [Tooltip("Level number saved as finished when he dies.")]
        [SerializeField, Min(1)] private int levelNumber = 2;

        private static readonly int[] ShootPhase1 = { 0, 1, 2, 3, 4, 5, 6, 7 };
        private static readonly int[] ShootPhase2 = { 0, 1, 2, 4, 5, 2, 4, 5, 6, 7 };
        private static readonly int[] ShootPhase3 = { 0, 1, 2, 4, 5, 2, 4, 5, 2, 4, 5, 6, 7 };
        private static readonly int[] DrawSequence = { 2, 3, 4, 5, 6, 7 };

        private Rigidbody2D _rb;
        private Health _health;
        private HitFlash _flash;
        private Collider2D _collider;
        private CameraFollow2D _camera;
        private Transform _player;
        private Health _playerHealth;
        private Collider2D[] _playerColliders = new Collider2D[0];
        private PlayerController _playerController;
        private Collider2D _ignoredPlatform;
        private float _ignoreUntil;
        private bool _launched;
        private float _launchedAt;

        private Mode _mode = Mode.Dormant;
        private float _modeStartedAt;
        private int _facing = -1;
        private int _phase = 1;
        private bool _phase2Pending;
        private bool _rageShown;
        private bool _wave1Pending, _wave2Pending, _wave1Cleared;
        private int _perchStage;

        // A fight that moves scenes takes its health along: his share (kept, so a retry in the new
        // scene starts the same) and the hero's points (used once).
        private static float s_carriedBoss = -1f;
        private static float s_carriedHero = -1f;
        private float _stagger;
        private float _thinkUntil;
        private int _shotsInARow;
        private int _swingsLeft;
        private bool _swingHit;
        private int _shotIndex;
        private float _clock;
        private float _diedAt = float.NegativeInfinity;
        private bool _victoryCalled;

        public bool FightActive => _mode != Mode.Dormant;
        public bool IsDead => _mode == Mode.Dead;
        public int Phase => _phase;
        public bool IsStaggered => _mode == Mode.Stagger;
        public Health Health => _health;

        /// <summary>0..1: how close he is to reeling; while reeling, the time left.</summary>
        public float Stagger01 => _mode == Mode.Stagger
            ? 1f - Mathf.Clamp01((Time.time - _modeStartedAt) / staggerTime)
            : _stagger;

        private float Speed => Difficulty.BossSpeed * (_phase >= 4 ? phase4Speed : _phase == 3 ? phase3Speed : _phase == 2 ? phase2Speed : 1f);

        /// <summary>His blows and shots grow with his rage.</summary>
        private float DamageScale => _phase >= 4 ? 1.7f : _phase == 3 ? 1.45f : _phase == 2 ? 1.25f : 1f;

        private int Swings => _phase >= 4 ? 3 : _phase >= 2 ? 2 : 1;

        private void Awake()
        {
            Active = this;
            _rb = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            _flash = GetComponent<HitFlash>();
            _collider = GetComponent<Collider2D>();
            _rb.freezeRotation = true;
            if (visual == null) visual = transform;
            if (body == null) body = visual.GetComponentInChildren<SpriteRenderer>();

            int enemyLayer = LayerMask.NameToLayer(GameLayers.EnemyName);
            int playerLayer = LayerMask.NameToLayer(GameLayers.PlayerName);
            if (enemyLayer >= 0 && playerLayer >= 0)
            {
                Physics2D.IgnoreLayerCollision(enemyLayer, playerLayer, true);
            }

            if (groundLayers.value == 0) groundLayers = GameLayers.Ground;
            _health.DamageMultiplier = armouredDamage;
            SetFacing(-1);
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (waves != null) waves.WaveCleared -= HandleWaveCleared;
        }

        private void Start()
        {
            PlayerCombat player = FindFirstObjectByType<PlayerCombat>();
            if (player != null)
            {
                _player = player.transform;
                _playerHealth = player.GetComponent<Health>();
                _playerColliders = player.GetComponents<Collider2D>();
                _playerController = player.GetComponent<PlayerController>();
            }

            _camera = FindFirstObjectByType<CameraFollow2D>();
            ShowSprite(idleSprite);

            if (continuesFight)
            {
                _phase = 2;
                _rageShown = true;
                _health.SetCurrent(_health.Max * (s_carriedBoss > 0f ? s_carriedBoss : phase2Threshold));
                if (s_carriedHero > 0f && _playerHealth != null) _playerHealth.SetCurrent(s_carriedHero);
                s_carriedHero = -1f;
                PhaseChanged?.Invoke(_phase);
            }

            if (waves != null)
            {
                waves.WaveCleared += HandleWaveCleared;
                if (perchPlatform != null)
                {
                    foreach (Collider2D c in _playerColliders) if (c != null) Physics2D.IgnoreCollision(c, perchPlatform, true);
                }
                UpdateFloor();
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

        // ------------------------------------------------------------------ loop

        private void Update()
        {
            if (_mode == Mode.Dead)
            {
                UpdateDeath();
                return;
            }

            if (!GameManager.IsGameplayActive)
            {
                return;
            }

            _clock += Time.deltaTime * Speed;
            RestorePlatform(false);
            float t = Time.time - _modeStartedAt;

            switch (_mode)
            {
                case Mode.Dormant:
                    ShowSprite(idleSprite);
                    if (PlayerAlive() && Mathf.Abs(PlayerX() - transform.position.x) < wakeDistance)
                    {
                        StartFight();
                    }
                    break;

                case Mode.Roar:
                    FacePlayer();
                    ShowSprite(t < roarTime * 0.5f ? Frame(drawFrames, 0) : idleSprite);
                    if (t >= roarTime)
                    {
                        _health.Invulnerable = false;
                        Think(0.2f);
                    }
                    break;

                case Mode.Idle:
                    ShowSprite(idleSprite);
                    FacePlayer();
                    if (!PlayerAlive()) break;
                    if (_phase2Pending) { StartPhase2(); break; }
                    if (_wave1Pending) { StartWave1(); break; }
                    if (_wave2Pending) { StartWave2(); break; }
                    if (Time.time >= _thinkUntil) Decide();
                    break;

                case Mode.Walk:
                    FacePlayer();
                    ShowSprite(Frame(walkFrames, (int)(_clock * walkFps)));
                    if (!PlayerAlive()) { Think(0.5f); break; }
                    if (!Grounded()) break; // walked off a walkway end: falling
                    {
                        float dx = Mathf.Abs(PlayerX() - transform.position.x);
                        float dy = LevelDifference();
                        if (SameLevel() && dx <= swordRange) StartSword(Swings);
                        else if (dy < -sameLevelTolerance && dx < 2.5f && PlatformUnderFeet() != null) StartDrop();
                        else if (dy > sameLevelTolerance && PlayerStanding() && dx <= maxLeapDistance) StartLeap();
                        else if (t >= maxWalkTime || AtWorldEdgeTowardPlayer()) Think(0.1f);
                    }
                    break;

                case Mode.Leap:
                    TickLeap(t);
                    break;

                case Mode.Drop:
                    ShowSprite(Frame(walkFrames, 2));
                    if ((t > 0.25f && Grounded()) || t > 3f) Land(false);
                    break;

                case Mode.Perch:
                    TickPerch(t);
                    break;

                case Mode.Descend:
                    ShowSprite(Frame(swordFrames, _rb.linearVelocity.y > 0f ? 0 : 1));
                    if ((t > 0.3f && Grounded()) || t > 4f) LandFromPerch();
                    break;

                case Mode.Sword:
                    TickSword();
                    break;

                case Mode.Draw:
                {
                    int i = (int)(_clock * drawFps);
                    if (i >= DrawSequence.Length) { StartShoot(); break; }
                    ShowSprite(Frame(drawFrames, DrawSequence[i]));
                    break;
                }

                case Mode.Shoot:
                    TickShoot();
                    break;

                case Mode.Stagger:
                    ShowSprite(idleSprite);
                    if (t >= staggerTime)
                    {
                        _stagger = 0f;
                        _health.DamageMultiplier = armouredDamage;
                        visual.localRotation = Quaternion.identity;
                        Think(0.15f);
                    }
                    break;
            }

            if (_mode != Mode.Stagger)
            {
                _stagger = Mathf.Max(0f, _stagger - staggerDecayPerSecond * Time.deltaTime);
            }

            UpdateLean();
        }

        private void FixedUpdate()
        {
            Vector2 velocity = _rb.linearVelocity;
            bool airborneLeap = (_mode == Mode.Leap && _launched) || (_mode == Mode.Perch && _perchStage == 1) || _mode == Mode.Descend;
            if (!airborneLeap)
            {
                float target = 0f;
                if (_mode == Mode.Walk && GameManager.IsGameplayActive)
                {
                    float dx = PlayerX() - transform.position.x;
                    // Same level: stop just inside sabre reach. Another level: get under or over them.
                    float stopAt = SameLevel() ? swordRange * 0.7f : 0.5f;
                    int direction = Mathf.Abs(dx) > stopAt ? (dx > 0f ? 1 : -1) : 0;
                    target = direction * walkSpeed * Speed;
                }

                velocity.x = Mathf.MoveTowards(velocity.x, target, 40f * Time.fixedDeltaTime);
                _rb.linearVelocity = velocity;
            }

            // Stay inside the map, whatever pushes him.
            Vector2 p = _rb.position;
            float clamped = Mathf.Clamp(p.x, worldLeft + 0.6f, worldRight - 0.6f);
            if (!Mathf.Approximately(clamped, p.x))
            {
                _rb.position = new Vector2(clamped, p.y);
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
            }
        }

        // -------------------------------------------------------------- decisions

        private void StartFight()
        {
            SetMode(Mode.Roar);
            _health.Invulnerable = true;
            Announce(introMessage, 2.2f);
            Shake(0.12f, 0.35f);
            FightStarted?.Invoke();
        }

        private void Think(float delay)
        {
            SetMode(Mode.Idle);
            _thinkUntil = Time.time + delay * Difficulty.BossThinking / Speed;
        }

        private void Decide()
        {
            float distance = Mathf.Abs(PlayerX() - transform.position.x);
            float dy = LevelDifference();

            if (!SameLevel())
            {
                // On another level: mostly go after them, sometimes shoot up or down at them.
                bool chase = _shotsInARow >= 1 || Random.value < 0.7f;
                if (dy > 0f && chase && PlayerStanding() && distance <= maxLeapDistance) StartLeap();
                else if (chase) SetMode(Mode.Walk);
                else StartDraw();
                return;
            }

            if (distance <= swordRange)
            {
                StartSword(Swings);
                return;
            }

            float shootChance = distance > 5f ? 0.65f : 0.35f;
            if (_shotsInARow >= 2) shootChance = 0f;
            if (AtWorldEdgeTowardPlayer()) shootChance = 1f;

            if (Random.value < shootChance) StartDraw();
            else SetMode(Mode.Walk);
        }

        private bool AtWorldEdgeTowardPlayer()
        {
            float x = transform.position.x;
            float dx = PlayerX() - x;
            return (dx > 0f && x >= worldRight - 0.75f) || (dx < 0f && x <= worldLeft + 0.75f);
        }

        // ------------------------------------------------------------ leap / drop

        private void StartLeap()
        {
            FacePlayer();
            _launched = false;
            _shotsInARow = 0;
            SetMode(Mode.Leap);
        }

        private void TickLeap(float t)
        {
            if (!_launched)
            {
                // Crouch with the sabre raised: the warning before the jump.
                ShowSprite(Frame(swordFrames, 0));
                if (t >= leapCrouchTime / Speed) Launch();
                return;
            }

            ShowSprite(Frame(swordFrames, _rb.linearVelocity.y > 0f ? 0 : 1));
            if ((Time.time - _launchedAt > 0.2f && Grounded()) || t > 4f)
            {
                Land(true);
            }
        }

        /// <summary>A ballistic arc that peaks above the player's walkway and comes down beside them.</summary>
        private void Launch()
        {
            float gravity = Mathf.Abs(Physics2D.gravity.y) * _rb.gravityScale;
            Vector2 from = _rb.position;
            float dx = PlayerX() - from.x;
            float targetX = Mathf.Clamp(PlayerX() - Mathf.Sign(dx) * leapLandOffset, worldLeft + 0.8f, worldRight - 0.8f);
            float rise = Mathf.Max(0f, PlayerFeet() - from.y) + leapClearance;
            float up = Mathf.Sqrt(2f * gravity * rise);
            float time = up / gravity + Mathf.Sqrt(2f * leapClearance / gravity);
            _rb.linearVelocity = new Vector2((targetX - from.x) / time, up);
            _launched = true;
            _launchedAt = Time.time;
            Shake(0.06f, 0.12f);
        }

        private void StartDrop()
        {
            Collider2D platform = PlatformUnderFeet();
            if (platform == null || _collider == null)
            {
                Think(0.2f);
                return;
            }

            RestorePlatform(true);
            _ignoredPlatform = platform;
            _ignoreUntil = Time.time + dropThroughTime;
            Physics2D.IgnoreCollision(_collider, platform, true);
            SetMode(Mode.Drop);
        }

        private void Land(bool heavy)
        {
            if (heavy) Shake(0.14f, 0.2f);
            _rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, _rb.linearVelocity.y));
            FacePlayer();
            // Straight into a swing if he landed next to the player.
            if (SameLevel() && Mathf.Abs(PlayerX() - transform.position.x) <= swordRange) StartSword(Swings);
            else Think(0.15f);
        }

        private void RestorePlatform(bool now)
        {
            if (_ignoredPlatform != null && (now || Time.time >= _ignoreUntil))
            {
                if (_collider != null) Physics2D.IgnoreCollision(_collider, _ignoredPlatform, false);
                _ignoredPlatform = null;
            }
        }

        private static readonly Collider2D[] GroundHits = new Collider2D[8];

        private bool Grounded()
        {
            if (_rb.linearVelocity.y > 0.5f) return false;
            return FirstGroundUnderFeet(false) != null;
        }

        /// <summary>The one-way walkway he stands on, or null on solid ground / in the air.</summary>
        private Collider2D PlatformUnderFeet() => FirstGroundUnderFeet(true);

        private Collider2D FirstGroundUnderFeet(bool platformsOnly)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(groundLayers);
            int count = Physics2D.OverlapBox(_rb.position + new Vector2(0f, -0.05f), new Vector2(0.8f, 0.16f), 0f, filter, GroundHits);
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = GroundHits[i];
                if (hit == _ignoredPlatform) continue;
                bool isPlatform = hit.GetComponent<PlatformEffector2D>() != null;
                if (!platformsOnly || isPlatform) return hit;
            }

            return null;
        }

        // ------------------------------------------------------------------ sabre

        private void StartSword(int swings)
        {
            FacePlayer();
            _swingsLeft = swings;
            _swingHit = false;
            _shotsInARow = 0;
            SetMode(Mode.Sword);
        }

        private void TickSword()
        {
            int frame = SwordFrameAt(_clock, out bool done);
            if (done)
            {
                _swingsLeft--;
                if (_swingsLeft > 0 && PlayerAlive() && SameLevel() && Mathf.Abs(PlayerX() - transform.position.x) <= swordRange + 0.6f)
                {
                    // Combo: the second swing skips the long wind-up.
                    FacePlayer();
                    _swingHit = false;
                    SetMode(Mode.Sword);
                    _clock = swordFrameTimes[0];
                    return;
                }

                Think(Random.Range(thinkTime.x, thinkTime.y));
                return;
            }

            ShowSprite(Frame(swordFrames, frame));
            if (!_swingHit && frame >= firstHitFrame && frame <= lastHitFrame)
            {
                _swingHit = SwordStrike();
            }
        }

        private int SwordFrameAt(float time, out bool done)
        {
            float sum = 0f;
            for (int i = 0; i < swordFrameTimes.Length; i++)
            {
                sum += swordFrameTimes[i];
                if (time < sum)
                {
                    done = false;
                    return i;
                }
            }

            done = true;
            return swordFrameTimes.Length - 1;
        }

        /// <returns>True when the swing connected or was blocked (one contact per swing).</returns>
        private bool SwordStrike()
        {
            if (_playerHealth == null || !_playerHealth.IsAlive)
            {
                return false;
            }

            Vector2 center = (Vector2)transform.position + new Vector2(swordHitboxOffset.x * _facing, swordHitboxOffset.y);
            Rect box = new Rect(center - swordHitboxSize * 0.5f, swordHitboxSize);
            bool touching = false;
            Vector2 hitPoint = center;
            foreach (Collider2D c in _playerColliders)
            {
                if (c != null && c.enabled && box.Overlaps(new Rect(c.bounds.min, c.bounds.size)))
                {
                    touching = true;
                    hitPoint = c.bounds.ClosestPoint(center);
                }
            }

            if (!touching)
            {
                return false;
            }

            IEvasive evasive = _player.GetComponentInParent<IEvasive>() ?? _player.GetComponentInChildren<IEvasive>();
            if (evasive != null && evasive.IsEvading)
            {
                return false;
            }

            var direction = new Vector2(_facing, 0f);
            IBlocker blocker = _player.GetComponentInChildren<IBlocker>();
            if (blocker != null && blocker.TryBlock(hitPoint, direction))
            {
                // Sparks off the shield: no damage, but a heavy shove.
                Rigidbody2D playerBody = _player.GetComponent<Rigidbody2D>();
                if (playerBody != null)
                {
                    playerBody.linearVelocity += new Vector2(_facing * swordKnockback * 0.5f, 0f);
                }

                return true;
            }

            float damage = swordDamage * DamageScale;
            _playerHealth.TakeDamage(new DamageInfo(damage, gameObject, hitPoint, new Vector2(_facing, 0.45f).normalized, swordKnockback));
            Shake(0.15f, 0.15f);
            return true;
        }

        // ----------------------------------------------------------------- pistol

        private void StartDraw()
        {
            FacePlayer();
            _shotsInARow++;
            SetMode(Mode.Draw);
        }

        private void StartShoot()
        {
            FacePlayer();
            _shotIndex = -1;
            SetMode(Mode.Shoot);
        }

        private void TickShoot()
        {
            int[] sequence = _phase >= 3 ? ShootPhase3 : _phase >= 2 ? ShootPhase2 : ShootPhase1;
            int step = (int)(_clock * shootFps);
            if (step >= sequence.Length)
            {
                Think(Random.Range(thinkTime.x, thinkTime.y));
                return;
            }

            int frame = sequence[step];
            ShowSprite(Frame(shootFrames, frame));
            if (step != _shotIndex)
            {
                _shotIndex = step;
                if (frame == 1 || frame == 5)
                {
                    Fire();
                }
            }
        }

        private void Fire()
        {
            if (bulletPrefab == null)
            {
                return;
            }

            Vector2 muzzle = (Vector2)transform.position + new Vector2(muzzleOffset.x * _facing, muzzleOffset.y);
            Vector2 direction = new Vector2(_facing, 0f);
            if (_player != null && !SameLevel())
            {
                // Aim up or down at the player's chest, no steeper than the limit.
                Vector2 toPlayer = PlayerChest() - muzzle;
                float angle = Mathf.Clamp(Mathf.Atan2(toPlayer.y, Mathf.Abs(toPlayer.x)) * Mathf.Rad2Deg, -maxAimAngle, maxAimAngle);
                direction = new Vector2(_facing * Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            }

            Bullet bullet = Instantiate(bulletPrefab, muzzle, Quaternion.identity);
            // No blockers: the walkway he stands on must not swallow shots aimed below it.
            bullet.Launch(direction, bulletDamage * (1f + (DamageScale - 1f) * 0.6f), bulletKnockback, gameObject, GameLayers.Player, 0);
            Shake(0.05f, 0.06f);
        }

        // -------------------------------------------------------------- reactions

        private void HandleDamaged(DamageInfo info)
        {
            if (_mode == Mode.Dead)
            {
                return;
            }

            if (_flash != null)
            {
                _flash.Flash();
            }

            if (_mode == Mode.Dormant)
            {
                StartFight();
            }

            if (_phase == 1 && _health.Normalized <= phase2Threshold)
            {
                _phase2Pending = true;
            }

            if (waves != null && _phase == 2 && !_wave1Cleared && _health.Normalized <= wave1Threshold + 0.001f)
            {
                _wave1Pending = true;
            }

            if (waves != null && _phase == 3 && _health.Normalized <= wave2Threshold + 0.001f)
            {
                _wave2Pending = true;
            }

            if (_mode == Mode.Stagger || _mode == Mode.Roar)
            {
                return;
            }

            _stagger += staggerPerHit;
            if (_stagger >= 1f)
            {
                _stagger = 1f;
                SetMode(Mode.Stagger);
                _health.DamageMultiplier = staggeredDamage;
                Announce(staggerMessage, 1.6f);
                Shake(0.1f, 0.2f);
            }
        }

        /// <summary>Phase 2 begins: with a rage comic set, it plays first (once) and the roar follows when it closes.</summary>
        private void StartPhase2()
        {
            if (rageComic == null || _rageShown || !GameManager.Exists)
            {
                EnterPhase2();
                return;
            }

            _rageShown = true;
            _phase2Pending = false;
            _health.Invulnerable = true;
            _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
            ShowSprite(idleSprite);
            visual.localRotation = Quaternion.identity;

            // Nothing in flight may hurt the hero while the page is up.
            bool heroWasSafe = _playerHealth != null && _playerHealth.Invulnerable;
            if (_playerHealth != null) _playerHealth.Invulnerable = true;
            rageComic.Play(() =>
            {
                if (!string.IsNullOrEmpty(phase2Scene) && GameManager.Exists)
                {
                    // The comic stays up while the next scene fades in over it.
                    s_carriedBoss = _health.Normalized;
                    s_carriedHero = _playerHealth != null ? _playerHealth.Current : -1f;
                    GameManager.Instance.LoadLevel(phase2Scene);
                    return;
                }

                if (_playerHealth != null) _playerHealth.Invulnerable = heroWasSafe;
                if (_mode != Mode.Dead) EnterPhase2();
            });
        }

        private void EnterPhase2()
        {
            _phase2Pending = false;
            _phase = 2;
            _health.Invulnerable = true;
            SetMode(Mode.Roar);
            Announce(phase2Message, 2f);
            Shake(0.2f, 0.5f);
            if (_flash != null) _flash.Blink(roarTime);
            PhaseChanged?.Invoke(_phase);
        }

        // ------------------------------------------------------------- castle waves

        /// <summary>He cannot fall before the story beat at his next threshold.</summary>
        private void UpdateFloor()
        {
            if (waves == null) return;
            if (_phase <= 2 && !_wave1Cleared) _health.Floor = _health.Max * wave1Threshold;
            else if (_phase <= 3) _health.Floor = _health.Max * wave2Threshold;
            else _health.Floor = 0f;
        }

        /// <summary>Wave 1: he leaps up to his perch, out of reach, and his men come in.</summary>
        private void StartWave1()
        {
            _wave1Pending = false;
            _health.Invulnerable = true;
            _stagger = 0f;
            _health.DamageMultiplier = armouredDamage;
            visual.localRotation = Quaternion.identity;
            _perchStage = 0;
            SetMode(Mode.Perch);
            Announce(wave1Message, 2.4f);
            Shake(0.14f, 0.35f);
            if (_flash != null) _flash.Blink(0.6f);
        }

        private void TickPerch(float t)
        {
            switch (_perchStage)
            {
                case 0:
                    // Crouch, sabre up, then the leap.
                    FacePoint(perchPoint.x);
                    ShowSprite(Frame(swordFrames, 0));
                    if (t >= 0.45f)
                    {
                        LaunchTo(perchPoint, 1.2f);
                        _perchStage = 1;
                        _modeStartedAt = Time.time;
                    }
                    break;

                case 1:
                    ShowSprite(Frame(swordFrames, _rb.linearVelocity.y > 0f ? 0 : 1));
                    if ((Time.time - _launchedAt > 0.3f && Grounded()) || t > 4f)
                    {
                        _rb.linearVelocity = Vector2.zero;
                        Shake(0.16f, 0.25f);
                        _perchStage = 2;
                        if (waves != null) waves.StartWave(0);
                    }
                    break;

                default:
                    // Up on the iron walkway, watching his men.
                    _rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, _rb.linearVelocity.y));
                    FacePlayer();
                    ShowSprite((int)(Time.time * 1.2f) % 4 == 0 ? Frame(drawFrames, 0) : idleSprite);
                    break;
            }
        }

        private void HandleWaveCleared(int index)
        {
            if (_mode == Mode.Dead) return;
            if (index == 0 && _mode == Mode.Perch) Descend();
        }

        /// <summary>His men are down: he jumps back into the fight, angrier (phase 3).</summary>
        private void Descend()
        {
            _wave1Cleared = true;
            _phase = 3;
            UpdateFloor();
            ApplyRageTint();
            PhaseChanged?.Invoke(_phase);
            Announce(phase3Message, 2.2f);
            Shake(0.2f, 0.4f);

            // Through the walkway and down beside the hero.
            if (perchPlatform != null && _collider != null)
            {
                RestorePlatform(true);
                _ignoredPlatform = perchPlatform;
                _ignoreUntil = Time.time + 0.9f;
                Physics2D.IgnoreCollision(_collider, perchPlatform, true);
            }

            float side = PlayerX() < perchPoint.x ? 1f : -1f;
            float targetX = Mathf.Clamp(PlayerX() + side * leapLandOffset, worldLeft + 0.8f, worldRight - 0.8f);
            float groundY = _player != null && _playerController != null && _playerController.IsGrounded ? PlayerFeet() : transform.position.y - 5f;
            LaunchTo(new Vector2(targetX, Mathf.Min(groundY, transform.position.y)), 0.9f);
            SetMode(Mode.Descend);
        }

        private void LandFromPerch()
        {
            _rb.linearVelocity = new Vector2(0f, Mathf.Min(0f, _rb.linearVelocity.y));
            Shake(0.25f, 0.35f);
            _health.Invulnerable = true;
            SetMode(Mode.Roar);
            if (_flash != null) _flash.Blink(roarTime);
        }

        /// <summary>Wave 2: he stays down and fights on beside his men, angrier than ever (phase 4).</summary>
        private void StartWave2()
        {
            _wave2Pending = false;
            _phase = 4;
            UpdateFloor();
            ApplyRageTint();
            _health.Invulnerable = true;
            _stagger = 0f;
            _health.DamageMultiplier = armouredDamage;
            SetMode(Mode.Roar);
            Announce(phase4Message + "  " + wave2Message, 2.6f);
            Shake(0.28f, 0.6f);
            if (_flash != null) _flash.Blink(roarTime);
            PhaseChanged?.Invoke(_phase);
            if (waves != null) waves.StartWave(1);
        }

        private void ApplyRageTint()
        {
            Color tint = _phase >= 4 ? new Color(1f, 0.62f, 0.58f) : new Color(1f, 0.8f, 0.76f);
            if (_flash != null) _flash.SetBaseColor(tint);
            else if (body != null) body.color = tint;
        }

        /// <summary>A ballistic arc that peaks this far above the higher end and lands on the target.</summary>
        private void LaunchTo(Vector2 target, float clearance)
        {
            float gravity = Mathf.Abs(Physics2D.gravity.y) * _rb.gravityScale;
            Vector2 from = _rb.position;
            float top = Mathf.Max(from.y, target.y) + clearance;
            float up = Mathf.Sqrt(2f * gravity * (top - from.y));
            float time = up / gravity + Mathf.Sqrt(2f * (top - target.y) / gravity);
            _rb.linearVelocity = new Vector2((target.x - from.x) / time, up);
            _launched = true;
            _launchedAt = Time.time;
            Shake(0.08f, 0.15f);
        }

        private void FacePoint(float x)
        {
            float dx = x - transform.position.x;
            if (Mathf.Abs(dx) > 0.25f) SetFacing(dx > 0f ? 1 : -1);
        }

        private void HandleDied()
        {
            SetMode(Mode.Dead);
            _diedAt = Time.time;
            _health.Invulnerable = true;
            ShowSprite(idleSprite);
            _rb.linearVelocity = Vector2.zero;
            RestorePlatform(true);
            _rb.bodyType = RigidbodyType2D.Kinematic;
            if (_collider != null) _collider.enabled = false;
            LevelProgress.MarkCompleted(levelNumber);
            if (!string.IsNullOrEmpty(deathMessage))
            {
                Announce(deathMessage, victoryDelay);
            }
            Shake(0.25f, 0.6f);
            Died?.Invoke();
        }

        private void UpdateDeath()
        {
            float k = Mathf.Clamp01((Time.time - _diedAt) / 0.6f);
            visual.localRotation = Quaternion.Euler(0f, 0f, 90f * _facing * k * k);

            if (!_victoryCalled && Time.time - _diedAt >= victoryDelay && GameManager.Exists && waves != null)
            {
                // The last page waits until every one of his men is down too.
                if (waves.Busy || GameManager.Instance.State != GameState.Playing) return;
                _victoryCalled = true;
                if (_playerHealth != null) _playerHealth.Invulnerable = true;
                if (finale != null) finale.Play(AfterFinale);
                else AfterFinale();
                return;
            }

            if (!_victoryCalled && Time.time - _diedAt >= victoryDelay && GameManager.Exists)
            {
                _victoryCalled = true;
                if (GameManager.Instance.State != GameState.GameOver && outro != null)
                {
                    outro.Play(AfterOutro);
                }
                else if (GameManager.Instance.State != GameState.GameOver)
                {
                    if (!string.IsNullOrEmpty(nextScene))
                    {
                        GameManager.Instance.LoadLevel(nextScene);
                    }
                    else
                    {
                        GameManager.Instance.EndGame(victoryMessage, true);
                    }
                }
            }
        }

        private void AfterFinale()
        {
            if (credits != null) credits.Play(AfterOutro);
            else AfterOutro();
        }

        private void AfterOutro()
        {
            if (!GameManager.Exists)
            {
                return;
            }

            if (!string.IsNullOrEmpty(nextScene))
            {
                GameManager.Instance.LoadLevel(nextScene);
            }
            else
            {
                GameManager.Instance.EndGame(victoryMessage, true);
            }
        }

        private void UpdateLean()
        {
            if (_mode == Mode.Stagger)
            {
                // Swaying on his feet.
                float sway = Mathf.Sin((Time.time - _modeStartedAt) * 7f) * 6f - 8f * _facing;
                visual.localRotation = Quaternion.Euler(0f, 0f, sway);
            }
            else if (_mode != Mode.Dead)
            {
                visual.localRotation = Quaternion.identity;
            }
        }

        // ---------------------------------------------------------------- helpers

        private void SetMode(Mode mode)
        {
            _mode = mode;
            _modeStartedAt = Time.time;
            _clock = 0f;
        }

        private static Sprite Frame(Sprite[] frames, int index)
        {
            if (frames == null || frames.Length == 0) return null;
            return frames[Mathf.Clamp(index, 0, frames.Length - 1) % frames.Length];
        }

        private void ShowSprite(Sprite sprite)
        {
            if (body != null && sprite != null) body.sprite = sprite;
        }

        private bool PlayerAlive() => _player != null && _playerHealth != null && _playerHealth.IsAlive;

        private float PlayerX() => _player != null ? _player.position.x : transform.position.x;

        private float PlayerFeet()
        {
            float min = float.PositiveInfinity;
            foreach (Collider2D c in _playerColliders)
            {
                if (c != null) min = Mathf.Min(min, c.bounds.min.y);
            }

            return float.IsInfinity(min) ? (_player != null ? _player.position.y : 0f) : min;
        }

        private Vector2 PlayerChest()
        {
            return new Vector2(PlayerX(), PlayerFeet() + 1.5f);
        }

        /// <summary>Player's feet minus his: positive when the player is higher.</summary>
        private float LevelDifference() => PlayerFeet() - transform.position.y;

        private bool SameLevel() => _player != null && Mathf.Abs(LevelDifference()) < sameLevelTolerance + (PlayerStanding() ? 0f : 1.4f) && LevelDifference() > -sameLevelTolerance;

        /// <summary>On a floor, not jumping or climbing: a place he can leap to.</summary>
        private bool PlayerStanding() => _playerController == null || (_playerController.IsGrounded && !_playerController.IsClimbing);

        private void FacePlayer()
        {
            if (_player == null) return;
            float dx = PlayerX() - transform.position.x;
            if (Mathf.Abs(dx) > 0.25f) SetFacing(dx > 0f ? 1 : -1);
        }

        private void SetFacing(int direction)
        {
            if (direction == 0) return;
            _facing = direction;
            Vector3 scale = visual.localScale;
            scale.x = Mathf.Abs(scale.x) * _facing;
            visual.localScale = scale;
        }

        private static void Announce(string message, float duration)
        {
            UI.CombatHUD hud = FindFirstObjectByType<UI.CombatHUD>();
            if (hud != null) hud.ShowBanner(message, duration);
        }

        private void Shake(float amplitude, float duration)
        {
            if (_camera != null) _camera.Shake(amplitude, duration);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Vector2 center = (Vector2)transform.position + new Vector2(swordHitboxOffset.x * _facing, swordHitboxOffset.y);
            Gizmos.DrawWireCube(center, swordHitboxSize);
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            Gizmos.DrawWireSphere((Vector2)transform.position + new Vector2(muzzleOffset.x * _facing, muzzleOffset.y), 0.1f);
        }
    }
}
