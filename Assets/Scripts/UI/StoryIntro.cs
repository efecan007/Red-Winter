using System;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// The story page between "OYUNA BAŞLA" and the first level: white text on a black screen.
    /// The game waits in <see cref="GameState.Cutscene"/>; Enter, Space or a click goes on (the
    /// first press finishes the fade-in), Escape skips. Then it fades away and play starts.
    /// </summary>
    public class StoryIntro : MonoBehaviour
    {
        [Tooltip("The whole page; fades out over the level at the end.")]
        [SerializeField] private CanvasGroup group = null;
        [SerializeField] private Text story = null;
        [SerializeField] private Text prompt = null;
        [SerializeField, Min(0.01f)] private float textFadeIn = 1.5f;
        [SerializeField, Min(0.01f)] private float fadeOut = 0.8f;
        [SerializeField, Min(0.05f)] private float blinkInterval = 0.5f;
        [Tooltip("The key press that chose OYUNA BAŞLA must not also close the page.")]
        [SerializeField, Min(0f)] private float inputDelay = 0.3f;

        private float _startedAt;
        private float _shownAt;
        private float _endingAt = -1f;

        /// <summary>Shows the page over everything; play starts when it is closed.</summary>
        public void Play()
        {
            _startedAt = Time.unscaledTime;
            _shownAt = _startedAt + textFadeIn;
            _endingAt = -1f;
            if (group != null) group.alpha = 1f;
            SetAlpha(story, 0f);
            SetAlpha(prompt, 0f);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (GameManager.Exists) GameManager.Instance.SetState(GameState.Cutscene);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (_endingAt >= 0f)
            {
                float k = (now - _endingAt) / fadeOut;
                if (group != null) group.alpha = 1f - k;
                if (k < 1f) return;

                // Play starts after the fade, so the key that closed the page cannot jump or pause.
                gameObject.SetActive(false);
                if (GameManager.Exists && GameManager.Instance.State == GameState.Cutscene)
                {
                    GameManager.Instance.SetState(GameState.Playing);
                }

                return;
            }

            SetAlpha(story, Mathf.Clamp01(1f - (_shownAt - now) / textFadeIn));
            bool blinkOn = now >= _shownAt && Mathf.FloorToInt((now - _shownAt) / blinkInterval) % 2 == 0;
            SetAlpha(prompt, blinkOn ? 1f : 0f);

            if (now - _startedAt < inputDelay) return;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool skip = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            bool next = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame
                                              || keyboard.numpadEnterKey.wasPressedThisFrame
                                              || keyboard.spaceKey.wasPressedThisFrame))
                        || (mouse != null && mouse.leftButton.wasPressedThisFrame);

            if (next && now < _shownAt)
            {
                _shownAt = now;
            }
            else if (next || skip)
            {
                SetAlpha(prompt, 0f);
                _endingAt = now;
            }
        }

        private static void SetAlpha(Text text, float alpha)
        {
            if (text == null) return;
            Color c = text.color;
            c.a = alpha;
            text.color = c;
        }
    }
}
