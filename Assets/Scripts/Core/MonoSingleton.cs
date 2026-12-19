using UnityEngine;

namespace DarkFantasy.Core
{
    /// <summary>
    /// Minimal scene-level singleton base. Keeps manager boilerplate in one place;
    /// the instance is whatever component exists in the loaded scene.
    /// </summary>
    public abstract class MonoSingleton<T> : MonoBehaviour where T : MonoSingleton<T>
    {
        public static T Instance { get; private set; }

        public static bool Exists => Instance != null;

        protected virtual void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"Duplicate {typeof(T).Name} on '{name}'; destroying the extra one.", this);
                Destroy(this);
                return;
            }

            Instance = (T)this;
        }

        protected virtual void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
