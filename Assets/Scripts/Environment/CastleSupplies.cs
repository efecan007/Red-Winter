using DarkFantasy.Combat;
using DarkFantasy.Enemies;
using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// Supplies in the castle hall: its ammo crates fill up again a while after being opened, and
    /// health hearts lie about. Once the Komutan reaches his third phase the crates refill much
    /// sooner (any opened one at once) and more hearts come out, more often.
    /// </summary>
    public class CastleSupplies : MonoBehaviour
    {
        [SerializeField] private AmmoChest[] chests = new AmmoChest[0];
        [SerializeField] private HeartPickups hearts = null;
        [SerializeField, Min(1)] private int fromPhase = 3;

        [Header("From that phase on")]
        [SerializeField, Min(1f)] private float chestRefill = 15f;
        [SerializeField, Min(1)] private int heartCount = 4;
        [SerializeField, Min(1f)] private float heartsEvery = 6f;
        [SerializeField, Min(0f)] private float heartHeal = 25f;
        [SerializeField] private string message = "CEPHANE VE CAN ARTTI!";

        private BossController _boss;
        private bool _boosted;

        public bool Boosted => _boosted;

        private void Start()
        {
            _boss = FindFirstObjectByType<BossController>();
            if (_boss != null)
            {
                _boss.PhaseChanged += HandlePhase;
                HandlePhase(_boss.Phase);
            }
        }

        private void OnDestroy()
        {
            if (_boss != null) _boss.PhaseChanged -= HandlePhase;
        }

        private void HandlePhase(int phase)
        {
            if (_boosted || phase < fromPhase) return;
            _boosted = true;
            foreach (AmmoChest chest in chests) if (chest != null) chest.SetRefillTime(chestRefill, true);
            if (hearts != null) hearts.Boost(heartCount, heartsEvery, heartHeal);
            // After his own phase banner.
            Invoke(nameof(Announce), 2.6f);
        }

        private void Announce()
        {
            UI.CombatHUD hud = FindFirstObjectByType<UI.CombatHUD>();
            if (hud != null && !string.IsNullOrEmpty(message)) hud.ShowBanner(message, 2f);
        }
    }
}
