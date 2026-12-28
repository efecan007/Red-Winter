using System.Collections;
using DarkFantasy.CameraSystem;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;

namespace DarkFantasy.Enemies
{
    /// <summary>
    /// Lets a flying robot bomb the hero. Every few seconds (while he is near and the robot is on
    /// screen) a red target marker fades in under his feet and follows him while it locks on
    /// (the lock-on frames play through), the robot shows a bomb in its round fist, then throws it:
    /// the marker stops where he was, flashes "locked", and the bomb tumbles down in an arc onto
    /// it and blows up. Anyone standing in the blast (and not rolling) is hurt and knocked away.
    /// The robot itself can be cut down (its Health, hit box on the Enemy layer): each hit flashes
    /// it red and jolts it; at zero it stops, its jets cut out, it spins down and explodes.
    /// </summary>
    public class RobotBomber : MonoBehaviour
    {
        [Header("Robot")]
        [SerializeField] private Transform body;
        [Tooltip("The round fist, in the body's local space (flips and leans with it).")]
        [SerializeField] private Vector2 handOffset = new Vector2(-0.72f, -0.3f);

        [Header("Sprites")]
        [SerializeField] private Sprite heldBomb;
        [SerializeField] private Sprite[] bombFrames = new Sprite[0];
        [SerializeField] private Sprite[] lockOnFrames = new Sprite[0];
        [SerializeField] private Sprite blastFlash;
        [SerializeField] private Sprite[] blastFlames = new Sprite[0];

        [Header("Timing")]
        [SerializeField] private float firstDelay = 2.5f;
        [SerializeField] private float cooldownMin = 3.5f;
        [SerializeField] private float cooldownMax = 5.5f;
        [Tooltip("How long the marker follows him while locking on, before the throw.")]
        [SerializeField] private float lockOnTime = 1.2f;
        [SerializeField] private float flightTime = 0.95f;
        [SerializeField] private float arcHeight = 1.6f;

        [Header("Damage")]
        [SerializeField] private float range = 15f;
        [SerializeField] private float damage = 30f;
        [SerializeField] private float knockback = 7f;
        [SerializeField] private float blastRadius = 1.25f;

        [Header("When hit")]
        [Tooltip("How high it jets up out of reach after each hit, and for how long.")]
        [SerializeField] private float dodgeHeight = 2.2f;
        [SerializeField] private float dodgeTime = 1.1f;
        [Tooltip("Hit, it throws back at once: its next bomb comes within this many seconds.")]
        [SerializeField] private float retaliateWithin = 0.8f;

        [Header("Drawing")]
        [SerializeField] private int markerOrder = 9;
        [SerializeField] private int bombOrder = 14;
        [SerializeField] private Material material;

        private const float MarkerAppearTime = 0.4f;
        private const float BombFramesPerSecond = 14f;

        private Health _health;
        private DarkFantasy.Environment.FlyingRobot _flyer;
        private SpriteRenderer _bodyRenderer;
        private Color _bodyColor = Color.white;
        private SpriteRenderer _marker, _held, _bomb;
        private float _flashUntil;
        private bool _dead;

        private PlayerController _hero;
        private Health _heroHealth;
        private Camera _camera;
        private float _nextAttack;
        private bool _attacking;

        /// <summary>Seconds before its first bomb; set before the robot is switched on.</summary>
        public void SetFirstDelay(float seconds) => firstDelay = Mathf.Max(0f, seconds);

        private void Start()
        {
            _hero = FindFirstObjectByType<PlayerController>();
            _heroHealth = _hero != null ? _hero.GetComponentInParent<Health>() : null;
            if (_heroHealth == null && _hero != null) _heroHealth = _hero.GetComponentInChildren<Health>();
            _camera = Camera.main;
            _nextAttack = Time.time + firstDelay;

            _flyer = GetComponent<DarkFantasy.Environment.FlyingRobot>();
            if (body != null) _bodyRenderer = body.GetComponent<SpriteRenderer>();
            if (_bodyRenderer != null) _bodyColor = _bodyRenderer.color;
            _health = GetComponent<Health>();
            if (_health != null)
            {
                _health.OnDamaged.AddListener(HandleDamaged);
                _health.OnDied.AddListener(HandleDied);
            }
        }

