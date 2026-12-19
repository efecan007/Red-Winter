using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds and opens the town scene automatically the first time the editor loads these
    /// scripts and the scene does not exist yet. After that it does nothing; rebuild through
    /// Dark Fantasy > Build Town Level.
    /// </summary>
    [InitializeOnLoad]
    internal static class TownLevelAutoBuild
    {
        private const string ScenePath = "Assets/Scenes/Town.unity";
        private const string SessionKey = "DarkFantasy.TownAutoBuildAttempted";

        static TownLevelAutoBuild()
        {
            if (SessionState.GetBool(SessionKey, false) || File.Exists(ScenePath))
            {
                return;
            }

            // Wait until the editor has finished importing and compiling.
            EditorApplication.delayCall += TryBuild;
        }

        private static void TryBuild()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryBuild;
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode || File.Exists(ScenePath))
            {
                return;
            }

            SessionState.SetBool(SessionKey, true);
            TownLevelBuilder.BuildTown();

            if (File.Exists(ScenePath) && EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath);
            }
        }
    }
}
