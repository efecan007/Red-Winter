using System;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// The end credits: the owner's pictures cross-fade behind (slowly zooming, one after another,
    /// round and round) while the names come down the screen from the top, in reading order (the
    /// title first). The credits song plays over them (and on into the victory screen). Esc skips.
    /// </summary>
    public class EndCredits : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public string role;
            public string name;
        }

        [SerializeField] private Image photoA = null;
        [SerializeField] private Image photoB = null;
        [SerializeField] private Sprite[] photos = new Sprite[0];
        [SerializeField, Min(1f)] private float photoTime = 7f;
        [SerializeField, Min(0.1f)] private float photoFade = 1.4f;

        [SerializeField] private RectTransform roll = null;
        [SerializeField] private Text rollText = null;
        [SerializeField] private string title = "KIZIL KIŞ";
        [SerializeField] private string castHeader = "KARAKTERLER";
        [SerializeField] private Entry[] cast = new Entry[0];
        [SerializeField] private string closing = "OYNADIĞIN İÇİN TEŞEKKÜRLER";
        [Tooltip("Canvas units per second the names move down.")]
        [SerializeField, Min(1f)] private float speed = 16f;
        [Tooltip("Seconds the closing line stays in the middle before the fade.")]
        [SerializeField, Min(0f)] private float holdAtEnd = 3.5f;

        [SerializeField] private AudioClip music = null;
        [SerializeField] private CanvasGroup group = null;
        [SerializeField, Min(0f)] private float fadeIn = 1.2f;
        [SerializeField, Min(0f)] private float fadeOut = 1.5f;

        private Action _done;
        private float _startedAt;
        private float _rollHeight, _viewHeight;
        private bool _playing, _ending;
        private float _endingAt;
        private int _photo;
        private float _photoAt;
        private Image _front, _back;
        private bool _fading;
        private float _stoppedAt;
        private bool _arrived;

        public bool IsPlaying => _playing;

        /// <summary>Shows the credits; calls back when they have rolled (or were skipped).</summary>
        public void Play(Action done)
        {
            _done = done;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (GameManager.Exists) GameManager.Instance.SetState(GameState.Cutscene);

            MusicPlayer player = FindFirstObjectByType<MusicPlayer>();
            if (player != null && music != null) player.PlayOverride(music);

            rollText.text = BuildText();
            Canvas.ForceUpdateCanvases();
            _rollHeight = rollText.preferredHeight + 20f;
            roll.sizeDelta = new Vector2(roll.sizeDelta.x, _rollHeight);
            _viewHeight = ((RectTransform)transform).rect.height;
            // The roll hangs from the top edge by its bottom: it starts just above the screen.
            roll.anchoredPosition = Vector2.zero;

            _front = photoA;
            _back = photoB;
            _photo = 0;
            ShowPhoto(_front, 0, 1f);
            _back.color = new Color(1f, 1f, 1f, 0f);
            _fading = false;
            _photoAt = Time.unscaledTime;
            _startedAt = Time.unscaledTime;
            if (group != null) group.alpha = 0f;
            _ending = false;
            _arrived = false;
            _playing = true;
        }

        /// <summary>The roll moves down, so it is laid out bottom-up: the title last (lowest), and
        /// within each entry the name under its role as usual.</summary>
        private string BuildText()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"<size=13><color=#F5C451>{closing}</color></size>\n\n\n\n\n");
            for (int i = cast.Length - 1; i >= 0; i--)
            {
                sb.Append($"<size=8><color=#F5C451>{cast[i].role}</color></size>\n<size=5> </size>\n");
                sb.Append($"<size=15>{cast[i].name}</size>\n\n\n\n");
            }

            sb.Append($"<size=10><color=#E8D8B0>{castHeader}</color></size>\n\n\n\n\n");
            sb.Append($"<size=26><color=#E33A2E>{title}</color></size>");
            return sb.ToString();
        }

        private void Update()
        {
            if (!_playing) return;
            float t = Time.unscaledTime - _startedAt;
            float dt = Time.unscaledDeltaTime;

            if (group != null)
            {
                float a = Mathf.Clamp01(t / Mathf.Max(0.01f, fadeIn));
                if (_ending) a = 1f - Mathf.Clamp01((Time.unscaledTime - _endingAt) / Mathf.Max(0.01f, fadeOut));
                group.alpha = a;
            }

            TickPhotos();

            // It comes down until its last (top) line, the thanks, sits in the middle of the screen.
            float stopAt = -_viewHeight / 2f - _rollHeight + 18f;
            if (!_arrived)
            {
                Vector2 p = roll.anchoredPosition;
                p.y -= speed * dt;
                if (p.y <= stopAt)
                {
                    p.y = stopAt;
                    _arrived = true;
                    _stoppedAt = Time.unscaledTime;
                }

                roll.anchoredPosition = p;
            }

            Keyboard keyboard = Keyboard.current;
            bool skip = keyboard != null && keyboard.escapeKey.wasPressedThisFrame && t > 1f;
            if (!_ending && ((_arrived && Time.unscaledTime - _stoppedAt >= holdAtEnd) || skip))
            {
                _ending = true;
                _endingAt = Time.unscaledTime;
            }

            if (_ending && Time.unscaledTime - _endingAt >= fadeOut)
            {
                _playing = false;
                gameObject.SetActive(false);
                Action done = _done;
                _done = null;
                done?.Invoke();
            }
        }

        private void TickPhotos()
        {
            if (photos.Length == 0) return;
            float since = Time.unscaledTime - _photoAt;
            // A slow push in on the picture in front.
            _front.rectTransform.localScale = Vector3.one * (1f + 0.05f * Mathf.Clamp01(since / (photoTime + photoFade)));
            if (photos.Length < 2 || since < photoTime) return;

            if (!_fading)
            {
                // The next picture fades in on top of the current one.
                _fading = true;
                _photo = (_photo + 1) % photos.Length;
                ShowPhoto(_back, _photo, 0f);
                _back.rectTransform.localScale = Vector3.one;
                _back.transform.SetAsLastSibling();
            }

            float k = Mathf.Clamp01((since - photoTime) / photoFade);
            _back.color = new Color(1f, 1f, 1f, k);
            if (k >= 1f)
            {
                Image old = _front;
                _front = _back;
                _back = old;
                _back.color = new Color(1f, 1f, 1f, 0f);
                _fading = false;
                _photoAt = Time.unscaledTime;
            }
        }

        private void ShowPhoto(Image image, int index, float alpha)
        {
            image.sprite = photos[index];
            image.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
