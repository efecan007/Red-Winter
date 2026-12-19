using UnityEngine;

namespace DarkFantasy.Enemies
{
    /// <summary>
    /// Lightweight animation for sprite art without an Animator: plays walk frames while moving
    /// (or bobs a single still sprite), kicks back when firing, leans when hit and falls onto
    /// its back when killed. Put it on the visual object (pivot at the feet); facing comes from
    /// its x scale.
    /// </summary>
    public class SpriteRig : MonoBehaviour
    {
        [Header("Frames (optional)")]
        [SerializeField] private SpriteRenderer target = null;
        [Tooltip("Standing pose, also used while shooting.")]
        [SerializeField] private Sprite idleSprite = null;
        [SerializeField] private Sprite[] walkFrames = new Sprite[0];
        [Tooltip("Walk frames per second at full speed.")]
        [SerializeField, Min(1f)] private float framesPerSecond = 11f;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float bobHeight = 0.08f;
        [SerializeField, Min(0f)] private float stepsPerSecond = 4.5f;
        [SerializeField, Min(0f)] private float recoilDistance = 0.18f;
        [SerializeField, Min(0.01f)] private float recoilTime = 0.14f;
        [SerializeField] private float hurtLean = 10f;
        [SerializeField, Min(0.01f)] private float hurtTime = 0.3f;
        [SerializeField, Min(0.01f)] private float fallTime = 0.4f;

        private Vector3 _basePosition;
        private float _moving;
        private float _phase;
        private float _recoilAt = float.NegativeInfinity;
        private float _hurtAt = float.NegativeInfinity;
        private float _diedAt = float.NegativeInfinity;
        private float _fallDirection;
        private float _frameClock;

        private bool HasFrames => target != null && walkFrames != null && walkFrames.Length > 0;

        private float Facing => transform.localScale.x >= 0f ? 1f : -1f;

        private void Awake()
        {
            _basePosition = transform.localPosition;
            if (target == null) target = GetComponent<SpriteRenderer>();
            if (idleSprite == null && target != null) idleSprite = target.sprite;
        }

        /// <summary>0 = standing, 1 = full speed.</summary>
        public void SetMoving(float amount) => _moving = Mathf.Clamp01(amount);
        public void Recoil() => _recoilAt = Time.time;
        public void Hurt() => _hurtAt = Time.time;

        public void Die()
        {
            _diedAt = Time.time;
            // Falls backwards, away from where it was looking.
            _fallDirection = Facing;
        }

        private void LateUpdate()
        {
            Vector3 position = _basePosition;
            float angle = 0f;

            if (!float.IsNegativeInfinity(_diedAt))
            {
                float k = Mathf.Clamp01((Time.time - _diedAt) / fallTime);
                angle = 90f * _fallDirection * k * k;
            }
            else
            {
                if (HasFrames)
                {
                    UpdateFrames();
                }
                else
                {
                    _phase += Time.deltaTime * stepsPerSecond * Mathf.PI * _moving;
                    position.y += Mathf.Abs(Mathf.Sin(_phase)) * bobHeight * _moving;
                }

                float recoil = (Time.time - _recoilAt) / recoilTime;
                if (recoil < 1f)
                {
                    position.x -= recoilDistance * (1f - recoil) * Facing;
                }

                float hurt = (Time.time - _hurtAt) / hurtTime;
                if (hurt < 1f)
                {
                    angle = hurtLean * (1f - hurt) * Facing;
                }
            }

            transform.localPosition = position;
            transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void UpdateFrames()
        {
            if (_moving < 0.05f)
            {
                _frameClock = 0f;
                if (idleSprite != null) target.sprite = idleSprite;
                return;
            }

            // Steps speed up with movement, but never slow to a crawl.
            _frameClock += Time.deltaTime * framesPerSecond * Mathf.Max(_moving, 0.45f);
            target.sprite = walkFrames[(int)_frameClock % walkFrames.Length];
        }
    }
}
