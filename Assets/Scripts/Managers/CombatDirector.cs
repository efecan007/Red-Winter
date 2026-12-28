using System;
using System.Collections.Generic;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Enemies;
using DarkFantasy.Player;
using UnityEngine;

namespace DarkFantasy.Managers
{
    /// <summary>
    /// Runs the fight as waves: announce, spawn the wave's enemies a few at a time from the
    /// spawn point farthest from the player, wait until all are dead, heal a little, then the
    /// next wave. Clearing the last wave wins the game, or loads the next level when one is set.
    /// </summary>
    public class CombatDirector : MonoBehaviour
    {
        [Serializable]
        public class Wave
        {
            [Min(1)] public int enemyCount = 3;
            [Tooltip("Never more than this many of the wave alive at once.")]
            [Min(1)] public int maxAlive = 3;
            [Tooltip("Seconds between two spawns.")]
            [Min(0f)] public float spawnInterval = 1.5f;
            [Min(0.1f)] public float healthMultiplier = 1f;
            [Min(0.1f)] public float damageMultiplier = 1f;
        }

        private enum Phase { WaitingForStart, Countdown, Fighting, Finished }

        [Header("Waves")]
        [SerializeField] private Wave[] waves =
        {
            new Wave { enemyCount = 3, maxAlive = 3, spawnInterval = 1.5f },
            new Wave { enemyCount = 7, maxAlive = 4, spawnInterval = 1.2f },
        };

        [Header("Spawning")]
        [SerializeField] private GameObject enemyPrefab = null;
        [SerializeField] private Transform[] spawnPoints = new Transform[0];
        [Tooltip("Spawn points closer than this to the player are skipped when possible.")]
        [SerializeField, Min(0f)] private float minSpawnDistanceFromPlayer = 7f;
        [Tooltip("Soldiers jump over obstacles up to this tall (e.g. sandbags); 0 = they never jump.")]
        [SerializeField, Min(0f)] private float soldiersJumpObstacles = 0f;
        [SerializeField, Min(0f)] private float spawnFadeTime = 0.6f;

        [Header("Pacing")]
        [SerializeField, Min(0f)] private float firstWaveDelay = 2f;
        [SerializeField, Min(0f)] private float timeBetweenWaves = 5f;
        [Tooltip("Health restored to the player after each cleared wave.")]
        [SerializeField, Min(0f)] private float healBetweenWaves = 30f;
        [SerializeField] private string victoryMessage = "KASABA KURTARILDI";
        [SerializeField, Min(0f)] private float victoryDelay = 1.5f;
        [Tooltip("Scene loaded after the last wave. Empty: the run ends with the victory screen.")]
        [SerializeField] private string nextScene = "";
        [SerializeField] private string levelCompleteMessage = "BÖLÜM TAMAMLANDI!";
        [Tooltip("Level number saved as finished when the last wave is cleared (unlocks the next one).")]
        [SerializeField, Min(1)] private int levelNumber = 1;
        [Tooltip("Off: clearing the last wave does not end the level (no victory, no next scene, not saved as finished); play goes on.")]
        [SerializeField] private bool endLevelOnClear = true;
        [SerializeField] private string areaClearedMessage = "ALAN GÜVENDE!";

        private readonly List<EnemyController> _alive = new List<EnemyController>();
        private Phase _phase = Phase.WaitingForStart;
        private int _waveIndex = -1;
        private int _waveSize;
        private int _spawnedThisWave;
        private int _killedThisWave;
        private float _nextEventAt;
        private int _lastCountdownSecond = -1;
        private int _lastSpawnIndex = -1;
        private Transform _player;
        private Health _playerHealth;

        /// <summary>1-based number of the current wave, 0 before the first.</summary>
        /// <summary>True once the last wave has been beaten.</summary>
        public bool AllWavesCleared => _phase == Phase.Finished;

