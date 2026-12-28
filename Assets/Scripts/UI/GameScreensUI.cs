using DarkFantasy.Core;
using DarkFantasy.Managers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// Title screen, in-game HUD, pause overlay and game over screen. Enter starts the game
    /// from the title and restarts after game over; Escape toggles pause. Drives
    /// <see cref="GameManager"/> state; the screens are plain GameObjects shown or hidden.
    /// The title screen also has Play / Settings / Quit buttons (mouse or arrows + Enter)
    /// and a settings panel with the master volume and the controls list.
    /// </summary>
    public class GameScreensUI : MonoBehaviour
    {
        [SerializeField] private GameObject titleScreen = null;
        [SerializeField] private GameObject pauseScreen = null;
        [Tooltip("Optional object that blinks on the title screen, e.g. 'Press Enter'.")]
        [SerializeField] private GameObject blinkingPrompt = null;
        [SerializeField, Min(0.05f)] private float blinkInterval = 0.5f;

        [Header("Title menu")]
        [SerializeField] private GameObject mainMenu = null;
        [SerializeField] private GameObject settingsPanel = null;
        [SerializeField] private Button playButton = null;
        [SerializeField] private Button levelSelectButton = null;
        [SerializeField] private LevelSelectScreen levelSelect = null;
        [SerializeField] private Button settingsButton = null;
        [SerializeField] private Button quitButton = null;
        [SerializeField] private Button closeSettingsButton = null;
        [SerializeField] private Button volumeDownButton = null;
        [SerializeField] private Button volumeUpButton = null;
        [SerializeField] private Text volumeLabel = null;
        [Tooltip("Optional story page shown after Play, before the level starts.")]
        [SerializeField] private StoryIntro storyIntro = null;

        [Header("Combat")]
        [Tooltip("Shown while playing or paused.")]
        [SerializeField] private GameObject hud = null;
        [SerializeField] private GameObject gameOverScreen = null;
        [SerializeField] private Text gameOverTitle = null;
        [SerializeField] private Color defeatColor = new Color(0.85f, 0.25f, 0.25f);
        [SerializeField] private Color victoryColor = new Color(0.95f, 0.8f, 0.45f);
        [Tooltip("Ignore Enter for a moment after game over so a held key does not restart instantly.")]
        [SerializeField, Min(0f)] private float restartInputDelay = 0.75f;

        private const string VolumeKey = "DarkFantasy.MasterVolume";
        private const float VolumeStep = 0.1f;

        private float _gameOverShownAt;
        private DifficultyButton _settingsDifficulty, _pauseDifficulty;

        public bool SettingsOpen => settingsPanel != null && settingsPanel.activeSelf;
        public bool LevelSelectOpen => levelSelect != null && levelSelect.gameObject.activeSelf;

        private void Awake()
        {
            AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1f);

            if (playButton != null) playButton.onClick.AddListener(Play);
            if (levelSelectButton != null) levelSelectButton.onClick.AddListener(() => ShowLevelSelect(true));
            if (levelSelect != null) levelSelect.Closed += () => ShowLevelSelect(false);
            if (settingsButton != null) settingsButton.onClick.AddListener(() => ShowSettings(true));
            if (quitButton != null) quitButton.onClick.AddListener(Quit);
            if (closeSettingsButton != null) closeSettingsButton.onClick.AddListener(() => ShowSettings(false));
            if (volumeDownButton != null) volumeDownButton.onClick.AddListener(() => ChangeVolume(-VolumeStep));
            if (volumeUpButton != null) volumeUpButton.onClick.AddListener(() => ChangeVolume(VolumeStep));
            RefreshVolumeLabel();
            AddDifficulty();
#if UNITY_WEBGL && !UNITY_EDITOR
            // A web page cannot close itself.
            if (quitButton != null) quitButton.gameObject.SetActive(false);
#endif
        }

        /// <summary>
        /// The difficulty choice, on the settings and on the pause screen (made here, so every level
        /// has it without a change to its scene). On the settings screen it goes under the volume.
        /// </summary>
        private void AddDifficulty()
        {
            if (volumeLabel == null || volumeUpButton == null || settingsPanel == null) return;
            ColorBlock look = volumeUpButton.colors;

            const float up = 36f, row = 20f;
            foreach (Transform child in settingsPanel.transform)
            {
                bool volume = child == volumeLabel.transform || child == volumeUpButton.transform
                              || (volumeDownButton != null && child == volumeDownButton.transform);
                if (volume || child.name == "Settings Title") ((RectTransform)child).anchoredPosition += Vector2.up * up;
            }

            float y = volumeLabel.rectTransform.anchoredPosition.y - row;
            _settingsDifficulty = DifficultyButton.Create(settingsPanel.transform, volumeLabel, look, new Vector2(0f, y));
            _settingsDifficulty.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = volumeUpButton, selectOnDown = closeSettingsButton
            };
            LinkDown(volumeUpButton);
            LinkDown(volumeDownButton);
            if (closeSettingsButton != null)
            {
                ((RectTransform)closeSettingsButton.transform).anchoredPosition += Vector2.down * 10f;
                Navigation close = closeSettingsButton.navigation;
                close.selectOnUp = _settingsDifficulty;
                closeSettingsButton.navigation = close;
            }

            if (pauseScreen != null)
            {
                _pauseDifficulty = DifficultyButton.Create(pauseScreen.transform, volumeLabel, look, new Vector2(0f, -46f));
            }
        }

        private void LinkDown(Button button)
        {
            if (button == null) return;
            Navigation links = button.navigation;
            links.selectOnDown = _settingsDifficulty;
            button.navigation = links;
        }

        /// <summary>True on (or just beside) the pause screen's difficulty button: a tap there must not
        /// also mean "go on playing".</summary>
        public bool OnPauseButton(Vector2 screenPoint)
        {
            if (_pauseDifficulty == null || !_pauseDifficulty.isActiveAndEnabled) return false;
            var rect = (RectTransform)_pauseDifficulty.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, null, out Vector2 at)) return false;
            Rect area = rect.rect;
            return at.x > area.xMin - 12f && at.x < area.xMax + 12f && at.y > area.yMin - 8f && at.y < area.yMax + 8f;
        }

        private void Start()
        {
            if (GameManager.Exists)
            {
                GameManager.Instance.StateChanged += HandleStateChanged;
                Refresh(GameManager.Instance.State);
            }
            else
            {
                Refresh(GameState.Playing);
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Exists)
            {
                GameManager.Instance.StateChanged -= HandleStateChanged;
            }
        }

        private void Update()
        {
            if (!GameManager.Exists)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            GameState state = GameManager.Instance.State;
            bool enterPressed = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);

            switch (state)
            {
                case GameState.Booting:
                    if (blinkingPrompt != null)
                    {
                        // unscaled so it keeps blinking regardless of time scale
                        blinkingPrompt.SetActive(!SettingsOpen && !LevelSelectOpen && Mathf.FloorToInt(Time.unscaledTime / blinkInterval) % 2 == 0);
                    }

                    if (LevelSelectOpen)
                    {
                        // The level select screen handles its own keys.
                    }
                    else if (SettingsOpen)
                    {
                        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                        {
                            ShowSettings(false);
                        }
                    }
                    else if (enterPressed && !ButtonSelected())
                    {
                        // A selected button handles Enter itself; otherwise Enter still means play.
                        Play();
                    }

                    break;

                case GameState.GameOver:
                    if (enterPressed && Time.unscaledTime - _gameOverShownAt >= restartInputDelay)
                    {
                        GameManager.Instance.Restart();
                    }

                    break;

                case GameState.Cutscene:
                    // The comic or story page handles its own keys (Escape skips it).
                    break;

                default:
                    if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    {
                        GameManager.Instance.SetState(state == GameState.Playing ? GameState.Paused : GameState.Playing);
                    }

                    break;
            }
        }

        private void Play()
        {
            if (!GameManager.Exists || GameManager.Instance.State != GameState.Booting)
            {
                return;
            }

            if (storyIntro != null)
            {
                // The story page starts play itself when it is closed.
                storyIntro.Play();
            }
            else
            {
                GameManager.Instance.SetState(GameState.Playing);
            }
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ShowLevelSelect(bool open)
        {
            if (levelSelect != null) levelSelect.gameObject.SetActive(open);
            if (mainMenu != null) mainMenu.SetActive(!open);
            // Keep buttons behind the screen from reacting to Enter.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (!open) Select(levelSelectButton);
        }

        private void ShowSettings(bool open)
        {
            if (settingsPanel != null) settingsPanel.SetActive(open);
            if (mainMenu != null) mainMenu.SetActive(!open);
            Select(open ? volumeUpButton : settingsButton);
        }

        private void ChangeVolume(float delta)
        {
            float volume = Mathf.Clamp01(Mathf.Round((AudioListener.volume + delta) * 10f) / 10f);
            AudioListener.volume = volume;
            PlayerPrefs.SetFloat(VolumeKey, volume);
            PlayerPrefs.Save();
            RefreshVolumeLabel();
        }

        private void RefreshVolumeLabel()
        {
            if (volumeLabel != null)
            {
                volumeLabel.text = "SES: %" + Mathf.RoundToInt(AudioListener.volume * 100f);
            }
        }

        private static bool ButtonSelected()
        {
            EventSystem events = EventSystem.current;
            return events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.activeInHierarchy
                && events.currentSelectedGameObject.GetComponent<Button>() != null;
        }

        private static void Select(Button button)
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
            }
        }

        private void HandleStateChanged(GameState previous, GameState current)
        {
            Refresh(current);
        }

        private void Refresh(GameState state)
        {
            bool title = state == GameState.Booting;
            if (titleScreen != null) titleScreen.SetActive(title);
            if (title)
            {
                if (settingsPanel != null) settingsPanel.SetActive(false);
                if (levelSelect != null) levelSelect.gameObject.SetActive(false);
                if (mainMenu != null) mainMenu.SetActive(true);
                Select(playButton);
            }
            else if (levelSelect != null)
            {
                levelSelect.gameObject.SetActive(false);
            }
            else if (EventSystem.current != null)
            {
                // So Space or Enter during play cannot press a hidden menu button.
                EventSystem.current.SetSelectedGameObject(null);
            }

            if (pauseScreen != null) pauseScreen.SetActive(state == GameState.Paused);
            if (state == GameState.Paused) Select(_pauseDifficulty);
            else if (state == GameState.Playing) Select(null);
            if (hud != null) hud.SetActive(state == GameState.Playing || state == GameState.Paused);

            bool over = state == GameState.GameOver;
            if (gameOverScreen != null) gameOverScreen.SetActive(over);

            if (over)
            {
                _gameOverShownAt = Time.unscaledTime;
                if (gameOverTitle != null && GameManager.Exists)
                {
                    gameOverTitle.text = GameManager.Instance.EndMessage;
                    gameOverTitle.color = GameManager.Instance.EndedInVictory ? victoryColor : defeatColor;
                }
            }
        }
    }
}
