using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the web version (played in the phone's browser, or from its home screen) into
    /// Builds/Web. Needs the "Web Build Support" module. Phones have little memory, so for the web
    /// only, pictures are packed as ASTC and music stays compressed; the settings of the other
    /// platforms, and the project's own player settings, are left as they were.
    /// </summary>
    public static class WebBuilder
    {
        public const string OutputFolder = "Builds/Web";
        private const string Platform = "WebGL";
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
            WebGLTextureSubtarget textures = EditorUserBuildSettings.webGLBuildSubtarget;
            bool ok = false;
            try
            {
                PlayerSettings.productName = ThemeBuilder.GameTitle;
                PlayerSettings.WebGL.template = "PROJECT:KizilKis";
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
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
                Debug.Log($"[Web] {report.summary.result}: {report.summary.totalSize / 1000000} MB, "
                          + $"{report.summary.totalTime.TotalMinutes:F1} min, {report.summary.totalErrors} errors -> {Path.GetFullPath(OutputFolder)}");
            }
            finally
            {
                PlayerSettings.productName = product;
                PlayerSettings.WebGL.template = template;
                PlayerSettings.WebGL.compressionFormat = compression;
                PlayerSettings.WebGL.powerPreference = power;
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
}
