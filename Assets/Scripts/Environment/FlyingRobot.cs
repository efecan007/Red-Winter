using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// A jetpack robot that only flies: it drifts back and forth between two x positions in the
    /// air, bobbing and leaning into its flight, and turns round at each end. Its jetpack flames
    /// (children of its body) play the thrust frames in a loop. No collider, no combat.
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

        private float _baseY;
        private float _t;
        private float _facing = 1f;
        private float _frameClock;
        private float _dodge, _dodgeVelocity, _dodgeHeight, _dodgeUntil;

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

            // Turn round (a quick squash through side-on) to face where it is going.
            _facing = Mathf.MoveTowards(_facing, direction, Time.deltaTime * 3f);

            if (body != null)
            {
                float flip = Mathf.Abs(_facing) < 0.05f ? 0.05f * Mathf.Sign(direction) : _facing;
                body.localScale = new Vector3(flip, 1f, 1f);
                body.localRotation = Quaternion.Euler(0f, 0f, -maxLean * pace / 1.5f * direction);
            }

            AnimateFlames();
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
