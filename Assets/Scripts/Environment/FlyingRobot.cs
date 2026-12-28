using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// A jetpack robot that only flies: it drifts back and forth between two x positions in the
    /// air, bobbing and leaning into its flight. At each end it turns round through the owner's
    /// turnaround drawings: its back shows, swings over to the other side, and it comes out facing
    /// the new way (to the right with its arm swinging across). Its jetpack flames (children of its
    /// body) play the thrust frames in a loop. No collider, no combat.
    /// </summary>
    public class FlyingRobot : MonoBehaviour
    {
        [SerializeField] private Transform body;
        [SerializeField] private SpriteRenderer[] flames = new SpriteRenderer[0];
        [SerializeField] private Sprite[] thrustFrames = new Sprite[0];
        [SerializeField] private float framesPerSecond = 14f;

        [Header("Flight")]
        [SerializeField] private float minX;
        [SerializeField] private float maxX = 10f;
        [SerializeField] private float speed = 1.4f;
        [SerializeField] private float bobHeight = 0.22f;
        [SerializeField] private float bobSpeed = 1.6f;
        [SerializeField] private float maxLean = 7f;
        [SerializeField] private float phase;

        [Header("Turning round (all drawn facing right)")]
        [SerializeField] private Sprite backSprite;
        [Tooltip("Coming out of a turn to the right: the arm swings across its chest.")]
        [SerializeField] private Sprite armSprite;
        [Tooltip("Where the flames sit while its back shows (one per flame, in the body's space).")]
        [SerializeField] private Vector2[] backNozzles = new Vector2[0];
        [Tooltip("The round fist in the arm drawing, in the body's space.")]
        [SerializeField] private Vector2 armHand = new Vector2(0f, 0.29f);
        [SerializeField] private float turnTime = 0.8f;

        // Parts of a turn (0..1): the front swings away, the back shows, the back swings over to
        // the other side, the front comes round again.
        private const float BackFrom = 0.14f, BackOver = 0.42f, BackTo = 0.7f;
        private const float ArmTo = 0.95f;
        private const float NarrowAtSwap = 0.9f;

        private enum Pose { Front, Back, Arm }

        private float _baseY;
        private float _t;
        private float _facing = 1f;
        private float _frameClock;
        private float _dodge, _dodgeVelocity, _dodgeHeight, _dodgeUntil;

        private SpriteRenderer _renderer;
        private Sprite _frontSprite;
        private Vector3[] _frontNozzles;
        private Pose _pose = Pose.Front;
        private float _turn = -1f; // how far through a turn (0..1), below 0 when not turning

        /// <summary>Its back is to us, so what it carries in its fist is behind it.</summary>
        public bool ShowsBack => _pose == Pose.Back;

        /// <summary>Where the fist is now, given where it usually is (the body's space).</summary>
        public Vector2 HandAt(Vector2 usual) => _pose == Pose.Arm ? armHand : usual;

        /// <summary>Shoots up out of reach for a while (after taking a hit), then drifts back down.</summary>
        public void Dodge(float height, float duration)
        {
            _dodgeHeight = height;
            _dodgeUntil = Time.time + duration;
        }

        /// <summary>Sets the flight route before the robot is switched on (a robot spawned by a wave).</summary>
        public void SetRoute(float fromX, float toX, float flightSpeed, float startPhase)
        {
            minX = Mathf.Min(fromX, toX);
            maxX = Mathf.Max(fromX, toX);
            speed = flightSpeed;
            phase = startPhase;
        }

        private void Awake()
        {
            _baseY = transform.position.y;
            // Where along its route it starts (0..1 of a there-and-back trip).
            _t = Mathf.Repeat(phase, 1f) * 2f;
            _frameClock = phase * 10f;
            _facing = _t < 1f ? 1f : -1f;

            if (body != null) _renderer = body.GetComponent<SpriteRenderer>();
            if (_renderer != null) _frontSprite = _renderer.sprite;
            _frontNozzles = new Vector3[flames.Length];
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] != null) _frontNozzles[i] = flames[i].transform.localPosition;
            }
        }

        /// <summary>Switched off (shot down): whatever it was doing, it falls front on.</summary>
        private void OnDisable()
        {
            if (_turn >= BackOver) _facing = -_facing;
            _turn = -1f;
            if (body == null || _renderer == null) return;
            Show(Pose.Front);
            body.localScale = new Vector3(_facing, 1f, 1f);
        }

        private void Update()
        {
            float span = Mathf.Max(0.01f, maxX - minX);
            float tripTime = span / Mathf.Max(0.01f, speed);
            _t = Mathf.Repeat(_t + Time.deltaTime / tripTime, 2f);

            // There and back with eased ends, so it slows to turn round.
            float leg = _t < 1f ? _t : 2f - _t;
            float eased = leg * leg * (3f - 2f * leg);
            float direction = _t < 1f ? 1f : -1f;
            float pace = 6f * leg * (1f - leg); // 0 at the ends, 1.5 mid-way

            float x = Mathf.Lerp(minX, maxX, eased);
            float dodgeTarget = Time.time < _dodgeUntil ? _dodgeHeight : 0f;
            _dodge = Mathf.SmoothDamp(_dodge, dodgeTarget, ref _dodgeVelocity, dodgeTarget > _dodge ? 0.12f : 0.45f);
            float y = _baseY + _dodge + Mathf.Sin((Time.time + phase * 7f) * bobSpeed) * bobHeight;
            transform.position = new Vector3(x, y, transform.position.z);

            if (body != null)
            {
                // It starts to turn a little early, so half the turn is done as it stops.
                float ahead = Mathf.Repeat(_t + turnTime * 0.5f / tripTime, 2f);
                body.localScale = new Vector3(TurnTowards(ahead < 1f ? 1f : -1f), 1f, 1f);
                body.localRotation = Quaternion.Euler(0f, 0f, -maxLean * pace / 1.5f * direction);
            }

            AnimateFlames();
        }

        /// <summary>Turns to face the given way over turnTime, showing the drawing for each part of
        /// the turn. Returns the body's x scale: its side, a little narrower as it swings past
        /// side-on, so the drawings run into each other.</summary>
        private float TurnTowards(float direction)
        {
            if (_turn < 0f)
            {
                if (_facing == direction) return _facing;
                _turn = 0f;
            }

            _turn += Time.deltaTime / Mathf.Max(0.05f, turnTime);
            if (_turn >= 1f)
            {
                _turn = -1f;
                _facing = -_facing;
                Show(Pose.Front);
                return _facing;
            }

            float to = -_facing;
            if (_turn < BackFrom) Show(Pose.Front);
            else if (_turn < BackTo) Show(Pose.Back);
            else Show(to > 0f && _turn < ArmTo ? Pose.Arm : Pose.Front);

            // Narrowest at each change of drawing, full width half-way between them.
            float nearest = Mathf.Min(Mathf.Abs(_turn - BackFrom), Mathf.Min(Mathf.Abs(_turn - BackOver), Mathf.Abs(_turn - BackTo)));
            float width = Mathf.SmoothStep(NarrowAtSwap, 1f, nearest / ((BackOver - BackFrom) * 0.5f));
            return (_turn < BackOver ? _facing : to) * width;
        }

        private void Show(Pose pose)
        {
            Sprite sprite = pose == Pose.Back ? backSprite : pose == Pose.Arm ? armSprite : _frontSprite;
            if (sprite == null)
            {
                pose = Pose.Front;
                sprite = _frontSprite;
            }

            if (_renderer == null || _pose == pose) return;
            _pose = pose;
            _renderer.sprite = sprite;

            // From behind, the jets are on our side of it: flames in front, at the drawn nozzles.
            bool back = pose == Pose.Back;
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null) continue;
                flames[i].transform.localPosition = back && i < backNozzles.Length ? (Vector3)backNozzles[i] : _frontNozzles[i];
                flames[i].sortingOrder = _renderer.sortingOrder + (back ? 1 : -1);
            }
        }

        private void AnimateFlames()
        {
            if (thrustFrames == null || thrustFrames.Length == 0) return;
            _frameClock += Time.deltaTime * framesPerSecond;
            for (int i = 0; i < flames.Length; i++)
            {
                if (flames[i] == null) continue;
                // Each flame a few frames apart so they do not flicker in step.
                int frame = (Mathf.FloorToInt(_frameClock) + i * 3) % thrustFrames.Length;
                flames[i].sprite = thrustFrames[frame];
            }
        }
    }
}