        private void HandleDamaged(DamageInfo info)
        {
            _flashUntil = Time.time + 0.12f;
            if (_health == null || !_health.IsAlive) return;
            StartCoroutine(Jolt(info.Direction));
            if (_flyer != null) _flyer.Dodge(dodgeHeight, dodgeTime);
            _nextAttack = Mathf.Min(_nextAttack, Time.time + retaliateWithin);
        }

        /// <summary>Knocked back a little by the blow, then settles.</summary>
        private IEnumerator Jolt(Vector2 direction)
        {
            if (body == null) yield break;
            Vector3 push = new Vector3(Mathf.Sign(direction.x == 0f ? 1f : direction.x) * 0.35f, 0.12f, 0f);
            for (float t = 0f; t < 0.25f && !_dead; t += Time.deltaTime)
            {
                float k = 1f - t / 0.25f;
                body.localPosition = push * k * k + (Vector3)(Random.insideUnitCircle * 0.04f * k);
                yield return null;
            }

            if (!_dead) body.localPosition = Vector3.zero;
        }

        private void LateUpdate()
        {
            if (_bodyRenderer == null || _dead) return;
            _bodyRenderer.color = Time.time < _flashUntil ? new Color(1f, 0.45f, 0.4f, 1f) : _bodyColor;
        }

        private void HandleDied()
        {
            if (_dead) return;
            _dead = true;
            StopAllCoroutines();
            _attacking = true; // never again
            if (_marker != null) Destroy(_marker.gameObject);
            if (_held != null) Destroy(_held.gameObject);
            if (_bomb != null) Destroy(_bomb.gameObject);
            foreach (Collider2D hitBox in GetComponents<Collider2D>()) hitBox.enabled = false;
            if (_flyer != null) _flyer.enabled = false;
            EnemyController.ReportOtherKill();
            StartCoroutine(FallAndExplode());
        }

        /// <summary>Jets out, it tips over and drops, spinning, until it hits a floor (or has
        /// fallen a while), then blows up and is gone.</summary>
        private IEnumerator FallAndExplode()
        {
            if (body != null)
            {
                body.localPosition = Vector3.zero;
                foreach (SpriteRenderer part in body.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (part != _bodyRenderer) part.enabled = false;
                }
            }

            if (_bodyRenderer != null) _bodyRenderer.color = new Color(1f, 0.5f, 0.45f, 1f);
            float vy = 3f;
            float vx = Random.Range(-1.2f, 1.2f);
            float spin = (Random.value < 0.5f ? -1f : 1f) * Random.Range(220f, 320f);
            float angle = body != null ? body.localEulerAngles.z : 0f;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                if (_bodyRenderer != null) _bodyRenderer.color = Color.Lerp(new Color(1f, 0.5f, 0.45f, 1f), new Color(0.55f, 0.5f, 0.5f, 1f), t * 3f);
                vy -= 22f * Time.deltaTime;
                Vector3 step = new Vector3(vx, vy, 0f) * Time.deltaTime;
                angle += spin * Time.deltaTime;
                if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, angle);

                // Lands when its bottom (about a metre below its middle) reaches a floor.
                if (t > 0.25f && vy < 0f)
                {
                    RaycastHit2D floor = Physics2D.Raycast(transform.position, Vector2.down, 1.1f - step.y, GameLayers.Ground);
                    if (floor.collider != null)
                    {
                        transform.position = new Vector3(transform.position.x, floor.point.y + 1.1f, 0f);
                        break;
                    }
                }

                transform.position += step;
                yield return null;
            }

