using System;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// Level select over the title screen: five cards, the selected one drawn with the gold
    /// frame. Levels not unlocked yet (the one before is unfinished) show as locked and cannot
    /// be started. A/D or arrows choose, Enter starts, Escape goes back; cards can be clicked.
    /// </summary>
    public class LevelSelectScreen : MonoBehaviour
    {
        [Serializable]
        public class Card
        {
            [Tooltip("Scene to load; empty = not made yet.")]
            public string scene = "";
            [Tooltip("Plays the level's intro comic when started from here.")]
            public bool playIntro = true;
            public bool boss;
            public RectTransform root;
            public Button button;
            public Image frame;
            public Image thumb;
            public Image title;
            public Image done;
            public GameObject active;
            public GameObject lockIcon;
        }

        [SerializeField] private Card[] cards = new Card[0];
        [SerializeField] private Sprite frameOpen = null;
        [SerializeField] private Sprite frameLocked = null;
        [SerializeField] private Sprite frameGold = null;
        [Tooltip("Frame rect (anchors) of each card when drawn normally and when gold.")]
        [SerializeField] private Rect[] normalAnchors = new Rect[0];
        [SerializeField] private Rect[] goldAnchors = new Rect[0];

        [Header("Info panel and header")]
        [SerializeField] private Image infoThumb = null;
        [SerializeField] private Image infoTitle = null;
        [SerializeField] private Text infoStatus = null;
        [SerializeField] private Text bestLabel = null;
        [SerializeField] private Text killsLabel = null;

        [Header("Look")]
        [SerializeField] private Color titleOpen = new Color(0.95f, 0.9f, 0.76f);
        [SerializeField] private Color titleLocked = new Color(0.6f, 0.6f, 0.6f);
        [SerializeField] private Color doneOnGold = new Color(0.35f, 0.1f, 0.07f);
        [SerializeField] private Color lockedTint = new Color(0.45f, 0.45f, 0.48f);
        [SerializeField] private Color statusColor = new Color(0.95f, 0.9f, 0.76f);
        [SerializeField] private Color warningColor = new Color(1f, 0.4f, 0.35f);

        /// <summary>Raised when the player backs out (Escape).</summary>
        public event Action Closed;

        private int _selected;
        private float _messageUntil;
        private float _openedAt;

        private void Awake()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                if (cards[i].button != null)
                {
                    // First click selects, a click on the selected card starts it.
                    cards[i].button.onClick.AddListener(() =>
                    {
                        if (_selected == index) StartSelected();
                        else Select(index);
                    });
                }
            }
        }

        private void OnEnable()
        {
            _openedAt = Time.unscaledTime;
            _messageUntil = 0f;
            // Open on the furthest level that can be played.
            int next = Mathf.Clamp(LevelProgress.Completed, 0, cards.Length - 1);
            while (next > 0 && (!LevelProgress.IsUnlocked(next + 1) || string.IsNullOrEmpty(cards[next].scene))) next--;
            _selected = next;
            Refresh();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) Select(_selected - 1);
            if (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) Select(_selected + 1);

            // The Enter that opened this screen must not also start a level.
            bool enter = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
            if (enter && Time.unscaledTime - _openedAt > 0.15f) StartSelected();

            if (keyboard.escapeKey.wasPressedThisFrame) Closed?.Invoke();

            Animate();
        }

        private void Select(int index)
        {
            _selected = (index + cards.Length) % cards.Length;
            _messageUntil = 0f;
            Refresh();
        }

        private void StartSelected()
        {
            Card card = cards[_selected];
            int level = _selected + 1;
            if (!LevelProgress.IsUnlocked(level))
            {
                ShowMessage("BU BÖLÜM KAPALI");
                return;
            }

            if (string.IsNullOrEmpty(card.scene) || !Application.CanStreamedLevelBeLoaded(card.scene))
            {
                ShowMessage("YAKINDA...");
                return;
            }

            if (GameManager.Exists)
            {
                GameManager.Instance.StartLevel(card.scene, card.playIntro);
            }
        }

        private void ShowMessage(string message)
        {
            _messageUntil = Time.unscaledTime + 1.5f;
            if (infoStatus != null)
            {
                infoStatus.text = message;
                infoStatus.color = warningColor;
            }
        }

        private void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i];
                int level = i + 1;
                bool unlocked = LevelProgress.IsUnlocked(level);
                bool completed = LevelProgress.IsCompleted(level);
                bool selected = i == _selected;
                bool gold = selected && unlocked && !card.boss;

                if (card.frame != null && !card.boss)
                {
                    card.frame.sprite = gold ? frameGold : unlocked ? frameOpen : frameLocked;
                    Rect a = gold ? goldAnchors[i] : normalAnchors[i];
                    card.frame.rectTransform.anchorMin = a.min;
                    card.frame.rectTransform.anchorMax = a.max;
                }

                if (card.thumb != null) card.thumb.color = unlocked ? Color.white : lockedTint;
                if (card.title != null) card.title.color = unlocked ? titleOpen : titleLocked;
                if (card.done != null)
                {
                    card.done.gameObject.SetActive(completed && !card.boss);
                    card.done.color = gold ? doneOnGold : titleOpen;
                }

                if (card.active != null) card.active.SetActive(unlocked && !completed && !card.boss);
                if (card.lockIcon != null) card.lockIcon.SetActive(!unlocked && !card.boss);
                if (card.root != null) card.root.localScale = Vector3.one;
            }

            // The selected card is drawn last so its gold frame overlaps its neighbours.
            if (cards.Length > 0 && cards[_selected].root != null) cards[_selected].root.SetAsLastSibling();

            Card current = cards[_selected];
            int currentLevel = _selected + 1;
            if (infoThumb != null && current.thumb != null)
            {
                infoThumb.sprite = current.thumb.sprite;
                infoThumb.color = current.thumb.color;
            }

            if (infoTitle != null && current.title != null)
            {
                infoTitle.sprite = current.title.sprite;
                infoTitle.color = titleOpen;
            }

            if (infoStatus != null)
            {
                infoStatus.color = statusColor;
                infoStatus.text = !LevelProgress.IsUnlocked(currentLevel) ? "DURUM: KAPALI"
                    : LevelProgress.IsCompleted(currentLevel) ? "DURUM: TAMAMLANDI"
                    : string.IsNullOrEmpty(current.scene) ? "DURUM: YAKINDA"
                    : "DURUM: AÇIK";
            }

            if (bestLabel != null) bestLabel.text = LevelProgress.BestKills.ToString("00000");
            if (killsLabel != null) killsLabel.text = LevelProgress.TotalKills.ToString("00000");
        }

        private void Animate()
        {
            if (_messageUntil > 0f && Time.unscaledTime >= _messageUntil)
            {
                _messageUntil = 0f;
                Refresh();
            }

            // The selected card breathes a little.
            Card card = cards.Length > 0 ? cards[_selected] : null;
            if (card?.root != null)
            {
                float pulse = 1f + 0.012f * Mathf.Sin(Time.unscaledTime * 4f);
                card.root.localScale = new Vector3(pulse, pulse, 1f);
            }
        }
    }
}
