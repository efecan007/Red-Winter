using System;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// The rifle from the man in the factory. Holding U takes it off the back and fires full-auto
    /// at the soldiers; letting go stops firing and puts it back, so the sword is in hand again.
    /// It comes with 40 rounds and there is no reloading: when they are spent it stays on his back
    /// (<see cref="WeaponInventory"/> keeps the count). Shown with the drawn frames of the owner's
    /// sheet: draw and fire (muzzle flash).
    /// The hero stands his ground while it is out but can turn round.
    /// </summary>
    public class PlayerRifle : MonoBehaviour
    {
        private enum Phase { Away, Drawing, Ready, PuttingAway }

        [Header("Frames (one sheet, 8 per row: draw, fire, magazine change - the last row is unused)")]
        [SerializeField] private Sprite[] frames = new Sprite[0];
        [SerializeField] private int[] drawSequence = { 0, 1, 2, 3, 4, 5, 6, 7 };
        [SerializeField] private int aimFrame = 8;
        [SerializeField] private int[] fireSequence = { 9, 10, 11, 12, 13 };
        [SerializeField] private int[] afterFireSequence = { 14, 15 };

        [Header("Timing")]
        [SerializeField, Min(0.05f)] private float drawTime = 0.38f;
        [SerializeField, Min(0.05f)] private float putAwayTime = 0.26f;
        [Tooltip("Rounds per second.")]
        [SerializeField, Min(1f)] private float fireRate = 11f;
        [Tooltip("How long the smoking barrel shows after a burst before he aims again.")]
        [SerializeField, Min(0f)] private float afterFireTime = 0.3f;

        [Header("Shots")]
        [SerializeField] private Bullet bulletPrefab = null;
        [SerializeField, Min(0f)] private float damage = 12f;
        [SerializeField, Min(0f)] private float knockback = 1.5f;
        [SerializeField, Min(1f)] private float bulletSpeed = 34f;
        [Tooltip("Random up/down spread of each shot, in degrees.")]
        [SerializeField, Min(0f)] private float spread = 1.5f;
        [Tooltip("Muzzle in the aim frame, from the feet, facing right (units).")]
        [SerializeField] private Vector2 muzzle = new Vector2(1.38f, 1.75f);
        [SerializeField] private Transform visual = null;
        [Tooltip("The rifle picture, for the ammo counter in the HUD.")]
        [SerializeField] private Sprite icon = null;
        [Tooltip("How far each shot pushes the picture back (units).")]
        [SerializeField, Min(0f)] private float recoil = 0.05f;

        private PlayerController _controller;
        private PlayerCombat _combat;
        private PlayerRoll _roll;
        private PlayerShield _shield;
        private IPlayerInput _input;
        private Phase _phase = Phase.Away;
        private float _clock;          // time into the current phase
        private float _nextShotAt;
        private float _lastShotAt = float.NegativeInfinity;
        private int _shots;
        private bool _lockedMovement;

        /// <summary>Fired on every shot.</summary>
        public event Action AmmoChanged;

        public Sprite Icon => icon;
        public int Ammo => WeaponInventory.RifleAmmo;
        public int MagazineSize => WeaponInventory.RifleRounds;
        /// <summary>True while the rifle is in his hands (drawing, firing, putting away).</summary>
        public bool IsOut => _phase != Phase.Away;
        /// <summary>The drawn frame to show instead of the normal body picture, or null.</summary>
        public Sprite BodyOverride { get; private set; }
        /// <summary>How far the picture is pushed back by the last shot (units).</summary>
        public float Kick => Mathf.Max(0f, 1f - (Time.time - _lastShotAt) / 0.07f) * recoil;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            _roll = GetComponent<PlayerRoll>();
            _shield = GetComponent<PlayerShield>();
            _input = GetComponent<IPlayerInput>();
        }

        private void Update()
        {
            if (_combat != null && _combat.IsDead)
            {
                if (IsOut) SetPhase(Phase.Away);
                return;
            }

            bool active = GameManager.IsGameplayActive;
            bool held = active && _input != null && _input.FireHeld;
            bool owned = WeaponInventory.HasRifle && frames != null && frames.Length > 0;
            bool loaded = owned && WeaponInventory.RifleAmmo > 0;

            if (!active)
            {
                // Cutscenes, pause: nothing moves on, but nothing is lost either.
                return;
            }

            _clock += Time.deltaTime;
            switch (_phase)
            {
                case Phase.Away:
                    // Out of rounds: it stays on his back.
                    if (loaded && held && CanTakeOut())
                    {
                        SetPhase(Phase.Drawing);
                    }
                    break;

                case Phase.Drawing:
                    if (_clock >= drawTime)
                    {
                        SetPhase(held && loaded ? Phase.Ready : Phase.PuttingAway);
                    }
                    break;

                case Phase.Ready:
                    if (held && loaded)
                    {
                        TickFiring();
                    }
                    else if (!held || Time.time - _lastShotAt > afterFireTime + 0.15f)
                    {
                        // Let go, or the last round is gone (after the smoking barrel): put it away.
                        SetPhase(Phase.PuttingAway);
                    }
                    break;

                case Phase.PuttingAway:
                    if (held && loaded)
                    {
                        // Changed his mind: draw again from where the put-away got to.
                        float k = 1f - Mathf.Clamp01(_clock / putAwayTime);
                        SetPhase(Phase.Drawing);
                        _clock = k * drawTime;
                    }
                    else if (_clock >= putAwayTime)
                    {
                        SetPhase(Phase.Away);
                    }
                    break;
            }

            if (IsOut)
            {
                // Feet planted while the rifle is out; he can still turn round.
                _controller.MovementLocked = true;
                _lockedMovement = true;
                float move = _input != null ? _input.Move : 0f;
                if (Mathf.Abs(move) > 0.5f)
                {
                    _controller.SetFacing(move > 0f ? 1 : -1);
                }
            }

            BodyOverride = PickFrame();
        }

        private bool CanTakeOut()
        {
            return _controller != null && !_controller.IsClimbing && _controller.IsGrounded
                   && (_combat == null || (!_combat.IsAttacking && !_combat.IsHurt))
                   && (_roll == null || !_roll.IsRolling)
                   && (_shield == null || !_shield.IsBlocking);
        }

        private void SetPhase(Phase phase)
        {
            _phase = phase;
            _clock = 0f;
            if (phase == Phase.Ready)
            {
                _nextShotAt = Mathf.Max(_nextShotAt, Time.time);
            }

            if (phase == Phase.Away)
            {
                BodyOverride = null;
                if (_lockedMovement && _controller != null)
                {
                    _controller.MovementLocked = false;
                }

                _lockedMovement = false;
            }
        }

        private void TickFiring()
        {
            while (Time.time >= _nextShotAt && WeaponInventory.RifleAmmo > 0)
            {
                Shoot();
                _nextShotAt = Mathf.Max(_nextShotAt, Time.time - 0.05f) + 1f / fireRate;
            }
        }

        private void Shoot()
        {
            if (!WeaponInventory.TakeRound()) return;
            _shots++;
            _lastShotAt = Time.time;
            AmmoChanged?.Invoke();

            if (bulletPrefab == null)
            {
                return;
            }

            int facing = _controller != null ? _controller.Facing : 1;
            Vector2 from = MuzzlePosition(facing);
            float angle = UnityEngine.Random.Range(-spread, spread) * Mathf.Deg2Rad;
            var direction = new Vector2(facing * Mathf.Cos(angle), Mathf.Sin(angle));
            Bullet bullet = Instantiate(bulletPrefab, from, Quaternion.identity);
            bullet.SetSpeed(bulletSpeed);
            bullet.Launch(direction, damage, knockback, gameObject, GameLayers.Enemy, GameLayers.Ground);
        }

        public Vector2 MuzzlePosition(int facing)
        {
            Vector3 feet = visual != null ? visual.position : transform.position;
            float size = visual != null ? Mathf.Abs(visual.lossyScale.y) : 1f;
            return new Vector2(feet.x + muzzle.x * size * facing, feet.y + muzzle.y * size);
        }

        private Sprite PickFrame()
        {
            switch (_phase)
            {
                case Phase.Drawing:
                    return Frame(drawSequence, _clock / drawTime);
                case Phase.PuttingAway:
                    return Frame(drawSequence, 1f - _clock / putAwayTime);
                case Phase.Ready:
                    float sinceShot = Time.time - _lastShotAt;
                    if (sinceShot < 1.5f / fireRate)
                    {
                        // A new flash for every round.
                        return Get(fireSequence[(_shots - 1 + fireSequence.Length) % fireSequence.Length]);
                    }

                    if (sinceShot < 1.5f / fireRate + afterFireTime)
                    {
                        return Frame(afterFireSequence, (sinceShot - 1.5f / fireRate) / afterFireTime);
                    }

                    return Get(aimFrame);
                default:
                    return null;
            }
        }

        private Sprite Frame(int[] sequence, float progress)
        {
            if (sequence == null || sequence.Length == 0) return null;
            int i = Mathf.Clamp(Mathf.FloorToInt(progress * sequence.Length), 0, sequence.Length - 1);
            return Get(sequence[i]);
        }

        private Sprite Get(int index)
        {
            return frames != null && index >= 0 && index < frames.Length ? frames[index] : null;
        }

        private void OnDisable()
        {
            if (IsOut) SetPhase(Phase.Away);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            Gizmos.DrawWireSphere(MuzzlePosition(1), 0.1f);
        }
    }
}
