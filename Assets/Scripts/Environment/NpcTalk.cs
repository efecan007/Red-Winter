using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// Someone painted into the scene the hero can talk to: walking up to him shows "E: KONUŞ",
    /// E (or ↑) plays a comic. Afterwards he hands over the rifle (kept in <see cref="WeaponInventory"/>).
    /// Talks only once.
    /// </summary>
    public class NpcTalk : MonoBehaviour
    {
        [Tooltip("Middle of the painted figure (world x) and the height of the marker above him.")]
        [SerializeField] private Vector2 markerPosition = new Vector2(11.9f, 5.2f);
        [SerializeField, Min(0.2f)] private float talkRange = 2.2f;
        [SerializeField] private ComicCutscene comic = null;
        [SerializeField] private Font font = null;
        [SerializeField] private string talkHint = "E: KONUŞ";
        [SerializeField] private string giftMessage = "TÜFEK ALINDI!";
        [SerializeField] private bool givesRifle = true;

        private PlayerController _player;
        private SpriteRenderer _marker;
        private Text _hint;
        private bool _talked;
        private bool _talking;

        public bool Talked => _talked;
        public bool Talking => _talking;
        public float X => markerPosition.x;

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();
            var go = new GameObject("Marker");
            go.transform.SetParent(transform, false);
            _marker = go.AddComponent<SpriteRenderer>();
            _marker.sprite = WorldUi.Triangle();
            _marker.color = new Color(1f, 0.85f, 0.3f, 1f);
            _marker.sortingOrder = 20;
            go.transform.localScale = Vector3.one * 0.5f;
            _hint = WorldUi.MakeText(transform, "Hint", 1f, new Color(1f, 0.95f, 0.8f), font);
            _hint.text = string.Empty;
        }

        private void Update()
        {
            _marker.enabled = !_talked && !_talking;
            _marker.transform.position = new Vector3(markerPosition.x, markerPosition.y + Mathf.Sin(Time.time * 4f) * 0.15f, 0f);

            bool playing = !GameManager.Exists || GameManager.Instance.State == GameState.Playing;
            bool near = playing && !_talked && !_talking && _player != null
                        && Mathf.Abs(_player.transform.position.x - markerPosition.x) <= talkRange;
            _hint.text = near ? talkHint : string.Empty;
            if (!near) return;

            _hint.transform.position = _player.transform.position + Vector3.up * 3.1f;
            UI.TouchControls.OfferUse();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame))
            {
                Talk();
            }
        }

        /// <summary>Plays the comic (E in front of him does this); the gift follows it.</summary>
        public void Talk()
        {
            if (_talked || _talking) return;
            _talking = true;
            _hint.text = string.Empty;

            // Face him.
            if (_player != null)
            {
                _player.SetFacing(markerPosition.x >= _player.transform.position.x ? 1 : -1);
            }

            if (comic != null)
            {
                comic.Play(AfterTalk);
            }
            else
            {
                AfterTalk();
            }
        }

        private void AfterTalk()
        {
            _talking = false;
            _talked = true;
            if (givesRifle)
            {
                WeaponInventory.GiveRifle();
            }

            CombatHUD hud = FindFirstObjectByType<CombatHUD>();
            if (hud != null && !string.IsNullOrEmpty(giftMessage))
            {
                hud.ShowBanner(giftMessage, 2.5f);
            }
        }
    }
}
