using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.CameraSystem;
using DarkFantasy.Core;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Level 3: the snowy factory yard (the owner's painting). Built from the saved Town scene like
    /// Level 2, keeping the Town's wave director and its soldiers: three waves, 13 soldiers in all.
    /// Clearing them does not end the level (owner's wish): play goes on.
    /// </summary>
    internal static class Level3Builder
    {
        internal const string SceneName = "Level3";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level3/Level3Background.png";

        // 1: factory yard, ground only, 13 soldiers in 3 waves that do not end the level.
        // 2: health hearts on the snow, moving every 12 seconds (as in Level 2).
        // 3: the painted factory door opens once the soldiers are beaten (the inside comes later).
        // 4: far fewer hearts: one at a time (owner's wish).
        // 5: the door leads into the factory hall (Level3Interior).
        // 6: coming back out of the hall puts him at this door, waves already beaten.
        // 7: with the rifle, the right end of the yard leads on to Level 4.
        private const int BuildVersion = 7;
        private static string VersionKey => "DarkFantasy.Level3Version." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // The painting is 2720x1530, drawn 20 units tall like Level 2's (35.6 units wide).
        private const float MapHeight = 20f;
        private const float MapPixelHeight = 1530f;
        private const float MapPixelWidth = 2720f;
        // Feet on the snow just in front of the rails.
        private const float GroundPixelFromTop = 1450f;
        private const float PlayerStartX = 3f;

        // Soldiers drop in from both edges and the middle of the yard.
        private static readonly float[] SpawnX = { 2f, 18f, 33.5f };
        private const float SpawnHeight = 2f;

        // Health hearts: only one out at a time (owner wanted them rare here), on one of these spots (x).
        // The painted double door ("Б.Б." above it) in map pixels: left, top, right, bottom.
        private static readonly Rect DoorPixels = Rect.MinMaxRect(1481f, 1045f, 1621f, 1187f);

        private static readonly float[] HeartX = { 5f, 9f, 13f, 17f, 21f, 25f, 29f, 33f };

        // count, at most alive, seconds between spawns, health and damage multipliers: 13 in all.
        private static readonly (int count, int alive, float interval, float health, float damage)[] Waves =
        {
            (4, 3, 1.4f, 1f, 1f),
            (4, 3, 1.2f, 1.1f, 1.05f),
            (5, 4, 1.1f, 1.2f, 1.1f),
        };

        // Town objects that do not belong in the factory yard. The wave director stays.
        private static readonly string[] TownOnlyRoots =
        {
            "Background", "Lamp Lights", "Level", "Winter Buildings", "Townsfolk", "Props",
            "World Bounds", CombatSetupBuilder.SpawnRootName,
        };

        [MenuItem("Dark Fantasy/Build Level 3 (Factory)", priority = 4)]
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

        /// <summary>Builds the scene from the saved Town scene; the caller saves open scenes first.</summary>
        internal static void Build()
        {
            if (!File.Exists(TownLevelBuilder.ScenePath))
            {
                Debug.LogWarning("[Level 3] The Town scene is missing; build it first.");
                return;
            }

            string previousScene = EditorSceneManager.GetActiveScene().path;
            ThemeBuilder.ImportSprite(MapPath, MapPixelHeight / MapHeight, 4096, SpriteAlignment.BottomLeft);

            if (File.Exists(ScenePath))
            {
                AssetDatabase.DeleteAsset(ScenePath);
            }

            AssetDatabase.CopyAsset(TownLevelBuilder.ScenePath, ScenePath);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (TownOnlyRoots.Contains(root.name))
                {
                    Object.DestroyImmediate(root);
                }
            }

            float width = MapHeight * MapPixelWidth / MapPixelHeight;
            float groundY = MapHeight * (1f - GroundPixelFromTop / MapPixelHeight);

            CreateMap();
            CreateGround(width, groundY);
            PlacePlayerAndCamera(width, groundY);
            SetStartState();
            SetUpWaves(groundY);
            CreateHearts(groundY);
            CreateDoor();
            CreateExit(width, groundY);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettingsAfterLevel2();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 3] Factory yard built: 13 soldiers in 3 waves; the Komutan's fall leads here.");

            string reopen = !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) ? previousScene : TownLevelBuilder.ScenePath;
            if (reopen != ScenePath)
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        private static void CreateMap()
        {
            var go = new GameObject("Factory Yard");
            go.transform.position = Vector3.zero;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(MapPath);
            renderer.sortingOrder = -100;
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            if (unlit != null)
            {
                renderer.sharedMaterial = unlit;
            }

            renderer.color = new Color(0.86f, 0.86f, 0.9f);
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
            if (layer >= 0)
            {
                go.layer = layer;
            }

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
            if (camera == null)
            {
                return;
            }

            if (camera.TryGetComponent(out CameraFollow2D follow))
            {
                var so = new SerializedObject(follow);
                so.FindProperty("bounds").rectValue = new Rect(0f, 0f, width, MapHeight);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * 16f / 9f;
            camera.transform.position = new Vector3(Mathf.Max(PlayerStartX, halfWidth), halfHeight, -10f);
            camera.backgroundColor = new Color(0.2f, 0.23f, 0.28f);
            EditorUtility.SetDirty(camera);
        }

        /// <summary>Straight into play: reached from Level 2 or the level select, never the title.</summary>
        private static void SetStartState()
        {
            GameManager manager = Object.FindFirstObjectByType<GameManager>();
            if (manager == null)
            {
                return;
            }

            var so = new SerializedObject(manager);
            so.FindProperty("initialState").enumValueIndex = (int)GameState.Playing;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetUpWaves(float groundY)
        {
            CombatDirector director = Object.FindFirstObjectByType<CombatDirector>();
            if (director == null)
            {
                Debug.LogWarning("[Level 3] The Town scene has no wave director; no soldiers were added.");
                return;
            }

            var root = new GameObject(CombatSetupBuilder.SpawnRootName);
            var points = new Transform[SpawnX.Length];
            for (int i = 0; i < SpawnX.Length; i++)
            {
                var point = new GameObject($"Spawn {i + 1}");
                point.transform.SetParent(root.transform, false);
                point.transform.position = new Vector3(SpawnX[i], groundY + SpawnHeight, 0f);
                points[i] = point.transform;
            }

            var so = new SerializedObject(director);
            so.FindProperty("nextScene").stringValue = string.Empty;
            so.FindProperty("levelNumber").intValue = 3;
            so.FindProperty("endLevelOnClear").boolValue = false;

            SerializedProperty waves = so.FindProperty("waves");
            waves.arraySize = Waves.Length;
            for (int i = 0; i < Waves.Length; i++)
            {
                SerializedProperty wave = waves.GetArrayElementAtIndex(i);
                wave.FindPropertyRelative("enemyCount").intValue = Waves[i].count;
                wave.FindPropertyRelative("maxAlive").intValue = Waves[i].alive;
                wave.FindPropertyRelative("spawnInterval").floatValue = Waves[i].interval;
                wave.FindPropertyRelative("healthMultiplier").floatValue = Waves[i].health;
                wave.FindPropertyRelative("damageMultiplier").floatValue = Waves[i].damage;
            }

            SerializedProperty spawnList = so.FindProperty("spawnPoints");
            spawnList.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++)
            {
                spawnList.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateHearts(float groundY)
        {
            var go = new GameObject("Health Hearts");
            HeartPickups hearts = go.AddComponent<HeartPickups>();
            var so = new SerializedObject(hearts);
            so.FindProperty("heartSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Level2Builder.HeartPath);
            so.FindProperty("activeCount").intValue = 1;
            SerializedProperty list = so.FindProperty("spots");
            list.arraySize = HeartX.Length;
            for (int i = 0; i < HeartX.Length; i++)
            {
                list.GetArrayElementAtIndex(i).vector2Value = new Vector2(HeartX[i], groundY);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The right end of the yard: once he has the rifle, walking off it goes to Level 4.</summary>
        private static void CreateExit(float width, float groundY)
        {
            var go = new GameObject("Exit To Level 4");
            EdgeExit exit = go.AddComponent<EdgeExit>();
            var so = new SerializedObject(exit);
            so.FindProperty("exitX").floatValue = width - 1.2f;
            so.FindProperty("groundY").floatValue = groundY;
            so.FindProperty("nextScene").stringValue = Level4Builder.SceneName;
            so.FindProperty("completesLevel").intValue = 3;
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateDoor()
        {
            float left = DoorPixels.xMin * MapHeight / MapPixelHeight;
            float right = DoorPixels.xMax * MapHeight / MapPixelHeight;
            float top = MapHeight * (1f - DoorPixels.yMin / MapPixelHeight);
            float bottom = MapHeight * (1f - DoorPixels.yMax / MapPixelHeight);

            var go = new GameObject("Factory Door");
            LevelDoor levelDoor = go.AddComponent<LevelDoor>();
            var so = new SerializedObject(levelDoor);
            so.FindProperty("director").objectReferenceValue = Object.FindFirstObjectByType<CombatDirector>();
            so.FindProperty("door").rectValue = new Rect(left, bottom, right - left, top - bottom);
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.FindProperty("nextScene").stringValue = Level3InteriorBuilder.SceneName;
            // Coming back out of the hall: he steps out of this door, no soldiers again.
            so.FindProperty("returnFrom").stringValue = Level3InteriorBuilder.SceneName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettingsAfterLevel2()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int previous = scenes.FindIndex(s => s.path == Level2Builder.ScenePath);
            if (previous < 0)
            {
                previous = scenes.FindIndex(s => s.path == TownLevelBuilder.ScenePath);
            }

            scenes.Insert(previous >= 0 ? previous + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
