using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the web version (played in the phone's browser, or from its home screen) into
    /// Builds/Web. Needs the "Web Build Support" module. Phones have little memory, so for the web
    /// only, pictures are packed as ASTC and music stays compressed; the settings of the other
    /// platforms, and the project's own player settings, are left as they were.
    /// The web version may be put on the internet, so the commercial song never goes into it:
    /// the dance room plays one of the game's own songs there.
    /// </summary>
    public static class WebBuilder
    {
        public const string OutputFolder = "Builds/Web";
        private const string Platform = "WebGL";
        public const string CommercialSong = "Ghosts Again";
        public const string SongInstead = "Assets/Audio/Music/Iron_Under_Rain.mp3";
        // Paintings (over this many pixels) are packed a little tighter than the sprites.
        private const int PaintingPixels = 2000000;

        [MenuItem("Dark Fantasy/Build Web Version (Phone)")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                Debug.LogError("[Web] Unity Hub > Installs > Add modules > Web Build Support is needed.");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }

            PackPictures();
            PackMusic();

            string product = PlayerSettings.productName;
            string template = PlayerSettings.WebGL.template;
            WebGLCompressionFormat compression = PlayerSettings.WebGL.compressionFormat;
            WebGLPowerPreference power = PlayerSettings.WebGL.powerPreference;
            bool hashes = PlayerSettings.WebGL.nameFilesAsHashes;
            WebGLTextureSubtarget textures = EditorUserBuildSettings.webGLBuildSubtarget;
            bool ok = false;
            try
            {
                PlayerSettings.productName = ThemeBuilder.GameTitle;
                PlayerSettings.WebGL.template = "PROJECT:KizilKis";
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
                // The page keeps the files on the phone by name; a new build brings new names.
                PlayerSettings.WebGL.nameFilesAsHashes = true;
                EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC;

                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes
                        .Where(s => s.enabled && !s.path.EndsWith("/SampleScene.unity"))
                        .Select(s => s.path).ToArray(),
                    locationPathName = OutputFolder,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None,
                });
                ok = report.summary.result == BuildResult.Succeeded;
                if (ok && report.packedAssets.SelectMany(p => p.contents).Any(c => c.sourceAssetPath.Contains(CommercialSong)))
                {
                    Debug.LogError("[Web] The commercial song got into the build. Do not publish it.");
                    ok = false;
                }

                Debug.Log($"[Web] {report.summary.result}: {report.summary.totalSize / 1000000} MB, "
                          + $"{report.summary.totalTime.TotalMinutes:F1} min, {report.summary.totalErrors} errors -> {Path.GetFullPath(OutputFolder)}");
            }
            finally
            {
                PlayerSettings.productName = product;
                PlayerSettings.WebGL.template = template;
                PlayerSettings.WebGL.compressionFormat = compression;
                PlayerSettings.WebGL.powerPreference = power;
                PlayerSettings.WebGL.nameFilesAsHashes = hashes;
                EditorUserBuildSettings.webGLBuildSubtarget = textures;
            }

            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void PackPictures()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                    TextureImporterPlatformSettings web = importer.GetPlatformTextureSettings(Platform);
                    if (web.overridden) continue;
                    importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                    web.overridden = true;
                    web.maxTextureSize = importer.maxTextureSize;
                    web.format = width * height > PaintingPixels ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_4x4;
                    web.compressionQuality = 50;
                    importer.SetPlatformTextureSettings(web);
                    importer.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static void PackMusic()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer) || importer.ContainsSampleSettingsOverride(Platform)) continue;
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null || clip.length < 10f) continue;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.AAC;
                settings.quality = 0.6f;
                importer.SetOverrideSampleSettings(Platform, settings);
                importer.SaveAndReimport();
            }
        }
    }

    /// <summary>Swaps the commercial song in the web build's copy of the scene (the scene file stays as it is).</summary>
    public class WebSongSwap : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Environment.DanceRoom room in root.GetComponentsInChildren<Environment.DanceRoom>(true))
                {
                    var serialized = new SerializedObject(room);
                    serialized.FindProperty("music").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(WebBuilder.SongInstead);
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log("[Web] Dance room song swapped in " + scene.name);
                }
            }
        }
    }
}
