using UnityEngine;

namespace DarkFantasy.Combat
{
    /// <summary>
    /// Sprite feedback for taking hits: a short bright flash, and optional blinking while
    /// invulnerable. Works on top of whatever tint the sprite already has.
    /// </summary>
    public class HitFlash : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer target;
        [SerializeField] private Color flashColor = new Color(1f, 0.55f, 0.5f, 1f);
        [SerializeField, Min(0f)] private float flashDuration = 0.1f;
        [SerializeField, Min(0.02f)] private float blinkInterval = 0.08f;

        private Color _baseColor = Color.white;
        private float _flashUntil;
        private float _blinkUntil;
        private float _fadeStartedAt = float.NegativeInfinity;
        private float _fadeDuration = 1f;

        private void Awake()
        {
            if (target == null)
            {
                target = GetComponentInChildren<SpriteRenderer>();
            }

            if (target != null)
            {
                _baseColor = target.color;
            }
        }

        public void Flash()
        {
            _flashUntil = Time.time + flashDuration;
        }

        public void Blink(float duration)
        {
            _blinkUntil = Time.time + duration;
        }

        /// <summary>Fades the sprite in from invisible, e.g. when spawning.</summary>
        public void FadeIn(float duration)
        {
            _fadeStartedAt = Time.time;
            _fadeDuration = Mathf.Max(0.01f, duration);
        }

        /// <summary>Changes the resting tint (e.g. a boss glowing red with rage).</summary>
        public void SetBaseColor(Color color)
        {
            _baseColor = color;
        }

        public void StopAll()
        {
            _flashUntil = 0f;
            _blinkUntil = 0f;
            if (target != null)
            {
                target.color = _baseColor;
            }
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            // The flash replaces the tint, so tinted enemies light up to their true colours.
            Color color = Time.time < _flashUntil ? flashColor : _baseColor;

            if (Time.time < _blinkUntil && Mathf.FloorToInt(Time.time / blinkInterval) % 2 == 0)
            {
                color.a *= 0.35f;
            }

            float fade = (Time.time - _fadeStartedAt) / _fadeDuration;
            if (fade < 1f)
            {
                color.a *= Mathf.Clamp01(fade);
            }

            target.color = color;
        }
    }
}
