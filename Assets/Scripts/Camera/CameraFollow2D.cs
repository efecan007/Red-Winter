using UnityEngine;

namespace DarkFantasy.CameraSystem
{
    /// <summary>
    /// Smoothly follows a target with a little look-ahead in the direction of travel,
    /// and keeps the view inside the level bounds so nothing outside the map is shown.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
        [SerializeField, Min(0f)] private float smoothTime = 0.15f;

        [Header("Look-ahead")]
        [Tooltip("How far ahead of the target the camera leads when it moves horizontally.")]
        [SerializeField, Min(0f)] private float lookAheadDistance = 2f;
        [SerializeField, Min(0f)] private float lookAheadSmoothTime = 0.5f;

        [Header("Level bounds (world space)")]
        [SerializeField] private bool clampToBounds = true;
        [SerializeField] private Rect bounds = new Rect(0f, 0f, 76f, 17f);

        private Camera _camera;
        private Vector3 _velocity;
        private float _lookAhead;
        private float _lookAheadVelocity;
        private float _lastTargetX;
        private Vector3 _followPosition;
        private float _shakeAmplitude;
        private float _shakeDuration;
        private float _shakeEndsAt;

        public Transform Target
        {
            get => target;
            set
            {
                target = value;
                SnapToTarget();
            }
        }

        public Rect Bounds
        {
            get => bounds;
            set => bounds = value;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _followPosition = transform.position;
        }

        private void Start()
        {
            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                float targetVelocityX = (target.position.x - _lastTargetX) / dt;
                float wantedLookAhead = Mathf.Abs(targetVelocityX) > 0.5f ? Mathf.Sign(targetVelocityX) * lookAheadDistance : _lookAhead;
                _lookAhead = Mathf.SmoothDamp(_lookAhead, wantedLookAhead, ref _lookAheadVelocity, lookAheadSmoothTime);
            }

            _lastTargetX = target.position.x;

            Vector3 desired = Clamp(DesiredPosition());
            _followPosition = Clamp(Vector3.SmoothDamp(_followPosition, desired, ref _velocity, smoothTime));
            transform.position = _followPosition + ShakeOffset();
        }

        /// <summary>Short screen shake, e.g. on a heavy hit. Stronger calls override weaker ones.</summary>
        public void Shake(float amplitude, float duration)
        {
            if (amplitude <= 0f || duration <= 0f)
            {
                return;
            }

            if (Time.time < _shakeEndsAt && amplitude < _shakeAmplitude)
            {
                return;
            }

            _shakeAmplitude = amplitude;
            _shakeDuration = duration;
            _shakeEndsAt = Time.time + duration;
        }

        private Vector3 ShakeOffset()
        {
            float remaining = _shakeEndsAt - Time.time;
            if (remaining <= 0f)
            {
                return Vector3.zero;
            }

            float strength = _shakeAmplitude * (remaining / _shakeDuration);
            return (Vector3)(Random.insideUnitCircle * strength);
        }

        private Vector3 DesiredPosition()
        {
            return new Vector3(
                target.position.x + offset.x + _lookAhead,
                target.position.y + offset.y,
                transform.position.z);
        }

        private void SnapToTarget()
        {
            if (target == null)
            {
                return;
            }

            _lastTargetX = target.position.x;
            _lookAhead = 0f;
            _velocity = Vector3.zero;
            _followPosition = Clamp(DesiredPosition());
            transform.position = _followPosition;
        }

        private Vector3 Clamp(Vector3 position)
        {
            if (!clampToBounds || _camera == null || !_camera.orthographic)
            {
                return position;
            }

            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect;

            position.x = ClampAxis(position.x, bounds.xMin + halfWidth, bounds.xMax - halfWidth);
            position.y = ClampAxis(position.y, bounds.yMin + halfHeight, bounds.yMax - halfHeight);
            return position;
        }

        private static float ClampAxis(float value, float min, float max)
        {
            // When the view is larger than the level on this axis, centre it instead.
            return min > max ? (min + max) * 0.5f : Mathf.Clamp(value, min, max);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
