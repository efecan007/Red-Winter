using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkFantasy.Managers
{
    /// <summary>
    /// Fades the screen to black, loads a scene, then fades back in. Creates its own overlay
    /// canvas the first time it is used and keeps it across scene loads.
    /// </summary>
    public class SceneFader : MonoBehaviour
    {
        private static SceneFader _instance;

        private Image _curtain;
        private bool _busy;

        public static void FadeToScene(string sceneName, float fadeOutTime = 0.9f, float fadeInTime = 0.9f)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"Scene '{sceneName}' is not in Build Settings, so it cannot be loaded.");
                return;
            }

            Ensure();
            if (!_instance._busy)
            {
                _instance.StartCoroutine(_instance.Run(sceneName, fadeOutTime, fadeInTime));
            }
        }

        private static void Ensure()
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("Scene Fader");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;

            var curtain = new GameObject("Curtain", typeof(RectTransform));
            curtain.transform.SetParent(go.transform, false);
            var rect = (RectTransform)curtain.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            _instance = go.AddComponent<SceneFader>();
            _instance._curtain = curtain.AddComponent<Image>();
            _instance._curtain.color = new Color(0f, 0f, 0f, 0f);
            _instance._curtain.raycastTarget = false;
        }

        private IEnumerator Run(string sceneName, float fadeOutTime, float fadeInTime)
        {
            _busy = true;
            yield return Fade(0f, 1f, fadeOutTime);

            Time.timeScale = 1f;
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
            while (!load.isDone)
            {
                yield return null;
            }

            // One frame for the new scene's Start methods, so it fades in already set up.
            yield return null;
            yield return Fade(1f, 0f, fadeInTime);
            _busy = false;
        }

        private IEnumerator Fade(float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                _curtain.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / duration));
                yield return null;
            }

            _curtain.color = new Color(0f, 0f, 0f, to);
        }
    }
}
