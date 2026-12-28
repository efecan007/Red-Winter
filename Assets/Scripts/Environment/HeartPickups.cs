using System.Collections.Generic;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Player;
using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// Health hearts lying around the map. A few are out at a time on some of the given spots;
    /// every <see cref="relocateEvery"/> seconds they all move to other spots (and the picked-up
    /// ones come back). Touching one heals the player a little, unless their health is full.
    /// </summary>
    public class HeartPickups : MonoBehaviour
    {
        [SerializeField] private Sprite heartSprite = null;
        [Tooltip("Where a heart may appear: the point on the floor under it, in world units.")]
        [SerializeField] private Vector2[] spots = new Vector2[0];
        [SerializeField, Min(1)] private int activeCount = 3;
        [SerializeField, Min(1f)] private float relocateEvery = 12f;
        [SerializeField, Min(0f)] private float healAmount = 20f;
        [SerializeField, Min(0.1f)] private float pickupRadius = 0.55f;
        [Tooltip("Height of the heart's centre above the floor.")]
        [SerializeField] private float hoverHeight = 0.7f;
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float bobSpeed = 2.6f;
        [Tooltip("The last seconds before a move, when the hearts blink.")]
        [SerializeField] private float warnTime = 2f;
        [SerializeField] private int sortingOrder = 8;

        private sealed class Heart
        {
            public Transform Root;
            public SpriteRenderer Body;
            public SpriteRenderer Glow;
            public int Spot = -1;
            public bool Out;
            public float ShownAt;
            public float TakenAt = -1f;
        }

        private readonly List<Heart> _hearts = new List<Heart>();
        private readonly List<int> _free = new List<int>();
        private float _timer;
        private float Every => relocateEvery * Difficulty.HeartWait;
        private Health _playerHealth;
        private Collider2D _playerCollider;
        private static Sprite _glowSprite;

        public float TimeToMove => Mathf.Max(0f, Every - _timer);
        public int HeartsOut { get { int n = 0; foreach (Heart h in _hearts) if (h.Out) n++; return n; } }

        /// <summary>World positions of the hearts waiting to be picked up.</summary>
        public IEnumerable<Vector2> OutPositions()
        {
            foreach (Heart h in _hearts)
            {
                if (h.Out) yield return SpotCentre(h.Spot);
            }
        }

        private void Start()
        {
            PlayerCombat player = FindFirstObjectByType<PlayerCombat>();
            if (player != null)
            {
                _playerHealth = player.GetComponent<Health>();
                _playerCollider = player.GetComponent<Collider2D>();
            }

            int count = Mathf.Min(activeCount, spots.Length);
            for (int i = 0; i < count; i++)
            {
                _hearts.Add(CreateHeart(i));
            }

            Relocate();
        }

        private Heart CreateHeart(int index)
        {
            var root = new GameObject("Heart " + (index + 1)).transform;
            root.SetParent(transform, false);

            var glow = new GameObject("Glow").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(root, false);
            glow.sprite = GlowSprite();
            glow.color = new Color(1f, 0.35f, 0.25f, 0.45f);
            glow.sortingOrder = sortingOrder - 1;
            glow.transform.localScale = Vector3.one * 1.5f;

            var body = new GameObject("Body").AddComponent<SpriteRenderer>();
            body.transform.SetParent(root, false);
            body.sprite = heartSprite;
            body.sortingOrder = sortingOrder;

            return new Heart { Root = root, Body = body, Glow = glow };
        }

        /// <summary>Every heart goes to a new spot, away from where the hearts were.</summary>
        public void Relocate()
        {
            _timer = 0f;
            var old = new HashSet<int>();
            foreach (Heart h in _hearts) old.Add(h.Spot);

            _free.Clear();
            for (int i = 0; i < spots.Length; i++)
            {
                if (!old.Contains(i)) _free.Add(i);
            }

            // Too few fresh spots: allow the old ones too.
            if (_free.Count < _hearts.Count)
            {
                _free.Clear();
                for (int i = 0; i < spots.Length; i++) _free.Add(i);
            }

            foreach (Heart h in _hearts)
            {
                int pick = Random.Range(0, _free.Count);
                h.Spot = _free[pick];
                _free.RemoveAt(pick);
                h.Out = true;
                h.ShownAt = Time.time;
                h.TakenAt = -1f;
                h.Root.gameObject.SetActive(true);
                h.Root.position = SpotCentre(h.Spot);
            }
        }

        /// <summary>More hearts, moving (and coming back) more often, each healing this much.</summary>
        public void Boost(int count, float every, float heal)
        {
            relocateEvery = Mathf.Max(1f, every);
            healAmount = heal;
            int target = Mathf.Min(count, spots.Length);
            while (_hearts.Count < target) _hearts.Add(CreateHeart(_hearts.Count));
            foreach (Heart h in _hearts) h.Spot = -1;
            Relocate();
        }

        private Vector2 SpotCentre(int spot) => spots[spot] + Vector2.up * hoverHeight;

        private void Update()
        {
            _timer += Time.deltaTime;
            if (_timer >= Every)
            {
                Relocate();
            }

            bool warn = Every - _timer < warnTime;
            foreach (Heart h in _hearts)
            {
                Animate(h, warn);
                if (h.Out && Touching(h))
                {
                    Take(h);
                }
            }
        }

        private void Animate(Heart h, bool warn)
        {
            if (h.TakenAt >= 0f)
            {
                // Picked up: swell and fade away.
                float t = (Time.time - h.TakenAt) / 0.3f;
                if (t >= 1f)
                {
                    h.Root.gameObject.SetActive(false);
                    return;
                }

                h.Root.localScale = Vector3.one * (1f + 0.8f * t);
                SetAlpha(h, 1f - t);
                h.Root.position += Vector3.up * Time.deltaTime * 1.5f;
                return;
            }

            if (!h.Out) return;

            float since = Time.time - h.ShownAt;
            float pop = Mathf.Clamp01(since / 0.25f);
            float scale = pop < 1f ? Mathf.Sin(pop * Mathf.PI * 0.5f) * 1.15f : 1f + 0.06f * Mathf.Sin(Time.time * 5f);
            h.Root.localScale = Vector3.one * scale;
            Vector2 centre = SpotCentre(h.Spot);
            h.Root.position = new Vector3(centre.x, centre.y + Mathf.Sin((Time.time + h.Spot) * bobSpeed) * bobHeight, 0f);

            float alpha = warn ? (Mathf.Repeat(Time.time * 6f, 1f) < 0.5f ? 1f : 0.25f) : 1f;
            SetAlpha(h, alpha);
            Color glow = h.Glow.color;
            glow.a = alpha * (0.35f + 0.15f * Mathf.Sin(Time.time * 4f));
            h.Glow.color = glow;
        }

        private static void SetAlpha(Heart h, float alpha)
        {
            Color c = h.Body.color;
            c.a = alpha;
            h.Body.color = c;
            Color g = h.Glow.color;
            g.a = alpha * 0.45f;
            h.Glow.color = g;
        }

        private bool Touching(Heart h)
        {
            if (_playerHealth == null || _playerCollider == null || !_playerHealth.IsAlive)
            {
                return false;
            }

            // A full-health player leaves the heart for later.
            if (_playerHealth.Current >= _playerHealth.Max)
            {
                return false;
            }

            Vector2 centre = SpotCentre(h.Spot);
            Vector2 closest = _playerCollider.ClosestPoint(centre);
            return (closest - centre).sqrMagnitude <= pickupRadius * pickupRadius;
        }

        private void Take(Heart h)
        {
            h.Out = false;
            h.TakenAt = Time.time;
            _playerHealth.Heal(healAmount * Difficulty.Healing);
        }

        /// <summary>A soft round light, made once in code.</summary>
        private static Sprite GlowSprite()
        {
            if (_glowSprite != null) return _glowSprite;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            _glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
            return _glowSprite;
        }
    }
}
