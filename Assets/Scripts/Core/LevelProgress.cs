using UnityEngine;

namespace DarkFantasy.Core
{
    /// <summary>
    /// Saved progress across runs (PlayerPrefs): the highest level finished, which unlocks the
    /// next one on the level select screen, plus the kill records it shows.
    /// </summary>
    public static class LevelProgress
    {
        private const string CompletedKey = "KizilKis.LevelsCompleted";
        private const string BestKillsKey = "KizilKis.BestKills";
        private const string TotalKillsKey = "KizilKis.TotalKills";

        /// <summary>Number of the highest level finished (0 = none).</summary>
        public static int Completed => PlayerPrefs.GetInt(CompletedKey, 0);

        /// <summary>Most enemies killed in one run.</summary>
        public static int BestKills => PlayerPrefs.GetInt(BestKillsKey, 0);

        /// <summary>Enemies killed in all runs together.</summary>
        public static int TotalKills => PlayerPrefs.GetInt(TotalKillsKey, 0);

        /// <summary>Level 1 is always open; every other level opens when the one before it is finished.</summary>
        public static bool IsUnlocked(int level) => level <= 1 || Completed >= level - 1;

        public static bool IsCompleted(int level) => Completed >= level;

        public static void MarkCompleted(int level)
        {
            if (level > Completed)
            {
                PlayerPrefs.SetInt(CompletedKey, level);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Called on each kill with the run's kill count so far.</summary>
        public static void RecordKill(int killsThisRun)
        {
            PlayerPrefs.SetInt(TotalKillsKey, TotalKills + 1);
            if (killsThisRun > BestKills)
            {
                PlayerPrefs.SetInt(BestKillsKey, killsThisRun);
            }
        }
    }
}
