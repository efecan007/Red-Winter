using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.CameraSystem;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Enemies;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds Level 5 (the fortress, the owner's painting, its painted HUD removed) from the Town
    /// scene. The hero arrives from the red door upstairs in Level 4; a two-page comic plays (the
    /// Komutan, with Artun and the man from the factory hall at his side, tells him their help was
    /// all his plan), then the Komutan's last fight starts in front of the gate.
    /// </summary>
    internal static class Level5Builder
    {
        internal const string SceneName = "Level5";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level5/Level5Background.png";
        private const string CutsceneFolder = "Assets/Art/Cutscene";
        private const string PageOneName = "Comic Fortress 1";
        private const string PageTwoName = "Comic Fortress 2";
        private static string PageOnePanel(int index) => $"{CutsceneFolder}/FinalA{index + 1}.png";
        private static string PageTwoPanel(int index) => $"{CutsceneFolder}/FinalB{index + 1}.png";
        private const string RageName = "Comic Rage";
        private static string RagePanel(int index) => $"{CutsceneFolder}/Rage{index + 1}.png";

        // 1: the fortress, the two-page comic, the Komutan's last fight.
        private const int BuildVersion = 4; // 4: boss bar top-right; 2: rage comic at half health; 3: then the fight moves into the castle
        private static string VersionKey => "DarkFantasy.Level5Version." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // Same size and scale as Level 2's painting: 2720x1530 drawn 20 units tall.
        private const float MapHeight = 20f;
        private const float MapPixelHeight = 1530f;
        private const float MapPixelWidth = 2720f;
        // Feet on the dirt road in front of the concrete blocks.
        private const float GroundPixelFromTop = 1390f;
        private const float PlayerStartX = 3f;
        // He waits in front of the gate; stronger than in Level 2 (his "strongest self").
        private const float BossPixelX = 1250f;
        private const float BossHealth = 6500f;
        private static readonly float[] HeartX = { 5f, 11f, 22f, 30f };

        [MenuItem("Dark Fantasy/Build Level 5 (Fortress)", priority = 9)]
        public static void BuildMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Dark Fantasy", "Stop Play mode first, then run this again.", "OK");
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Build();
            }
        }

        internal static bool IsUpToDate()
        {
            return File.Exists(ScenePath) && EditorPrefs.GetString(VersionKey, string.Empty) == Stamp;
        }

        internal static void Build()
        {
            if (!File.Exists(TownLevelBuilder.ScenePath))
            {
                Debug.LogWarning("[Level 5] The Town scene is missing; build it first.");
                return;
            }

            string previousScene = EditorSceneManager.GetActiveScene().path;
            ThemeBuilder.ImportSprite(MapPath, MapPixelHeight / MapHeight, 4096, SpriteAlignment.BottomLeft);
            for (int i = 0; i < 4; i++)
            {
                ThemeBuilder.ImportSprite(PageOnePanel(i), 100f, 2048);
                ThemeBuilder.ImportSprite(PageTwoPanel(i), 100f, 2048);
                ThemeBuilder.ImportSprite(RagePanel(i), 100f, 2048);
            }

            if (File.Exists(ScenePath))
            {
                AssetDatabase.DeleteAsset(ScenePath);
            }

            AssetDatabase.CopyAsset(TownLevelBuilder.ScenePath, ScenePath);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (Level4InteriorBuilder.TownOnlyRoots.Contains(root.name))
                {
                    Object.DestroyImmediate(root);
                }
            }

            foreach (CombatDirector director in Object.FindObjectsByType<CombatDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(director);
            }

            float width = MapHeight * MapPixelWidth / MapPixelHeight;
            float groundY = WorldY(GroundPixelFromTop);

            CreateMap();
            CreateGround(width, groundY);
            PlacePlayerAndCamera(width, groundY);
            SetStartState();
            CreateComic();
            // His last fight: no scene after it, the run ends with the victory screen.
            BossController boss = Level2Builder.CreateBossAt(new Vector2(WorldX(BossPixelX), groundY), width, BossHealth, string.Empty, null, 5);
            CreateRageComic(boss);
            Level2Builder.CreateBossBar();
            CreateHearts(groundY);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 5] Fortress built: comic, then the Komutan's last fight.");

            string reopen = !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) ? previousScene : TownLevelBuilder.ScenePath;
            if (reopen != ScenePath)
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        private static float WorldX(float pixelX) => pixelX * MapHeight / MapPixelHeight;
        private static float WorldY(float pixelY) => MapHeight * (1f - pixelY / MapPixelHeight);

        private static void CreateMap()
        {
            var go = new GameObject("Fortress");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(MapPath);
            renderer.sortingOrder = -100;
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            if (unlit != null) renderer.sharedMaterial = unlit;
            renderer.color = new Color(0.88f, 0.88f, 0.92f);
        }

        private static void CreateGround(float width, float groundY)
        {
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            var root = new GameObject("World Bounds");
            AddBox(root.transform, "Ground", new Vector2(width / 2f, groundY - 2f), new Vector2(width + 2f, 4f), groundLayer);
            AddBox(root.transform, "Left", new Vector2(-0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);
            AddBox(root.transform, "Right", new Vector2(width + 0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);
        }

        private static void AddBox(Transform parent, string name, Vector2 position, Vector2 size, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            if (layer >= 0) go.layer = layer;
            go.AddComponent<BoxCollider2D>().size = size;
        }

        private static void PlacePlayerAndCamera(float width, float groundY)
        {
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                Transform root = player.transform.root;
                root.position = new Vector3(PlayerStartX, groundY + 0.05f, 0f);
                EditorUtility.SetDirty(root);
            }

            Camera camera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (camera == null) return;

            if (camera.TryGetComponent(out CameraFollow2D follow))
            {
                var so = new SerializedObject(follow);
                so.FindProperty("bounds").rectValue = new Rect(0f, 0f, width, MapHeight);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * 16f / 9f;
            camera.transform.position = new Vector3(Mathf.Max(PlayerStartX, halfWidth), halfHeight, -10f);
            camera.backgroundColor = new Color(0.16f, 0.17f, 0.24f);
            EditorUtility.SetDirty(camera);
        }

        private static void SetStartState()
        {
            GameManager manager = Object.FindFirstObjectByType<GameManager>();
            if (manager == null) return;
            var so = new SerializedObject(manager);
            so.FindProperty("initialState").enumValueIndex = (int)GameState.Cutscene;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Two pages in the level 2 layout: the first plays as the scene starts, the second
        /// follows it, and closing the second starts the fight.</summary>
        private static void CreateComic()
        {
            ComicCutscene first = Level2Builder.CreateCutscene(PageOneName, PageOnePanel, true);
            ComicCutscene second = Level2Builder.CreateCutscene(PageTwoName, PageTwoPanel, false);
            if (first == null || second == null) return;

            var so = new SerializedObject(first);
            so.FindProperty("nextPage").objectReferenceValue = second;
            so.FindProperty("startHint").stringValue = "DEVAM: ENTER";
            so.ApplyModifiedPropertiesWithoutUndo();

            so = new SerializedObject(second);
            so.FindProperty("startHint").stringValue = "BAŞLA: ENTER";
            so.FindProperty("firstPanelDelay").floatValue = 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>One page at half health: only the Komutan speaks ("BENİ YENEMEYECEKSİN!"); when it
        /// closes the fight moves into the castle (Level5Inside) for phase 2.</summary>
        private static void CreateRageComic(BossController boss)
        {
            ComicCutscene rage = Level2Builder.CreateCutscene(RageName, RagePanel, false);
            if (rage == null || boss == null) return;

            var so = new SerializedObject(rage);
            // It stays up while the castle hall fades in over it.
            so.FindProperty("stayOnScreenAtEnd").boolValue = true;
            so.FindProperty("startHint").stringValue = "DEVAM: ENTER";
            so.FindProperty("firstPanelDelay").floatValue = 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();

            so = new SerializedObject(boss);
            so.FindProperty("rageComic").objectReferenceValue = rage;
            so.FindProperty("phase2Scene").stringValue = Level5InsideBuilder.SceneName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateHearts(float groundY)
        {
            var go = new GameObject("Health Hearts");
            HeartPickups hearts = go.AddComponent<HeartPickups>();
            var so = new SerializedObject(hearts);
            so.FindProperty("heartSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Level2Builder.HeartPath);
            so.FindProperty("activeCount").intValue = 2;
            SerializedProperty list = so.FindProperty("spots");
            list.arraySize = HeartX.Length;
            for (int i = 0; i < HeartX.Length; i++)
            {
                list.GetArrayElementAtIndex(i).vector2Value = new Vector2(HeartX[i], groundY);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int previous = scenes.FindIndex(s => s.path == Level4UpperBuilder.ScenePath);
            scenes.Insert(previous >= 0 ? previous + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
