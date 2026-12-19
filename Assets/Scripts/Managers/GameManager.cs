using System;
using DarkFantasy.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Managers
{
    /// <summary>
    /// Owns the high level <see cref="GameState"/> of the run. Other systems read
    /// <see cref="State"/> or listen to <see cref="StateChanged"/>.
    /// </summary>
    public class GameManager : MonoSingleton<GameManager>
    {
        [SerializeField] private GameState initialState = GameState.Playing;

        // Survives the scene reload so "play again" skips the title screen.
        private static bool _skipTitleOnNextLoad;

        public GameState State { get; private set; } = GameState.Booting;

        /// <summary>Headline for the game over screen, e.g. defeat or victory.</summary>
        public string EndMessage { get; private set; } = string.Empty;

        /// <summary>True when the run ended because the player won.</summary>
        public bool EndedInVictory { get; private set; }

        /// <summary>Raised with (previous, current) whenever the state changes.</summary>
        public event Action<GameState, GameState> StateChanged;

        /// <summary>
        /// True when gameplay should run: in Playing state, or when there is no manager at all
        /// (so prefabs still work in an empty test scene).
        /// </summary>
        public static bool IsGameplayActive => !Exists || Instance.State == GameState.Playing;

        protected override void Awake()
        {
            base.Awake();
            if (Instance != this)
            {
                return;
            }

            // A restart skips the title screen and the level's intro comic.
            bool skippable = initialState == GameState.Booting || initialState == GameState.Cutscene;
            GameState startState = _skipTitleOnNextLoad && skippable ? GameState.Playing : initialState;
            _skipTitleOnNextLoad = false;
            SetState(startState);
        }

        public void SetState(GameState newState)
        {
            if (newState == State)
            {
                return;
            }

            GameState previous = State;
            State = newState;

            // Freeze physics and animation while paused; everything else runs normally.
            Time.timeScale = newState == GameState.Paused ? 0f : 1f;

            StateChanged?.Invoke(previous, newState);
        }

        /// <summary>Ends the run and shows the game over screen with the given headline.</summary>
        public void EndGame(string message, bool victory)
        {
            if (State == GameState.GameOver)
            {
                return;
            }

            EndMessage = message;
            EndedInVictory = victory;
            SetState(GameState.GameOver);
        }

        /// <summary>Reloads the current scene and goes straight into play.</summary>
        public void Restart()
        {
            _skipTitleOnNextLoad = true;
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            if (active.buildIndex >= 0)
            {
                SceneManager.LoadScene(active.buildIndex);
            }
            else
            {
                Debug.LogError($"Scene '{active.name}' is not in Build Settings, so it cannot be restarted.");
            }
        }

        /// <summary>
        /// Starts a level from the level select screen: straight into play, or with the level's
        /// intro comic when it has one and <paramref name="playIntro"/> is true.
        /// </summary>
        public void StartLevel(string sceneName, bool playIntro)
        {
            if (SceneManager.GetActiveScene().name == sceneName && State == GameState.Booting)
            {
                SetState(GameState.Playing);
                return;
            }

            _skipTitleOnNextLoad = !playIntro;
            Time.timeScale = 1f;
            SceneFader.FadeToScene(sceneName);
        }

        /// <summary>Fades to black and loads the named scene (the next level).</summary>
        public void LoadLevel(string sceneName)
        {
            _skipTitleOnNextLoad = false;
            SceneFader.FadeToScene(sceneName);
        }

        protected override void OnDestroy()
        {
            if (Instance == this)
            {
                Time.timeScale = 1f;
            }

            base.OnDestroy();
        }
    }
}
