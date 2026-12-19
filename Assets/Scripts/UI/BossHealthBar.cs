using DarkFantasy.Enemies;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// The Komutan's health bar: hidden until the fight starts, then fades in. Red fill with a
    /// trailing "damage taken" segment, the HP numbers and percentage, the gold stagger meter
    /// and the phase plate. Fills are Images of type Filled (horizontal, from the left).
    /// </summary>
    public class BossHealthBar : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group = null;
        [SerializeField] private Image fill = null;
        [SerializeField] private Image trail = null;
        [SerializeField] private Image stagger = null;
        [SerializeField] private Text hpLabel = null;
        [SerializeField] private Text percentLabel = null;
        [SerializeField] private Text phaseLabel = null;
        [SerializeField, Min(0.01f)] private float fadeTime = 0.6f;
        [SerializeField, Min(0.01f)] private float trailSpeed = 0.35f;
        [SerializeField] private Color staggerFull = new Color(1f, 0.95f, 0.6f);

        private BossController _boss;
        private float _alpha;
        private float _trail = 1f;
        private float _shownHealth = 1f;
        private float _hitPulse;
        private Color _staggerBase = Color.white;

        private void Start()
        {
            _boss = BossController.Active != null ? BossController.Active : FindFirstObjectByType<BossController>();
            if (stagger != null) _staggerBase = stagger.color;
            if (_boss == null)
            {
                gameObject.SetActive(false);
                return;
            }

            _boss.Health.OnDamaged.AddListener(_ => _hitPulse = 1f);
            if (group != null) group.alpha = 0f;
            Refresh(true);
        }

        private void Update()
        {
            if (_boss == null)
            {
                return;
            }

            bool show = _boss.FightActive;
            _alpha = Mathf.MoveTowards(_alpha, show ? 1f : 0f, Time.unscaledDeltaTime / fadeTime);
            if (group != null) group.alpha = _alpha;
            Refresh(false);
        }

        private void Refresh(bool instant)
        {
            float health = _boss.Health.Normalized;
            // The red bar glides down quickly; the pale trail follows slowly so each hit reads.
            _shownHealth = instant ? health : Mathf.MoveTowards(_shownHealth, health, 2f * Time.unscaledDeltaTime);
            _trail = instant || _trail < _shownHealth ? _shownHealth : Mathf.MoveTowards(_trail, _shownHealth, trailSpeed * Time.unscaledDeltaTime);

            if (fill != null)
            {
                fill.fillAmount = _shownHealth;
                _hitPulse = Mathf.MoveTowards(_hitPulse, 0f, Time.unscaledDeltaTime * 6f);
                fill.color = Color.Lerp(Color.white, new Color(1f, 0.85f, 0.85f), _hitPulse);
            }

            if (trail != null) trail.fillAmount = _trail;

            if (stagger != null)
            {
                stagger.fillAmount = _boss.Stagger01;
                // Flashes while he reels: the moment to hit hard.
                stagger.color = _boss.IsStaggered && Mathf.FloorToInt(Time.time * 8f) % 2 == 0 ? staggerFull : _staggerBase;
            }

            int max = Mathf.RoundToInt(_boss.Health.Max);
            int current = Mathf.CeilToInt(_boss.Health.Current);
            if (hpLabel != null) hpLabel.text = $"<color=#E8452E>HP</color> {current} / {max}";
            if (percentLabel != null) percentLabel.text = Mathf.CeilToInt(health * 100f) + "%";
            if (phaseLabel != null) phaseLabel.text = "EVRE " + _boss.Phase;
        }
    }
}