        /// <summary>Counts every wave as already beaten (coming back to a level that was cleared).</summary>
        public void MarkCleared()
        {
            if (waves.Length > 0)
            {
                _waveIndex = waves.Length - 1;
                _waveSize = Difficulty.Soldiers(waves[_waveIndex].enemyCount);
                _killedThisWave = _waveSize;
            }

            _phase = Phase.Finished;
            ProgressChanged?.Invoke();
        }
        public int CurrentWave => _waveIndex + 1;
        public int WaveCount => waves.Length;
        public int EnemiesInWave => _waveIndex >= 0 ? _waveSize : 0;
        public int EnemiesLeftInWave => Mathf.Max(0, EnemiesInWave - _killedThisWave);

        /// <summary>Raised whenever wave number or kill count changes.</summary>
        public event Action ProgressChanged;

        /// <summary>Big centre-screen message (text, seconds to show).</summary>
        public event Action<string, float> Announced;

        private void OnEnable()
        {
            EnemyController.AnyDied += HandleEnemyDied;
        }

        private void OnDisable()
        {
            EnemyController.AnyDied -= HandleEnemyDied;
        }

        private void Start()
        {
            PlayerCombat player = FindFirstObjectByType<PlayerCombat>();
            if (player != null)
            {
                _player = player.transform;
                _playerHealth = player.GetComponent<Health>();
            }

            if (enemyPrefab == null || waves.Length == 0)
            {
                Debug.LogWarning($"{nameof(CombatDirector)}: no enemy prefab or no waves set, waves are disabled.", this);
                _phase = Phase.Finished;
            }

            ProgressChanged?.Invoke();
        }

        private void Update()
        {
            if (!GameManager.IsGameplayActive || _phase == Phase.Finished)
            {
                return;
            }

            switch (_phase)
            {
                case Phase.WaitingForStart:
                    BeginCountdown(firstWaveDelay);
                    break;

                case Phase.Countdown:
                    TickCountdown();
                    break;

                case Phase.Fighting:
                    TickSpawning();
                    break;
            }
        }

        // ---------------------------------------------------------------- waves

        private void BeginCountdown(float seconds)
        {
            _phase = Phase.Countdown;
            _nextEventAt = Time.time + seconds;
            _lastCountdownSecond = -1;
        }

        private void TickCountdown()
        {
            float remaining = _nextEventAt - Time.time;
            int second = Mathf.CeilToInt(remaining);

            // Only count down out loud for later waves; the first one starts with its title.
            if (_waveIndex >= 0 && second != _lastCountdownSecond && second > 0 && second <= 3)
            {
                _lastCountdownSecond = second;
                Announced?.Invoke($"HAZIRLAN {second}...", 0.9f);
            }

            if (remaining <= 0f)
            {
                StartWave(_waveIndex + 1);
            }
        }

        private void StartWave(int index)
        {
            _waveIndex = index;
            _waveSize = Difficulty.Soldiers(waves[index].enemyCount);
            _spawnedThisWave = 0;
            _killedThisWave = 0;
            _nextEventAt = Time.time + 0.8f;
            _phase = Phase.Fighting;

            Announced?.Invoke(index == waves.Length - 1 ? $"SON DALGA" : $"DALGA {index + 1}", 2f);
            ProgressChanged?.Invoke();
        }

        private void TickSpawning()
        {
            Wave wave = waves[_waveIndex];
            _alive.RemoveAll(e => e == null || e.IsDead);

            bool moreToSpawn = _spawnedThisWave < _waveSize;
            if (moreToSpawn && _alive.Count < wave.maxAlive + Difficulty.MoreAtOnce && Time.time >= _nextEventAt)
            {
                Spawn(wave);
                _spawnedThisWave++;
                _nextEventAt = Time.time + wave.spawnInterval * Difficulty.SpawnWait;
            }
        }

