using DarkFantasy.Combat;
using DarkFantasy.Enemies;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// Player health bar with a trailing "damage taken" segment, a second bar for how much of
    /// the current wave is cleared, a total kill counter, the wave / enemies-left counter and a
    /// centre banner for wave announcements. Bars are RectTransforms scaled horizontally.
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        [SerializeField] private RectTransform healthFill = null;
        [SerializeField] private RectTransform damageTrail = null;
        [Tooltip("Optional: fills as the current wave's enemies die.")]
        [SerializeField] private RectTransform waveFill = null;
        [SerializeField] private Text enemiesLabel = null;
        [Tooltip("Optional: total enemies killed this run, shown as x12.")]
        [SerializeField] private Text killsLabel = null;
        [SerializeField] private Text bannerLabel = null;
        [SerializeField, Min(0.1f)] private float trailSpeed = 0.8f;
        [SerializeField, Min(0.01f)] private float bannerFadeTime = 0.35f;

        private Health _playerHealth;
        private CombatDirector _director;
        private float _trail = 1f;
        private float _waveShown;
        private int _kills;
        private float _bannerShownAt = float.NegativeInfinity;
        private float _bannerDuration;
        private PlayerRifle _rifle;
        private Text _ammoLabel;
        private Image _ammoIcon;

        private void Awake()
        {
            // Subscribe early: the director may announce wave 1 before this object is shown.
            _director = FindFirstObjectByType<CombatDirector>();
            if (_director != null)
            {
                _director.ProgressChanged += UpdateCounter;
                _director.Announced += ShowBanner;
            }

            PlayerCombat player = FindFirstObjectByType<PlayerCombat>();
            if (player != null)
            {
                _playerHealth = player.GetComponent<Health>();
            }

            if (bannerLabel != null)
            {
                bannerLabel.text = string.Empty;
            }

            EnemyController.AnyDied += HandleEnemyDied;
            UpdateKills();
            CreateAmmoRow(player);
            LevelMap.AddTo(transform);
        }

        /// <summary>Under the kill count: the rifle and the rounds left in its magazine (once he has it).</summary>
        private void CreateAmmoRow(PlayerCombat player)
        {
            _rifle = player != null ? player.GetComponent<PlayerRifle>() : null;
            if (_rifle == null || killsLabel == null)
            {
                return;
            }

            var labelRect = (RectTransform)killsLabel.transform;
            _ammoLabel = Instantiate(killsLabel, labelRect.parent);
            _ammoLabel.name = "Ammo";
            var ammoRect = (RectTransform)_ammoLabel.transform;
            ammoRect.anchoredPosition = labelRect.anchoredPosition + new Vector2(14f, -16f);

            if (_rifle.Icon != null)
            {
                var iconObject = new GameObject("Ammo Icon", typeof(RectTransform));
                iconObject.transform.SetParent(labelRect.parent, false);
                var icon = (RectTransform)iconObject.transform;
                icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0f, 1f);
                icon.sizeDelta = new Vector2(30f, 10f);
                icon.anchoredPosition = labelRect.anchoredPosition + new Vector2(-18f, -15f);
                _ammoIcon = iconObject.AddComponent<Image>();
                _ammoIcon.sprite = _rifle.Icon;
                _ammoIcon.preserveAspect = true;
                _ammoIcon.raycastTarget = false;
            }

            UpdateAmmo();
        }

        private void UpdateAmmo()
        {
            if (_ammoLabel == null)
            {
                return;
            }

            bool owned = DarkFantasy.Core.WeaponInventory.HasRifle;
            _ammoLabel.enabled = owned;
            if (_ammoIcon != null) _ammoIcon.enabled = owned;
            if (!owned)
            {
                return;
            }

            // Over the 40 of a full rifle (ammo crates): just the count.
            _ammoLabel.text = _rifle.Ammo > _rifle.MagazineSize ? $"{_rifle.Ammo:00}" : $"{_rifle.Ammo:00}/{_rifle.MagazineSize}";
            _ammoLabel.color = _rifle.Ammo <= _rifle.MagazineSize / 5 ? new Color(1f, 0.45f, 0.35f) : killsLabel.color;
        }

        private void OnEnable()
        {
            UpdateCounter();
        }

        private void OnDestroy()
        {
            EnemyController.AnyDied -= HandleEnemyDied;

            if (_director != null)
            {
                _director.ProgressChanged -= UpdateCounter;
                _director.Announced -= ShowBanner;
            }
        }

        private void Update()
        {
            UpdateHealth();
            UpdateAmmo();
            UpdateWaveBar();
            UpdateBanner();
        }

        private void UpdateHealth()
        {
            if (_playerHealth == null)
            {
                return;
            }

            float shown = _playerHealth.Normalized;
            // The trail lags behind so the size of each hit is readable; it snaps up on heals.
            _trail = _trail > shown ? Mathf.MoveTowards(_trail, shown, trailSpeed * Time.unscaledDeltaTime) : shown;

            SetWidth(healthFill, shown);
            SetWidth(damageTrail, _trail);
        }

        private void UpdateWaveBar()
        {
            if (waveFill == null)
            {
                return;
            }

            float target = _director != null && _director.EnemiesInWave > 0
                ? 1f - (float)_director.EnemiesLeftInWave / _director.EnemiesInWave
                : 0f;
            // Glide rather than jump, and snap back to empty when a new wave starts.
            _waveShown = target < _waveShown ? target : Mathf.MoveTowards(_waveShown, target, 2f * Time.unscaledDeltaTime);
            SetWidth(waveFill, _waveShown);
        }

        private void HandleEnemyDied(EnemyController enemy)
        {
            _kills++;
            DarkFantasy.Core.LevelProgress.RecordKill(_kills);
            UpdateKills();
        }

        private void UpdateKills()
        {
            if (killsLabel != null)
            {
                killsLabel.text = "x" + _kills;
            }
        }

        private void UpdateBanner()
        {
            if (bannerLabel == null)
            {
                return;
            }

            float age = Time.time - _bannerShownAt;
            float alpha = age < _bannerDuration
                ? Mathf.Clamp01(Mathf.Min(age, _bannerDuration - age) / bannerFadeTime)
                : 0f;

            Color color = bannerLabel.color;
            color.a = alpha;
            bannerLabel.color = color;
        }

        private static void SetWidth(RectTransform bar, float fraction)
        {
            if (bar != null)
            {
                bar.localScale = new Vector3(Mathf.Clamp01(fraction), 1f, 1f);
            }
        }

        private void UpdateCounter()
        {
            if (enemiesLabel == null)
            {
                return;
            }

            if (_director == null || _director.CurrentWave == 0)
            {
                enemiesLabel.text = string.Empty;
                return;
            }

            enemiesLabel.text = $"DALGA: {_director.CurrentWave}/{_director.WaveCount}\n" +
                                $"DÜŞMAN: {_director.EnemiesLeftInWave:00}/{_director.EnemiesInWave:00}";
        }

        /// <summary>Shows a centre-screen message, e.g. from the boss.</summary>
        public void ShowBanner(string message, float duration)
        {
            if (bannerLabel == null)
            {
                return;
            }

            bannerLabel.text = message;
            _bannerShownAt = Time.time;
            _bannerDuration = Mathf.Max(duration, bannerFadeTime * 2f);
        }
    }
}
