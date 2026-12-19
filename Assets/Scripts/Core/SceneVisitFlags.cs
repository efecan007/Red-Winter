using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Core
{
    /// <summary>
    /// Things done during one visit of a place (a talk that opened a ladder, an opened ammo crate):
    /// they hold while the hero goes between the scenes named with the flag (say the bunker and its
    /// yard), and are forgotten when he goes anywhere else (the menu, another level). Not saved.
    /// </summary>
    public static class SceneVisitFlags
    {
        private static readonly Dictionary<string, string[]> Flags = new Dictionary<string, string[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            Flags.Clear();
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        public static bool Has(string key) => !string.IsNullOrEmpty(key) && Flags.ContainsKey(key);

        /// <summary>Remembers <paramref name="key"/> while the hero stays in <paramref name="scenes"/>
        /// (the current scene is always one of them).</summary>
        public static void Set(string key, string[] scenes)
        {
            if (string.IsNullOrEmpty(key)) return;
            var list = new List<string>(scenes ?? Array.Empty<string>());
            string current = SceneManager.GetActiveScene().name;
            if (!list.Contains(current)) list.Add(current);
            Flags[key] = list.ToArray();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            var gone = new List<string>();
            foreach (KeyValuePair<string, string[]> flag in Flags)
            {
                if (Array.IndexOf(flag.Value, scene.name) < 0) gone.Add(flag.Key);
            }

            foreach (string key in gone) Flags.Remove(key);
        }
    }
}
