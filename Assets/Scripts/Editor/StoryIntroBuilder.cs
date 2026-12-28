using System.IO;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Adds the story page (white text on black, shown after "OYUNA BAŞLA" and before the first
    /// level) to the Town scene. Has its own check instead of a new SetupVersion, so adding it
    /// does not rebuild every other level.
    /// </summary>
    internal static class StoryIntroBuilder
    {
        private const string PageName = "Story Intro";
        private const string StoryText =
            "Ana karakterimiz yıllardır esir tutuluyordu.\n\n" +
            "Hapishanede çıkan kargaşada kaçmayı başarabildi.\n\n" +
            "Bir askerden kılıç ve kalkan aldıktan sonra komutanı öldürmeye yemin etti.\n\n" +
            "Gözü dönmüştü, tek amacı komutanı parçalara ayırmaktı.";

        internal static bool IsUpToDate()
        {
            return !File.Exists(TownLevelBuilder.ScenePath)
                   || File.ReadAllText(TownLevelBuilder.ScenePath).Contains("m_Name: " + PageName);
        }

        /// <summary>Adds the page to the saved Town scene; the caller saves open scenes first.</summary>
        internal static void Build()
        {
            string previousScene = EditorSceneManager.GetActiveScene().path;
            if (previousScene != TownLevelBuilder.ScenePath)
            {
                EditorSceneManager.OpenScene(TownLevelBuilder.ScenePath);
            }

            GameScreensUI screens = Object.FindFirstObjectByType<GameScreensUI>(FindObjectsInactive.Include);
            if (screens != null)
            {
                Apply(screens);
                var scene = EditorSceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[Setup] Story page added: it shows after OYUNA BAŞLA, before the first level.");
            }
            else
            {
                Debug.LogWarning("[Setup] No GameScreensUI in the Town scene; the story page was not added.");
            }

            if (!string.IsNullOrEmpty(previousScene) && previousScene != TownLevelBuilder.ScenePath)
            {
                EditorSceneManager.OpenScene(previousScene);
            }
        }

        /// <summary>Builds the page on this canvas (replacing an older one) and links it to the menu.</summary>
        internal static void Apply(GameScreensUI screens)
        {
            Transform old = screens.transform.Find(PageName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            GameObject root = TownLevelBuilder.CreatePanel(screens.transform, PageName, Color.black);
            root.transform.SetAsLastSibling();
            var group = root.AddComponent<CanvasGroup>();

            Text story = CreateText(root.transform, "Story", StoryText, TextAnchor.MiddleCenter, 1.8f);
            var storyRect = (RectTransform)story.transform;
            storyRect.anchorMin = Vector2.zero;
            storyRect.anchorMax = Vector2.one;
            storyRect.offsetMin = new Vector2(36f, 30f);
            storyRect.offsetMax = new Vector2(-36f, -20f);

            Text prompt = CreateText(root.transform, "Prompt", "DEVAM: ENTER", TextAnchor.LowerRight, 1f);
            var promptRect = (RectTransform)prompt.transform;
            promptRect.anchorMin = promptRect.anchorMax = promptRect.pivot = new Vector2(1f, 0f);
            promptRect.anchoredPosition = new Vector2(-10f, 8f);
            promptRect.sizeDelta = new Vector2(240f, 12f);

            var so = new SerializedObject(root.AddComponent<StoryIntro>());
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("story").objectReferenceValue = story;
            so.FindProperty("prompt").objectReferenceValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(false);

            var screensSo = new SerializedObject(screens);
            screensSo.FindProperty("storyIntro").objectReferenceValue = root.GetComponent<StoryIntro>();
            screensSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Text CreateText(Transform parent, string name, string content, TextAnchor anchor, float lineSpacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            // The pixel font with a proper capital İ, so the text can be changed freely.
            Font font = AssetDatabase.LoadAssetAtPath<Font>(Level4InteriorBuilder.DialogueFontPath);
            text.font = font != null ? font : ThemeBuilder.LoadFont();
            text.fontSize = 8;
            text.lineSpacing = lineSpacing;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
    }
}
