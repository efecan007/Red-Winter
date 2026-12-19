using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Core
{
    /// <summary>
    /// Weapons the hero owns. For now only the rifle from the man in the factory hall (Level 3): it
    /// comes with 40 rounds and there is no reloading, so when they are gone it cannot fire any more.
    /// Once given it is saved (PlayerPrefs) and stays with the hero for the rest of the game, also when
    /// a later level is opened from the level select. It is only carried in the factory and the levels
    /// after it; in Level 1 and Level 2 it is put aside (still owned) and comes back afterwards.
    /// Level 3 itself is the exception: whenever Level 3 is started (level select, next level, a new
    /// run) the hero has to talk to the man in the factory again to get it; he then hands it over
    /// with 40 rounds.
    /// </summary>
    public static class WeaponInventory
    {
        public const int RifleRounds = 40;
        /// <summary>Most rounds he can carry (ammo crates can take him over the 40 he starts with).</summary>
        public const int MaxRounds = 99;

        private const string OwnedKey = "KizilKis.Rifle.Owned";
        private const string AmmoKey = "KizilKis.Rifle.Ammo";

        // Scenes where the hero does NOT carry the rifle (the title, Level 1, Level 2). Every other
        // scene, later levels included, has it once it is owned.
        private static readonly string[] NoRifleScenes = { "MainMenu", "Town", "Level2" };

        private static bool _owned;
        private static int _rifleAmmo;
        private static bool _allowedHere;
        // Got from the man during the current visit of Level 3 (not saved).
        private static bool _givenThisRun;
        private static string _lastScene;

        // The factory: the rifle has to be picked up here again on every visit.
        private static readonly string[] FactoryScenes = { "Level3", "Level3Interior" };

        public static event Action Changed;

        /// <summary>The hero carries the rifle in this scene.</summary>
        public static bool HasRifle => _owned && _allowedHere;
        /// <summary>The rifle was given to the hero (saved), wherever they are now.</summary>
        public static bool OwnsRifle => _owned;
        public static int RifleAmmo => HasRifle ? _rifleAmmo : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LoadOnStart()
        {
            Changed = null;
            PlayerPrefs.DeleteKey("KizilKis.HasRifle"); // old key, no longer used
            _owned = PlayerPrefs.GetInt(OwnedKey, 0) == 1;
            _rifleAmmo = Mathf.Clamp(PlayerPrefs.GetInt(AmmoKey, 0), 0, MaxRounds);
            _givenThisRun = false;
            _lastScene = SceneManager.GetActiveScene().name;
            _allowedHere = AllowedIn(_lastScene);
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            Application.quitting -= Save;
            Application.quitting += Save;
        }

        private static bool AllowedIn(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || Array.IndexOf(NoRifleScenes, sceneName) >= 0) return false;
            return Array.IndexOf(FactoryScenes, sceneName) < 0 || _givenThisRun;
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            // Coming into the factory from anywhere else starts a new visit: the man has it again.
            bool fromFactory = _lastScene != null && Array.IndexOf(FactoryScenes, _lastScene) >= 0;
            if (Array.IndexOf(FactoryScenes, scene.name) >= 0 && !fromFactory) _givenThisRun = false;
            _lastScene = scene.name;
            _allowedHere = AllowedIn(scene.name);
            Save();
            Changed?.Invoke();
        }

        /// <summary>The man in the factory hands it over, loaded with 40 rounds (once per visit of Level 3).</summary>
        public static void GiveRifle()
        {
            if (_givenThisRun) return;
            _givenThisRun = true;
            _owned = true;
            _rifleAmmo = RifleRounds;
            if (Array.IndexOf(FactoryScenes, SceneManager.GetActiveScene().name) >= 0) _allowedHere = true;
            Save();
            Changed?.Invoke();
        }

        /// <summary>Rounds from an ammo crate, added to what is left (up to <see cref="MaxRounds"/>).
        /// Nothing happens if he has no rifle.</summary>
        public static bool AddAmmo(int rounds)
        {
            if (!_owned || rounds <= 0) return false;
            _rifleAmmo = Mathf.Min(MaxRounds, _rifleAmmo + rounds);
            Save();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Uses one round; false when there is none left.</summary>
        public static bool TakeRound()
        {
            if (!HasRifle || _rifleAmmo <= 0) return false;
            _rifleAmmo--;
            PlayerPrefs.SetInt(AmmoKey, _rifleAmmo);
            return true;
        }

        /// <summary>Takes the rifle away for good (also from the save).</summary>
        public static void Clear()
        {
            _owned = false;
            _rifleAmmo = 0;
            Save();
            Changed?.Invoke();
        }

        private static void Save()
        {
            PlayerPrefs.SetInt(OwnedKey, _owned ? 1 : 0);
            PlayerPrefs.SetInt(AmmoKey, _rifleAmmo);
            PlayerPrefs.Save();
        }
    }
}
