using System.Collections.Generic;
using System;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;

namespace DarkFantasy.Enemies
{
    /// <summary>
    /// The Komutan's reinforcements in the castle hall. The boss calls a wave; its soldiers come
    /// in a few at a time through the side doors (farthest from the hero first) and its flying
    /// robots jet in over the hall. The wave is over when every one of them is down.
    /// </summary>
    public class BossWaves : MonoBehaviour
    {
        [Serializable]
        public class Wave
        {
            [Min(0)] public int soldiers = 4;
            [Min(0)] public int robots = 3;
            [Tooltip("Never more than this many soldiers alive at once.")]
            [Min(1)] public int maxSoldiersAlive = 4;
            [Min(0f)] public float spawnInterval = 1.2f;
            [Min(0.1f)] public float soldierHealth = 1f;
            [Min(0.1f)] public float soldierDamage = 1f;
        }

        [SerializeField] private Wave[] waves = new Wave[0];

        [Header("Soldiers")]
        [SerializeField] private GameObject soldierPrefab = null;
        [SerializeField] private Transform[] soldierSpawns = new Transform[0];
        [SerializeField, Min(0f)] private float spawnFadeTime = 0.6f;

        [Header("Robots")]
        [Tooltip("An inactive robot in the scene, copied for each one a wave sends in.")]
        [SerializeField] private GameObject robotTemplate = null;
        [Tooltip("Routes, one per robot in turn: left x, right x, height, speed.")]
        [SerializeField] private Vector4[] robotRoutes = new Vector4[0];
        [SerializeField, Min(0f)] private float robotInterval = 0.9f;

        /// <summary>Raised with the wave's index when its last enemy falls.</summary>
        public event Action<int> WaveCleared;

        private readonly List<Health> _alive = new List<Health>();
        private Wave _wave;
        private int _waveIndex = -1;
        private int _soldiers, _robots;
        private int _soldiersSpawned, _robotsSpawned, _lastSpawn = -1;
        private float _nextSoldierAt, _nextRobotAt;
        private Transform _player;

        /// <summary>A wave is under way (some of it not yet spawned or still alive).</summary>
        public bool Busy => _wave != null;
        public int AliveCount { get { Prune(); return _alive.Count; } }
        /// <summary>Enemies of the wave under way that have still to come in.</summary>
        public int NotYetOut => _wave == null ? 0 : _soldiers - _soldiersSpawned + _robots - _robotsSpawned;
        public int WaveCount => waves.Length;

        private void Start()
        {
            PlayerCombat player = FindFirstObjectByType<PlayerCombat>();
            if (player != null) _player = player.transform;
            if (robotTemplate != null) robotTemplate.SetActive(false);
        }

        public void StartWave(int index)
        {
            if (index < 0 || index >= waves.Length) return;
            _waveIndex = index;
            _wave = waves[index];
            _soldiers = Difficulty.Soldiers(_wave.soldiers);
            _robots = Difficulty.Robots(_wave.robots);
            _soldiersSpawned = 0;
            _robotsSpawned = 0;
            _nextSoldierAt = Time.time + 0.8f;
            _nextRobotAt = Time.time + 0.4f;
        }

        private void Update()
        {
            if (_wave == null || !GameManager.IsGameplayActive) return;
            Prune();

            int soldiersAlive = 0;
            foreach (Health h in _alive) if (h.GetComponent<EnemyController>() != null) soldiersAlive++;

            if (_soldiersSpawned < _soldiers && soldiersAlive < _wave.maxSoldiersAlive + Difficulty.MoreAtOnce && Time.time >= _nextSoldierAt)
            {
                SpawnSoldier();
                _nextSoldierAt = Time.time + _wave.spawnInterval * Difficulty.SpawnWait;
            }

            if (_robotsSpawned < _robots && Time.time >= _nextRobotAt)
            {
                SpawnRobot();
                _nextRobotAt = Time.time + robotInterval;
            }

            bool allOut = _soldiersSpawned >= _soldiers && _robotsSpawned >= _robots;
            if (allOut && _alive.Count == 0)
            {
                int cleared = _waveIndex;
                _wave = null;
                WaveCleared?.Invoke(cleared);
            }
        }

        private void Prune()
        {
            _alive.RemoveAll(h => h == null || !h.IsAlive);
        }

        private void SpawnSoldier()
        {
            _soldiersSpawned++;
            if (soldierPrefab == null) return;
            GameObject go = Instantiate(soldierPrefab, PickSoldierSpawn(), Quaternion.identity);
            go.name = $"Soldier (Komutan Wave {_waveIndex + 1})";

            if (go.TryGetComponent(out Health health))
            {
                if (!Mathf.Approximately(_wave.soldierHealth, 1f)) health.SetMaxHealth(health.Max * _wave.soldierHealth, true);
                _alive.Add(health);
            }

            if (go.TryGetComponent(out EnemyController enemy))
            {
                enemy.ScaleDamage(_wave.soldierDamage);
                enemy.Hunt();
            }

            if (go.TryGetComponent(out HitFlash flash)) flash.FadeIn(spawnFadeTime);
        }

        private Vector3 PickSoldierSpawn()
        {
            if (soldierSpawns == null || soldierSpawns.Length == 0) return transform.position;
            float playerX = _player != null ? _player.position.x : 0f;

            // The two doors farthest from the hero, taking turns between them.
            var order = new List<int>();
            for (int i = 0; i < soldierSpawns.Length; i++) if (soldierSpawns[i] != null) order.Add(i);
            order.Sort((a, b) => Mathf.Abs(soldierSpawns[b].position.x - playerX).CompareTo(Mathf.Abs(soldierSpawns[a].position.x - playerX)));
            if (order.Count > 2) order.RemoveRange(2, order.Count - 2);
            if (order.Count > 1) order.Remove(_lastSpawn);
            _lastSpawn = order[0];
            return soldierSpawns[_lastSpawn].position;
        }

        private void SpawnRobot()
        {
            int n = _robotsSpawned++;
            if (robotTemplate == null || robotRoutes.Length == 0) return;
            Vector4 route = robotRoutes[n % robotRoutes.Length];
            // They fly in from the side of the hall away from the hero.
            float playerX = _player != null ? _player.position.x : 0f;
            float startX = Mathf.Abs(route.x - playerX) > Mathf.Abs(route.y - playerX) ? route.x : route.y;
            GameObject robot = Instantiate(robotTemplate, new Vector3(startX, route.z, 0f), Quaternion.identity, transform);
            robot.name = $"Flying Robot (Komutan Wave {_waveIndex + 1})";
            if (robot.TryGetComponent(out FlyingRobot flyer))
            {
                flyer.SetRoute(route.x, route.y, route.w, startX == route.x ? 0f : 0.5f);
            }

            if (robot.TryGetComponent(out RobotBomber bomber)) bomber.SetFirstDelay(2.2f + n * 0.7f);
            robot.SetActive(true);
            if (robot.TryGetComponent(out Health health)) _alive.Add(health);
        }
    }
}
