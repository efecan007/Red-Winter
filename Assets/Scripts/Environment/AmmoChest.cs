using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// An ammo crate painted in the scene (this object stands at its foot). Walking up to it shows
    /// "E: AÇ"; E opens it: a pack of rounds pops up out of it with "+20 MERMİ" beside it, and the
    /// rounds go into the rifle. Once per visit (see <see cref="SceneVisitFlags"/>).
    /// </summary>
    public class AmmoChest : MonoBehaviour
    {
        [SerializeField, Min(1)] private int rounds = 20;
        [Tooltip("The picture of the rounds that pops out of the crate.")]
        [SerializeField] private Sprite pack = null;
        [Tooltip("Height of the crate's top above this object (where the pack comes out).")]
        [SerializeField] private float lidHeight = 1.6f;
        [SerializeField, Min(0.2f)] private float useRange = 1.6f;
        [SerializeField] private Font font = null;
        [SerializeField] private string useHint = "E: AÇ";
        [Tooltip("{0} is the number of rounds.")]
        [SerializeField] private string gainMessage = "+{0} MERMİ";
        [SerializeField] private string noRifleMessage = "TÜFEĞİN YOK";
        [Tooltip("Remembers the opened crate for the visit under this name.")]
        [SerializeField] private string rememberKey = "";
        [Tooltip("The scenes the visit covers (besides this one).")]
        [SerializeField] private string[] rememberIn = new string[0];
        [Tooltip("Seconds after opening until it is full again and can be opened again; 0 = once only.")]
        [SerializeField, Min(0f)] private float refillAfter = 0f;

        private const float RiseTime = 0.45f;
        private const float ShowTime = 2.2f;
        private const float FadeTime = 0.6f;

        private PlayerController _player;
        private SpriteRenderer _marker;
        private SpriteRenderer _pack;
        private SpriteRenderer _glow;
        private Text _hint;
        private Text _gain;
        private bool _opened;
        private float _shownAt = -100f;
        private bool _showingPack;
        private float _openedAt;

        public bool Opened => _opened;
        public float X => transform.position.x;

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();
            _opened = SceneVisitFlags.Has(rememberKey);

            _marker = MakeSprite("Marker", WorldUi.Triangle(), 20, new Color(1f, 0.85f, 0.3f, 1f));
            _marker.transform.localScale = Vector3.one * 0.5f;

            _glow = MakeSprite("Glow", WorldUi.Soft(), 29, new Color(1f, 0.75f, 0.25f, 0f));
            _pack = MakeSprite("Rounds", pack, 30, new Color(1f, 1f, 1f, 0f));

            _hint = WorldUi.MakeText(transform, "Hint", 1f, new Color(1f, 0.95f, 0.8f), font);
            _gain = WorldUi.MakeText(transform, "Gain", 1.15f, new Color(1f, 0.85f, 0.3f), font);
            _gain.alignment = TextAnchor.MiddleLeft;
            ((RectTransform)_gain.transform.parent).pivot = new Vector2(0f, 0.5f);
            _hint.text = _gain.text = string.Empty;
        }

        /// <summary>Changes how soon it fills up again; refillNow fills an opened crate at once.</summary>
        public void SetRefillTime(float seconds, bool refillNow)
        {
            refillAfter = Mathf.Max(0f, seconds);
            if (refillNow && _opened && refillAfter > 0f) _opened = false;
        }

        private void Update()
        {
            if (_opened && refillAfter > 0f && Time.time - _openedAt >= refillAfter)
            {
                _opened = false;
            }

            Vector3 lid = transform.position + Vector3.up * lidHeight;
            _marker.enabled = !_opened && !Near();
            _marker.transform.position = lid + Vector3.up * (0.5f + Mathf.Sin(Time.time * 4f) * 0.15f);

            TickPopup(lid);

            bool playing = !GameManager.Exists || GameManager.Instance.State == GameState.Playing;
            bool near = playing && !_opened && Near();
            _hint.text = near ? useHint : string.Empty;
            if (!near) return;

            _hint.transform.parent.position = _player.transform.position + Vector3.up * 3.1f;
            UI.TouchControls.OfferUse();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            {
                Open();
            }
        }

        /// <summary>Opens the crate (E in front of it): the rounds go into the rifle.</summary>
        public void Open()
        {
            if (_opened) return;
            if (!WeaponInventory.HasRifle)
            {
                // Nothing to load: the crate stays shut.
                Show(noRifleMessage, false);
                return;
            }

            WeaponInventory.AddAmmo(rounds);
            _opened = true;
            _openedAt = Time.time;
            SceneVisitFlags.Set(rememberKey, rememberIn);
            Show(string.Format(gainMessage, rounds), true);
        }

        private bool Near()
        {
            if (_player == null) return false;
            Vector3 p = _player.transform.position;
            // The hero's position is about his middle: he stands on the crate's floor when it is
            // 0.5-2.5 units above this object (not on a walkway over it, nor under one).
            float dy = p.y - transform.position.y;
            return Mathf.Abs(p.x - X) <= useRange && dy > -0.5f && dy < 2.5f;
        }

        private void Show(string message, bool withPack)
        {
            _gain.text = message;
            _showingPack = withPack && _pack.sprite != null;
            _shownAt = Time.time;
        }

        /// <summary>The pack rises out of the crate and grows, stays a moment, and fades away.</summary>
        private void TickPopup(Vector3 lid)
        {
            float t = Time.time - _shownAt;
            if (t > ShowTime + FadeTime)
            {
                if (_gain.text.Length > 0) _gain.text = string.Empty;
                _pack.color = _glow.color = Color.clear;
                return;
            }

            float rise = Mathf.Clamp01(t / RiseTime);
            float ease = 1f - (1f - rise) * (1f - rise);
            float alpha = t < ShowTime ? Mathf.Clamp01(t / 0.15f) : 1f - (t - ShowTime) / FadeTime;
            // A little overshoot when it comes out, then settles.
            float scale = Mathf.Lerp(0.4f, 1f, ease) * (1f + 0.15f * Mathf.Sin(rise * Mathf.PI));

            Vector3 at = lid + Vector3.up * (0.4f + 1.1f * ease + Mathf.Max(0f, t - RiseTime) * 0.12f);
            float packWidth = 0f;
            if (_showingPack)
            {
                _pack.transform.position = at;
                _pack.transform.localScale = Vector3.one * scale;
                _pack.color = new Color(1f, 1f, 1f, alpha);
                _glow.transform.position = at;
                _glow.transform.localScale = Vector3.one * (2.4f * scale);
                _glow.color = new Color(1f, 0.75f, 0.25f, 0.55f * alpha);
                packWidth = _pack.sprite.bounds.size.x * scale;
            }
            else
            {
                _pack.color = _glow.color = Color.clear;
            }

            // The text beside the pack (or over the crate when there is none).
            Transform text = _gain.transform.parent;
            float textWidth = _gain.preferredWidth * text.localScale.x;
            text.position = _showingPack
                ? at + new Vector3(packWidth / 2f + 0.2f, 0f, 0f)
                : at - new Vector3(textWidth / 2f, 0f, 0f);
            Color c = _gain.color;
            _gain.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        }

        private SpriteRenderer MakeSprite(string name, Sprite sprite, int order, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            r.color = color;
            return r;
        }
    }
}