        private void Spawn(Wave wave)
        {
            Vector3 position = PickSpawnPoint();
            GameObject go = Instantiate(enemyPrefab, position, Quaternion.identity);
            go.name = $"Soldier (Wave {CurrentWave})";

            if (go.TryGetComponent(out Health health) && !Mathf.Approximately(wave.healthMultiplier, 1f))
            {
                health.SetMaxHealth(health.Max * wave.healthMultiplier, true);
            }

            if (go.TryGetComponent(out EnemyController enemy))
            {
                enemy.ScaleDamage(wave.damageMultiplier);
                if (soldiersJumpObstacles > 0f) enemy.EnableObstacleJumping(soldiersJumpObstacles);
                enemy.Hunt();
                _alive.Add(enemy);
            }

            if (go.TryGetComponent(out HitFlash flash))
            {
                flash.FadeIn(spawnFadeTime);
            }
        }

        private Vector3 PickSpawnPoint()
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                return transform.position;
            }

            float playerX = _player != null ? _player.position.x : 0f;
            var candidates = new List<int>();
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] != null && Mathf.Abs(spawnPoints[i].position.x - playerX) >= minSpawnDistanceFromPlayer)
                {
                    candidates.Add(i);
                }
            }

            if (candidates.Count == 0)
            {
                // Everything is close: use the farthest one.
                int farthest = 0;
                for (int i = 1; i < spawnPoints.Length; i++)
                {
                    if (Mathf.Abs(spawnPoints[i].position.x - playerX) > Mathf.Abs(spawnPoints[farthest].position.x - playerX))
                    {
                        farthest = i;
                    }
                }

                candidates.Add(farthest);
            }

            // Avoid the same point twice in a row when there is a choice, so they come from both sides.
            if (candidates.Count > 1)
            {
                candidates.Remove(_lastSpawnIndex);
            }

            _lastSpawnIndex = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            return spawnPoints[_lastSpawnIndex].position;
        }

        private void HandleEnemyDied(EnemyController enemy)
        {
            if (!_alive.Remove(enemy) || _phase != Phase.Fighting)
            {
                return;
            }

            _killedThisWave++;
            ProgressChanged?.Invoke();

            if (_killedThisWave < _waveSize)
            {
                return;
            }

            if (_waveIndex + 1 >= waves.Length)
            {
                _phase = Phase.Finished;
                if (!endLevelOnClear)
                {
                    if (_playerHealth != null && _playerHealth.IsAlive && healBetweenWaves > 0f)
                    {
                        _playerHealth.Heal(healBetweenWaves * Difficulty.Healing);
                    }

                    Announced?.Invoke(areaClearedMessage, 2.5f);
                    return;
                }

                LevelProgress.MarkCompleted(levelNumber);
                if (!string.IsNullOrEmpty(nextScene))
                {
                    Announced?.Invoke(levelCompleteMessage, victoryDelay + 1f);
                    Invoke(nameof(GoToNextLevel), victoryDelay + 1f);
                    return;
                }

                Announced?.Invoke("ZAFER!", victoryDelay);
                Invoke(nameof(Win), victoryDelay);
                return;
            }

            if (_playerHealth != null && _playerHealth.IsAlive && healBetweenWaves > 0f)
            {
                _playerHealth.Heal(healBetweenWaves * Difficulty.Healing);
            }

            Announced?.Invoke($"DALGA {CurrentWave} TAMAM!", 2f);
            BeginCountdown(timeBetweenWaves);
        }

        private void GoToNextLevel()
        {
            if (GameManager.Exists && GameManager.Instance.State != GameState.GameOver)
            {
                GameManager.Instance.LoadLevel(nextScene);
            }
        }

        private void Win()
        {
            if (GameManager.Exists)
            {
                GameManager.Instance.EndGame(victoryMessage, true);
            }
        }

        private void OnDrawGizmos()
        {
            if (spawnPoints == null)
            {
                return;
            }

            Gizmos.color = new Color(0.8f, 0.2f, 0.3f);
            foreach (Transform point in spawnPoints)
            {
                if (point != null)
                {
                    Gizmos.DrawWireSphere(point.position, 0.6f);
                }
            }
        }
    }
}
