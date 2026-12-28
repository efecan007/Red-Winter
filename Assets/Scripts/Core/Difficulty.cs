using System;
using UnityEngine;

namespace DarkFantasy.Core
{
    /// <summary>
    /// The chosen difficulty, kept between runs. Easy is the game as it was made: every number here
    /// is then 1 (or 0 extra). Hard changes these numbers only, so this is the place to tune it.
    /// They are read when they are used, so a switch works at once, even in the middle of a fight
    /// (only the size of a wave that has already begun stays as it was).
    /// </summary>
    public static class Difficulty
    {
        private const string Key = "KizilKis.Hard";
        private static int _hard = -1;

        /// <summary>Raised after the difficulty was switched.</summary>
        public static event Action Changed;

        public static bool IsHard
        {
            get
            {
                if (_hard < 0) _hard = PlayerPrefs.GetInt(Key, 0);
                return _hard == 1;
            }
            set
            {
                if (value == IsHard) return;
                _hard = value ? 1 : 0;
                PlayerPrefs.SetInt(Key, _hard);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static string Name => IsHard ? "ZOR" : "KOLAY";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _hard = -1;
            Changed = null;
        }

        // ---- The hero -----------------------------------------------------------------------

        /// <summary>Every hit he takes.</summary>
        public static float HeroDamageTaken => IsHard ? 1.25f : 1f;

        /// <summary>Hearts, and the health he gets back between waves.</summary>
        public static float Healing => IsHard ? 0.75f : 1f;

        /// <summary>Time until the hearts come back.</summary>
        public static float HeartWait => IsHard ? 1.4f : 1f;

        // ---- Soldiers and robots ------------------------------------------------------------

        /// <summary>Hits on soldiers, robots and the Komutan: hard ones take a third more to bring down.</summary>
        public static float EnemyDamageTaken => IsHard ? 0.75f : 1f;

        public static float SoldierSpeed => IsHard ? 1.15f : 1f;

        /// <summary>Pause between a soldier's shots, his aiming time and how long a hit stuns him.</summary>
        public static float SoldierWait => IsHard ? 0.8f : 1f;
        public static float SoldierAim => IsHard ? 0.85f : 1f;
        public static float SoldierStun => IsHard ? 0.75f : 1f;

        /// <summary>Pause between a robot's bombs, and the warning before each throw.</summary>
        public static float RobotWait => IsHard ? 0.65f : 1f;
        public static float RobotWarning => IsHard ? 0.8f : 1f;

        // ---- Waves --------------------------------------------------------------------------

        /// <summary>How many soldiers a wave has.</summary>
        public static int Soldiers(int easy) => IsHard ? Mathf.CeilToInt(easy * 1.4f) : easy;
        public static int Robots(int easy) => IsHard && easy > 0 ? easy + 1 : easy;

        /// <summary>How many more of them may be out at once.</summary>
        public static int MoreAtOnce => IsHard ? 1 : 0;
        public static float SpawnWait => IsHard ? 0.75f : 1f;

        // ---- The Komutan --------------------------------------------------------------------

        /// <summary>His moves and walk; and the pause in which he thinks what to do next.</summary>
        public static float BossSpeed => IsHard ? 1.12f : 1f;
        public static float BossThinking => IsHard ? 0.65f : 1f;
    }
}
