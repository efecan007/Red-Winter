using DarkFantasy.Core;
using UnityEngine;

namespace DarkFantasy.Managers
{
    /// <summary>
    /// Background music: the menu clip while the title screen is up, the game clip from the
    /// moment play starts (also through game over), and the pause clip while the game is paused
    /// with Esc. Switching fades the old clip out, then fades the new one in (quickly around a
    /// pause); back from the pause the game clip goes on where it stopped. Restarting after game
    /// over skips the title, so the game clip starts straight away.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private AudioClip menuClip = null;
        [SerializeField] private AudioClip gameClip = null;
        [Tooltip("Plays while the game is paused (Esc). Empty: the game clip goes on.")]
        [SerializeField] private AudioClip pauseClip = null;
        [SerializeField, Min(0.01f)] private float pauseFadeTime = 0.35f;
        [Tooltip("Optional: plays while the scene opens in a cutscene; the game clip starts with play.")]
        [SerializeField] private AudioClip introClip = null;
        [Tooltip("On: the music fades out for good when the scene's boss dies.")]
        [SerializeField] private bool stopWhenBossDies = false;
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        [SerializeField, Min(0.01f)] private float fadeOutTime = 1.2f;
        [SerializeField, Min(0.01f)] private float fadeInTime = 1.5f;

        private AudioSource _source;
        private AudioClip _wanted;
        private bool _quick;
        private float _gameClipTime;
        private bool _playStarted;
        private bool _stopped;
        private Enemies.BossController _boss;
        private AudioClip _override;

        /// <summary>Plays this clip from now on whatever the state (e.g. the end credits song), fading over.</summary>
        public void PlayOverride(AudioClip clip, bool quick = false)
        {
            _override = clip;
            _stopped = false;
            _quick = quick;
            _wanted = clip;
        }

        /// <summary>Back to the usual music after <see cref="PlayOverride"/>; the game clip goes on
        /// where it stopped.</summary>
        public void ClearOverride(bool quick = false)
        {
            _override = null;
            _quick = quick;
            _wanted = ClipFor(GameManager.Exists ? GameManager.Instance.State : GameState.Playing);
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
        }

        private void Start()
        {
            if (GameManager.Exists)
            {
                GameManager.Instance.StateChanged += HandleStateChanged;
            }

            if (stopWhenBossDies)
            {
                _boss = FindFirstObjectByType<Enemies.BossController>();
                if (_boss != null) _boss.Died += HandleBossDied;
            }

            GameState state = GameManager.Exists ? GameManager.Instance.State : GameState.Playing;
            _playStarted = state == GameState.Playing;
            _wanted = ClipFor(state);
            if (_wanted != null)
            {
                _source.clip = _wanted;
                _source.volume = volume;
                _source.Play();
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Exists)
            {
                GameManager.Instance.StateChanged -= HandleStateChanged;
            }

            if (_boss != null) _boss.Died -= HandleBossDied;
        }

        private void HandleBossDied()
        {
            _stopped = true;
            _quick = false;
            _wanted = null;
        }

        private void HandleStateChanged(GameState previous, GameState current)
        {
            if (current == GameState.Playing) _playStarted = true;
            _wanted = ClipFor(current);
            _quick = previous == GameState.Paused || current == GameState.Paused;
        }

        private AudioClip ClipFor(GameState state)
        {
            if (_override != null) return _override;
            if (_stopped) return null;
            if (state == GameState.Paused && pauseClip != null) return pauseClip;
            if (state == GameState.Booting) return menuClip;
            return introClip != null && !_playStarted ? introClip : gameClip;
        }

        private void Update()
        {
            // Unscaled, so fades still run while the game is paused.
            float dt = Time.unscaledDeltaTime;

            float fadeOut = _quick ? pauseFadeTime : fadeOutTime;
            float fadeIn = _quick ? pauseFadeTime : fadeInTime;
            if (_source.clip != _wanted)
            {
                if (_source.isPlaying && _source.volume > 0f)
                {
                    _source.volume = Mathf.MoveTowards(_source.volume, 0f, volume * dt / fadeOut);
                    return;
                }

                // Remember where the game music was, so it goes on from there after the pause.
                if (_source.clip == gameClip && _source.clip != null) _gameClipTime = _source.time;
                _source.Stop();
                _source.clip = _wanted;
                _source.volume = 0f;
                if (_wanted != null)
                {
                    _source.time = _wanted == gameClip ? Mathf.Clamp(_gameClipTime, 0f, Mathf.Max(0f, _wanted.length - 0.1f)) : 0f;
                    _source.Play();
                }

                return;
            }

            if (_source.clip != null && _source.volume < volume)
            {
                _source.volume = Mathf.MoveTowards(_source.volume, volume, volume * dt / fadeIn);
            }
        }
    }
}