            Vector3 blastAt = transform.position + Vector3.down * 0.9f;
            if (_camera != null && _camera.TryGetComponent(out CameraFollow2D follow)) follow.Shake(0.3f, 0.3f);
            if (body != null) body.gameObject.SetActive(false);
            yield return BlastEffect(blastAt, 1.5f);
            Destroy(gameObject);
        }

        private void Update()
        {
            if (_attacking || _hero == null || Time.time < _nextAttack) return;
            if (!GameManager.IsGameplayActive || (_heroHealth != null && !_heroHealth.IsAlive)) return;
            if (lockOnFrames.Length == 0 || bombFrames.Length == 0) return;

            Vector3 hero = _hero.transform.position;
            if (Mathf.Abs(hero.x - transform.position.x) > range || !OnScreen(transform.position))
            {
                _nextAttack = Time.time + 0.5f;
                return;
            }

            StartCoroutine(Attack());
        }

        private bool OnScreen(Vector3 point)
        {
            if (_camera == null) return true;
            Vector3 view = _camera.WorldToViewportPoint(point);
            return view.x > 0.02f && view.x < 0.98f && view.y > 0f && view.y < 1f;
        }

        private IEnumerator Attack()
        {
            _attacking = true;

            // 1. Lock on: the marker fades and shrinks in under him and follows him.
            SpriteRenderer marker = _marker = MakeSprite("Bomb Target", lockOnFrames[0], markerOrder);
            Vector3 target = GroundUnder(_hero.transform.position);
            marker.transform.position = target;
            SpriteRenderer held = null;
            if (heldBomb != null && body != null)
            {
                held = _held = MakeSprite("Held Bomb", heldBomb, bombOrder);
                held.transform.SetParent(body, false);
                held.transform.localPosition = handOffset;
            }

            float lockOnTime = this.lockOnTime * Difficulty.RobotWarning;
            int lockFrames = Mathf.Max(1, lockOnFrames.Length - 2);
            for (float t = 0f; t < lockOnTime; t += Time.deltaTime)
            {
                if (_hero == null) break;
                target = Vector3.Lerp(target, GroundUnder(_hero.transform.position), 1f - Mathf.Exp(-10f * Time.deltaTime));
                marker.transform.position = target;
                float appear = Mathf.Clamp01(t / MarkerAppearTime);
                float ease = 1f - (1f - appear) * (1f - appear);
                marker.color = new Color(1f, 1f, 1f, ease);
                marker.transform.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, ease);
                marker.sprite = lockOnFrames[Mathf.Min(lockFrames - 1, Mathf.FloorToInt(t / lockOnTime * lockFrames))];
                if (held != null)
                {
                    float grow = Mathf.Clamp01(t / 0.3f);
                    held.transform.localScale = Vector3.one * grow;
                    // As it turns round, the bomb goes with the fist: behind it while its back shows.
                    Vector2 hand = _flyer != null ? _flyer.HandAt(handOffset) : handOffset;
                    held.transform.localPosition = hand + Vector2.up * Mathf.Sin(t * 9f) * 0.03f;
                    bool hidden = _flyer != null && _flyer.ShowsBack && _bodyRenderer != null;
                    held.sortingOrder = hidden ? _bodyRenderer.sortingOrder - 1 : bombOrder;
                }

                yield return null;
            }

            // 2. Locked: the marker stays put and flashes its last frames; the bomb is thrown.
            Vector3 from = held != null ? held.transform.position : transform.position;
            if (held != null) Destroy(held.gameObject);
            SpriteRenderer bomb = _bomb = MakeSprite("Bomb", bombFrames[0], bombOrder);
            bomb.transform.position = from;
            float clock = Random.value * bombFrames.Length;
            float apex = arcHeight;
            for (float t = 0f; t < flightTime; t += Time.deltaTime)
            {
                float u = t / flightTime;
                bomb.transform.position = Vector3.Lerp(from, target, u) + Vector3.up * apex * 4f * u * (1f - u);
                clock += Time.deltaTime * BombFramesPerSecond;
                bomb.sprite = bombFrames[Mathf.FloorToInt(clock) % bombFrames.Length];
                int last = lockOnFrames.Length - 1;
                marker.sprite = lockOnFrames[Mathf.Max(0, last - ((Mathf.FloorToInt(t * 8f) & 1)))];
                marker.transform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(t * 30f));
                yield return null;
            }

            Destroy(bomb.gameObject);
            Destroy(marker.gameObject);

            // 3. Boom.
            Explode(target);
            StartCoroutine(BlastEffect(target, 1f));
            _nextAttack = Time.time + Random.Range(cooldownMin, cooldownMax) * Difficulty.RobotWait;
            _attacking = false;
        }

        /// <summary>The floor under a point (the hero's middle): the first ground below it.</summary>
        private static Vector3 GroundUnder(Vector3 point)
        {
            RaycastHit2D hit = Physics2D.Raycast(point, Vector2.down, 30f, GameLayers.Ground);
            float y = hit.collider != null ? hit.point.y : point.y - 1.35f;
            return new Vector3(point.x, y + 0.02f, 0f);
        }

        private void Explode(Vector3 point)
        {
            Vector2 centre = (Vector2)point + Vector2.up * 0.6f;
            Collider2D[] hits = Physics2D.OverlapCircleAll(centre, blastRadius, GameLayers.Player);
            IDamageable done = null;
            foreach (Collider2D hit in hits)
            {
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target == null || target == done || !target.IsAlive) continue;
                IEvasive evasive = hit.GetComponentInParent<IEvasive>();
                if (evasive != null && evasive.IsEvading) continue;
                done = target;
                float side = Mathf.Sign(hit.bounds.center.x - point.x);
                if (side == 0f) side = 1f;
                Vector2 push = new Vector2(side, 0.6f).normalized;
                target.TakeDamage(new DamageInfo(damage, gameObject, hit.ClosestPoint(centre), push, knockback));
            }

            if (_camera != null && _camera.TryGetComponent(out CameraFollow2D follow))
            {
                follow.Shake(0.22f, 0.25f);
            }
        }

        /// <summary>A flash and a ring of flames bursting out, all fading in under half a second.</summary>
        private IEnumerator BlastEffect(Vector3 point, float size)
        {
            var root = new GameObject("Bomb Blast");
            root.transform.position = point + Vector3.up * 0.6f;
            root.transform.localScale = Vector3.one * size;
            SpriteRenderer flash = null;
            if (blastFlash != null)
            {
                flash = MakeSprite("Flash", blastFlash, bombOrder + 2);
                flash.transform.SetParent(root.transform, false);
            }

            int count = blastFlames.Length > 0 ? 9 : 0;
            var flames = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                // Mostly upward and sideways, as off a floor.
                float angle = Mathf.Lerp(-100f, 100f, i / (float)(count - 1)) + Random.Range(-8f, 8f);
                flames[i] = MakeSprite("Flame", blastFlames[i % blastFlames.Length], bombOrder + 1);
                flames[i].transform.SetParent(root.transform, false);
                // The flame sprite hangs down from its top: turn it so it points out from the centre.
                flames[i].transform.localRotation = Quaternion.Euler(0f, 0f, angle + 180f);
            }

            const float duration = 0.5f;
            float clock = 0f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float u = t / duration;
                float fade = 1f - u * u;
                if (flash != null)
                {
                    flash.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.1f, Mathf.Sqrt(u));
                    flash.color = new Color(1f, 1f, 1f, 1f - u);
                }

                clock += Time.deltaTime * 18f;
                for (int i = 0; i < count; i++)
                {
                    flames[i].sprite = blastFlames[(Mathf.FloorToInt(clock) + i) % blastFlames.Length];
                    flames[i].transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 2.3f, Mathf.Sqrt(u));
                    flames[i].color = new Color(1f, 1f, 1f, fade);
                }

                yield return null;
            }

            Destroy(root);
        }

        private SpriteRenderer MakeSprite(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            if (material != null) renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
