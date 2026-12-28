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
    /// Level 4: the bunker gate at night (the owner's painting). The hero walks on the iron platform
    /// in front of the gate, drawn in scale with it; the whole painting is in view. Four waves of
    /// soldiers (from both deck ends and the gate); the sandbag pile on the right of the deck is an
    /// obstacle the hero and the soldiers jump over (and take cover behind: bullets stop in it).
    /// Reached from the right end of the Level 3 yard once he has the rifle, or from the level select.
    /// </summary>
    internal static class Level4Builder
    {
        internal const string SceneName = "Level4";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level4/Level4Background.png";

        // 1: the bunker gate, the iron platform to walk on.
        // 2: four waves of soldiers; the right sandbag pile is a solid obstacle they jump over.
        // 3: the left sandbag pile is an obstacle too; a rare health heart on the deck.
        // 4: once the waves are beaten, E at the iron gate leads into the bunker (Level4Interior).
        private const int BuildVersion = 4;
        private static string VersionKey => "DarkFantasy.Level4Version." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // The painting is 2720x1530 (its painted HUD removed). The hero (2.9 units) should stand about
        // 200 px tall on the platform, so the map is drawn 1530 / 200 * 2.9 = 22.2 units tall, and the
        // camera shows all of it (orthographic size = half that).
        private const float MapPixelHeight = 1530f;
        private const float MapPixelWidth = 2720f;
        private const float HeroPixelHeight = 200f;
        private const float HeroUnits = 2.9f;
        private const float MapHeight = MapPixelHeight / HeroPixelHeight * HeroUnits;
        // Feet in the middle of the platform deck (its top runs from 1195 to 1290 px).
        private const float GroundPixelFromTop = 1255f;
        // The deck's ends (past them are the railings and the stairs down): x in map pixels.
        private const float DeckLeftPixel = 120f;
        private const float DeckRightPixel = 2610f;
        private const float PlayerStartPixel = 330f;

        // The two sandbag piles on the deck (crates behind them): left, right, top in map pixels.
        // Their front stacks top out near 1195-1200 px and the back ones near 1167 px.
        private static readonly (float left, float right, float top)[] SandbagPixels =
        {
            (680f, 820f, 1185f),
            (1745f, 1875f, 1180f),
        };

        // The iron double gate of the bunker, in map pixels: left, top, right, bottom.
        private static readonly Rect GatePixels = Rect.MinMaxRect(1204f, 858f, 1517f, 1092f);

        // Health hearts: only one out at a time, and a taken one only comes back (somewhere else)
        // after HeartEvery seconds, so they stay rare. Spots (map pixels) on the deck, off the sandbags.
        private static readonly float[] HeartPixels = { 330f, 560f, 1000f, 1240f, 1500f, 2000f, 2250f, 2480f };
        private const float HeartEvery = 30f;
        // Soldiers clear obstacles up to this tall (units).
        private const float SoldierJumpHeight = 2f;

        // Soldiers come from both deck ends and out of the bunker gate (x in map pixels).
        private static readonly float[] SpawnPixels = { 210f, 1360f, 2520f };
        private const float SpawnHeight = 2f;

        // count, at most alive, seconds between spawns, health and damage multipliers: 22 in all.
        private static readonly (int count, int alive, float interval, float health, float damage)[] Waves =
        {
            (4, 3, 1.4f, 1.1f, 1.05f),
            (5, 3, 1.3f, 1.2f, 1.1f),
            (6, 4, 1.2f, 1.3f, 1.15f),
            (7, 4, 1.1f, 1.4f, 1.2f),
        };

        private static readonly string[] TownOnlyRoots =
        {
            "Background", "Lamp Lights", "Level", "Winter Buildings", "Townsfolk", "Props",
            "World Bounds", CombatSetupBuilder.SpawnRootName,
        };

        [MenuItem("Dark Fantasy/Build Level 4 (Bunker)", priority = 6)]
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

        private static float Units(float px) => px * MapHeight / MapPixelHeight;

        internal static void Build()
        {
            if (!File.Exists(TownLevelBuilder.ScenePath))
            {
                Debug.LogWarning("[Level 4] The Town scene is missing; build it first.");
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
            CreateGate();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettingsAfterLevel3();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 4] Bunker gate built: 22 soldiers in 4 waves, two sandbag piles to jump over, a rare heart.");

            string reopen = !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) ? previousScene : TownLevelBuilder.ScenePath;
            if (reopen != ScenePath)
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        private static void CreateMap()
        {
            var go = new GameObject("Bunker Gate");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(MapPath);
            renderer.sortingOrder = -100;
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            if (unlit != null)
            {
                renderer.sharedMaterial = unlit;
            }

            renderer.color = new Color(0.92f, 0.92f, 0.95f);
        }

        private static void CreateGround(float width, float groundY)
        {
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            var root = new GameObject("World Bounds");
            AddBox(root.transform, "Platform", new Vector2(width / 2f, groundY - 2f), new Vector2(width + 2f, 4f), groundLayer);
            // Walls at the deck's ends, so he stays on the platform.
            float left = Units(DeckLeftPixel), right = Units(DeckRightPixel);
            AddBox(root.transform, "Left", new Vector2(left - 0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);
            AddBox(root.transform, "Right", new Vector2(right + 0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);

            // The sandbags: solid from the deck up to their top, so he has to jump over (or onto) them.
            for (int i = 0; i < SandbagPixels.Length; i++)
            {
                float bagLeft = Units(SandbagPixels[i].left), bagRight = Units(SandbagPixels[i].right);
                float bagTop = MapHeight * (1f - SandbagPixels[i].top / MapPixelHeight);
                float bottom = groundY - 0.5f;
                AddBox(root.transform, i == 0 ? "Sandbags Left" : "Sandbags Right",
                    new Vector2((bagLeft + bagRight) / 2f, (bagTop + bottom) / 2f),
                    new Vector2(bagRight - bagLeft, bagTop - bottom), groundLayer);
            }
        }

        /// <summary>The iron gate: once every wave is beaten, E in front of it walks him into the bunker;
        /// coming back out of it he steps out of the gate, waves already beaten.</summary>
        private static void CreateGate()
        {
            float left = Units(GatePixels.xMin), right = Units(GatePixels.xMax);
            float top = MapHeight * (1f - GatePixels.yMin / MapPixelHeight);
            float bottom = MapHeight * (1f - GatePixels.yMax / MapPixelHeight);

            var go = new GameObject("Bunker Gate Door");
            LevelDoor levelDoor = go.AddComponent<LevelDoor>();
            var so = new SerializedObject(levelDoor);
            so.FindProperty("director").objectReferenceValue = Object.FindFirstObjectByType<CombatDirector>();
            so.FindProperty("door").rectValue = new Rect(left, bottom, right - left, top - bottom);
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.FindProperty("nextScene").stringValue = Level4InteriorBuilder.SceneName;
            so.FindProperty("returnFrom").stringValue = Level4InteriorBuilder.SceneName;
            so.FindProperty("useRange").floatValue = 2.2f;
            so.FindProperty("sizeAtDoor").floatValue = 0.7f;
            so.FindProperty("returnStopOffset").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateHearts(float groundY)
        {
            var go = new GameObject("Health Hearts");
            HeartPickups hearts = go.AddComponent<HeartPickups>();
            var so = new SerializedObject(hearts);
            so.FindProperty("heartSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Level2Builder.HeartPath);
            so.FindProperty("activeCount").intValue = 1;
            so.FindProperty("relocateEvery").floatValue = HeartEvery;
            SerializedProperty list = so.FindProperty("spots");
            list.arraySize = HeartPixels.Length;
            for (int i = 0; i < HeartPixels.Length; i++)
            {
                list.GetArrayElementAtIndex(i).vector2Value = new Vector2(Units(HeartPixels[i]), groundY);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetUpWaves(float groundY)
        {
            CombatDirector director = Object.FindFirstObjectByType<CombatDirector>();
            if (director == null)
            {
                Debug.LogWarning("[Level 4] The Town scene has no wave director; no soldiers were added.");
                return;
            }

            var root = new GameObject(CombatSetupBuilder.SpawnRootName);
            var points = new Transform[SpawnPixels.Length];
            for (int i = 0; i < SpawnPixels.Length; i++)
            {
                var point = new GameObject($"Spawn {i + 1}");
                point.transform.SetParent(root.transform, false);
                point.transform.position = new Vector3(Units(SpawnPixels[i]), groundY + SpawnHeight, 0f);
                points[i] = point.transform;
            }

            var so = new SerializedObject(director);
            so.FindProperty("nextScene").stringValue = string.Empty;
            so.FindProperty("levelNumber").intValue = 4;
            so.FindProperty("endLevelOnClear").boolValue = false;
            so.FindProperty("soldiersJumpObstacles").floatValue = SoldierJumpHeight;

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
            float startX = Units(PlayerStartPixel);
            if (player != null)
            {
                Transform root = player.transform.root;
                root.position = new Vector3(startX, groundY + 0.05f, 0f);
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

            // The whole painting in view: a fixed size instead of the pixel-perfect camera's whole steps.
            camera.orthographicSize = MapHeight / 2f;
            if (camera.TryGetComponent(out UnityEngine.Rendering.Universal.PixelPerfectCamera pixelPerfect))
            {
                Object.DestroyImmediate(pixelPerfect);
            }

            camera.transform.position = new Vector3(width / 2f, MapHeight / 2f, -10f);
            camera.backgroundColor = new Color(0.1f, 0.12f, 0.16f);
            EditorUtility.SetDirty(camera);
        }

        private static void SetStartState()
        {
            GameManager manager = Object.FindFirstObjectByType<GameManager>();
            if (manager == null) return;
            var so = new SerializedObject(manager);
            so.FindProperty("initialState").enumValueIndex = (int)GameState.Playing;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettingsAfterLevel3()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int previous = scenes.FindIndex(s => s.path == Level3InteriorBuilder.ScenePath);
            if (previous < 0) previous = scenes.FindIndex(s => s.path == Level3Builder.ScenePath);
            scenes.Insert(previous >= 0 ? previous + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
