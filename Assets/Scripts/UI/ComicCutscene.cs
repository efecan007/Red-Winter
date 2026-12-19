using System;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// Comic-book intro shown while the game is in <see cref="GameState.Cutscene"/>: the panels
    /// of a page pop in one at a time. Enter, Space or a click shows the next panel; after the
    /// last one it starts the level. Escape skips the whole comic.
    /// With <see cref="playAtStart"/> off it waits hidden until <see cref="Play"/> is called (an
    /// outro, e.g. after the boss); when it ends it hands over to the callback instead.
    /// </summary>
    public class ComicCutscene : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group = null;
        [Tooltip("The page itself; it gets a small shake when the last panel lands.")]
        [SerializeField] private RectTransform page = null;
        [Tooltip("Panels in reading order.")]
        [SerializeField] private Image[] panels = new Image[0];
        [SerializeField] private Text prompt = null;
        [Tooltip("On: the level intro, shown when the scene starts in the Cutscene state. Off: waits for Play().")]
        [SerializeField] private bool playAtStart = true;
        [Tooltip("For Play(): on, the comic stays up when closed and the callback takes over (a scene change); off, it fades out, play resumes, then the callback runs.")]
        [SerializeField] private bool stayOnScreenAtEnd = true;

        [Tooltip("A second page shown right after this one closes (the story goes on); it then starts play itself.")]
        [SerializeField] private ComicCutscene nextPage = null;
        [SerializeField, Min(0f)] private float firstPanelDelay = 1f;
        [SerializeField, Min(0.05f)] private float popTime = 0.35f;
        [SerializeField, Min(1f)] private float popScale = 1.15f;
        [SerializeField, Min(1f)] private float lastPopScale = 1.4f;
        [SerializeField, Min(0f)] private float shake = 6f;
        [SerializeField, Min(0.05f)] private float fadeOutTime = 0.6f;
        [SerializeField, Min(0.05f)] private float blinkInterval = 0.5f;
        [SerializeField] private string nextHint = "DEVAM: ENTER   ATLA: ESC";
        [SerializeField] private string startHint = "BAŞLA: ENTER";

        private float[] _shownAt;
        private int _shown;
        private float _startedAt;
        private float _endingAt = -1f;
        private Vector2 _pageRest;
        private bool _begun;
        private Action _onFinished;

        /// <summary>True while an outro started with <see cref="Play"/> is on screen.</summary>
        public bool IsPlaying => _begun && _endingAt < 0f && gameObject.activeSelf;

        private void Start()
        {
            if (_begun)
            {
                return;
            }

            if (!playAtStart || !GameManager.Exists || GameManager.Instance.State != GameState.Cutscene)
            {
                gameObject.SetActive(false);
                return;
            }

            Begin();
        }

        /// <summary>Shows the comic now (gameplay switches to the Cutscene state); calls back when it is closed.</summary>
        public void Play(Action onFinished)
        {
            _onFinished = onFinished;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (GameManager.Exists && GameManager.Instance.State != GameState.GameOver)
            {
                GameManager.Instance.SetState(GameState.Cutscene);
            }

            Begin();
        }

        private void Begin()
        {
            _begun = true;
            _shown = 0;
            _endingAt = -1f;
            _shownAt = new float[panels.Length];
            foreach (Image panel in panels)
            {
                panel.gameObject.SetActive(false);
            }

            if (page != null)
            {
                _pageRest = page.anchoredPosition;
            }

            _startedAt = Time.unscaledTime;
            if (group != null)
            {
                group.alpha = 1f;
            }
        }

        private void Update()
        {
            float now = Time.unscaledTime;

            if (_endingAt >= 0f && _onFinished != null && stayOnScreenAtEnd)
            {
                // An outro stays on screen while the callback (a scene change) fades over it.
                return;
            }

            if (_endingAt >= 0f)
            {
                float k = (now - _endingAt) / fadeOutTime;
                if (group != null)
                {
                    group.alpha = 1f - k;
                }

                if (k >= 1f)
                {
                    // Play starts after the fade, so the key that closed the comic cannot jump or pause.
                    if (GameManager.Exists && GameManager.Instance.State == GameState.Cutscene)
                    {
                        GameManager.Instance.SetState(GameState.Playing);
                    }

                    Action done = _onFinished;
                    _onFinished = null;
                    gameObject.SetActive(false);
                    done?.Invoke();
                }

                return;
            }

            // Play was started some other way: the comic is no longer wanted.
            if (GameManager.Exists && GameManager.Instance.State != GameState.Cutscene
                && GameManager.Instance.State != GameState.Paused)
            {
                gameObject.SetActive(false);
                return;
            }

            if (_shown == 0 && now - _startedAt >= firstPanelDelay)
            {
                Reveal();
            }

            Animate(now);
            UpdatePrompt(now);
            HandleInput(now);
        }

        private void HandleInput(float now)
        {
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Finish();
                return;
            }

            bool next = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame
                                              || keyboard.numpadEnterKey.wasPressedThisFrame
                                              || keyboard.spaceKey.wasPressedThisFrame))
                        || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            if (!next || _shown == 0)
            {
                return;
            }

            // First press finishes a panel that is still popping in, the next one moves on.
            if (now - _shownAt[_shown - 1] < popTime)
            {
                _shownAt[_shown - 1] = now - popTime;
            }
            else if (_shown < panels.Length)
            {
                Reveal();
            }
            else
            {
                Finish();
            }
        }

        private void Reveal()
        {
            if (_shown >= panels.Length)
            {
                return;
            }

            panels[_shown].gameObject.SetActive(true);
            _shownAt[_shown] = Time.unscaledTime;
            _shown++;
        }

        private void Animate(float now)
        {
            for (int i = 0; i < _shown; i++)
            {
                float t = Mathf.Clamp01((now - _shownAt[i]) / popTime);
                float from = i == panels.Length - 1 ? lastPopScale : popScale;
                // Ease out with a slight overshoot, so panels land with a slap.
                float eased = 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);
                panels[i].rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, eased);
                Color c = panels[i].color;
                c.a = Mathf.Clamp01(t * 2.5f);
                panels[i].color = c;
            }

            if (page != null && _shown == panels.Length && panels.Length > 0)
            {
                float since = now - _shownAt[panels.Length - 1] - popTime * 0.6f;
                float amount = since > 0f && since < 0.3f ? shake * (1f - since / 0.3f) : 0f;
                page.anchoredPosition = _pageRest + UnityEngine.Random.insideUnitCircle * amount;
            }
        }

        private void UpdatePrompt(float now)
        {
            if (prompt == null)
            {
                return;
            }

            prompt.text = _shown >= panels.Length ? startHint : nextHint;
            prompt.enabled = _shown > 0 && Mathf.FloorToInt(now / blinkInterval) % 2 == 0;
        }

        private void Finish()
        {
            if (_endingAt >= 0f)
            {
                return;
            }

            _endingAt = Time.unscaledTime;
            if (nextPage != null && _onFinished == null)
            {
                // Straight on to the next page (same page art, so only the panels change).
                if (prompt != null) prompt.enabled = false;
                nextPage.Play(null);
                gameObject.SetActive(false);
                return;
            }

            if (_onFinished != null && stayOnScreenAtEnd)
            {
                if (prompt != null) prompt.enabled = false;
                _onFinished.Invoke();
                return;
            }

            if (prompt != null)
            {
                prompt.enabled = false;
            }

            if (page != null)
            {
                page.anchoredPosition = _pageRest;
            }
        }
    }
}
