using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.CameraSystem;
using DarkFantasy.Core;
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
    /// Inside the Level 3 factory (the owner's painting): the hero comes in through the door on the
    /// left; the man sitting on a crate talks to him (a comic) and gives him the rifle, which he
    /// then carries on his back. No soldiers here.
    /// </summary>
    internal static class Level3InteriorBuilder
    {
        internal const string SceneName = "Level3Interior";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level3/InteriorBackground.png";
        private const string CutsceneFolder = "Assets/Art/Cutscene";
        private const string ComicName = "Comic Talk";

        // 1: the hall, the door on the left, the man with the rifle.
        // 2: map cropped and drawn smaller, camera zoomed in (the man was too big for the hero).
        // 3: no pixel-perfect camera here (it kept its own size): a fixed orthographic size.
        // 4: the left door leads back out to Level 3 once he has the rifle.
        // 5: the hidden dance room (Shift twice), far off in the same scene.
        private const int BuildVersion = 5;
        private static string VersionKey => "DarkFantasy.Level3InteriorVersion." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // The painting is 2720x1530; its top 205 rows (roof beams, where a HUD was painted) are cut
        // off, leaving 2720x1325. It is drawn 12 units tall with the camera zoomed in to match
        // (orthographic size 6), so the man on the crate is in scale with the hero.
        private const float MapHeight = 12f;
        private const float MapPixelHeight = 1325f;
        private const float MapPixelWidth = 2720f;
        private const float CameraSize = 6f;
        // Feet on the concrete floor, level with the sitting man's boots.
        private const float GroundPixelFromTop = 1180f;
        // Where he ends up after stepping out of the door.
        private const float PlayerStartX = 2.6f;
        // The grey double door on the left wall, in map pixels: left, top, right, bottom.
        private static readonly Rect DoorPixels = Rect.MinMaxRect(0f, 885f, 156f, 1085f);
        // The man on the crate: middle x and the top of his head, in map pixels.
        private const float ManPixelX = 912f;
        private const float ManHeadPixelY = 890f;

        // The hidden dance room (owner's painting and breakdance sheet, owner's song). The painting is
        // 2720x1530 at 70 px per unit (the doors come out a little taller than the hero); it is put far to
        // the right of the hall. He dances in the middle of the lit floor.
        private const string DanceRoomPath = "Assets/Art/Level3/DanceRoom.jpg";
        private const string DanceFramesPath = "Assets/Art/Hero/HeroDance.png";
        private const string DanceMusicPath = "Assets/Audio/Music/Depeche Mode - Ghosts Again (Official Video).mp3";
        private const float DanceRoomPixelsPerUnit = 70f;
        private static readonly Vector2 DanceRoomPixels = new Vector2(2720f, 1530f);   // a JPEG: the PNG size reader cannot tell
        private static readonly Vector2 DanceRoomOrigin = new Vector2(500f, 0f);
        private static readonly Vector2 DanceSpotPixels = new Vector2(1350f, 1390f);   // from the top-left
        private const float DanceCameraSize = 9f;
        // Dance sheet: 8 frames of 320x344 at the source size, feet 3 px up; the hero's head is 1.76
        // times bigger in the game pictures, so 181 / 1.76 px per unit.
        private const int DanceFrameWidth = 320, DanceFrameHeight = 344;
        private const float DancePixelsPerUnit = 181f / 1.76f;
        // Windmill spins three times round, push off, the two freezes, the closing pose; then again.
        private static readonly int[] DanceSequence = { 0, 1, 2, 3, 1, 2, 3, 1, 2, 3, 4, 5, 6, 7 };
        private static readonly float[] DanceDurations = { 0.12f, 0.09f, 0.09f, 0.09f, 0.09f, 0.09f, 0.09f, 0.09f, 0.09f, 0.09f, 0.2f, 0.75f, 0.65f, 1.1f };

        private static readonly string[] TownOnlyRoots =
        {
            "Background", "Lamp Lights", "Level", "Winter Buildings", "Townsfolk", "Props",
            "World Bounds", CombatSetupBuilder.SpawnRootName,
        };

        [MenuItem("Dark Fantasy/Build Level 3 Interior (Factory Hall)", priority = 5)]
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

        private static string PanelPath(int index) => $"{CutsceneFolder}/Talk{index + 1}.png";
        private static float WorldX(float px) => px * MapHeight / MapPixelHeight;
        private static float WorldY(float py) => MapHeight * (1f - py / MapPixelHeight);

        internal static void Build()
        {
            if (!File.Exists(TownLevelBuilder.ScenePath))
            {
                Debug.LogWarning("[Level 3 Interior] The Town scene is missing; build it first.");
                return;
            }

            string previousScene = EditorSceneManager.GetActiveScene().path;
            ThemeBuilder.ImportSprite(MapPath, MapPixelHeight / MapHeight, 4096, SpriteAlignment.BottomLeft);
            for (int i = 0; i < 4; i++)
            {
                ThemeBuilder.ImportSprite(PanelPath(i), 100f, 2048);
            }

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

            // No soldiers in the hall.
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
            CreateDoor();
            ComicCutscene comic = Level2Builder.CreateCutscene(ComicName, PanelPath, false);
            if (comic != null)
            {
                var comicSo = new SerializedObject(comic);
                // Fade back to the hall afterwards: play goes on with the rifle.
                comicSo.FindProperty("stayOnScreenAtEnd").boolValue = false;
                comicSo.FindProperty("startHint").stringValue = "DEVAM: ENTER";
                comicSo.ApplyModifiedPropertiesWithoutUndo();
            }

            CreateMan(comic);
            CreateDanceRoom();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettingsAfterLevel3();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 3 Interior] Factory hall built: in through the left door, the man gives the rifle.");

            string reopen = !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) ? previousScene : TownLevelBuilder.ScenePath;
            if (reopen != ScenePath)
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        private static void CreateMap()
        {
            var go = new GameObject("Factory Hall");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(MapPath);
            renderer.sortingOrder = -100;
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            if (unlit != null)
            {
                renderer.sharedMaterial = unlit;
            }

            renderer.color = new Color(0.9f, 0.9f, 0.92f);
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

            camera.orthographicSize = CameraSize;
            // The pixel-perfect camera only zooms in whole steps, so its view (and the size it sets)
            // changes with the screen and would show past this short map: a fixed size instead.
            if (camera.TryGetComponent(out UnityEngine.Rendering.Universal.PixelPerfectCamera pixelPerfect))
            {
                Object.DestroyImmediate(pixelPerfect);
            }

            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * 16f / 9f;
            camera.transform.position = new Vector3(Mathf.Max(PlayerStartX, halfWidth), halfHeight, -10f);
            camera.backgroundColor = new Color(0.12f, 0.11f, 0.12f);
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

        /// <summary>The door he comes in by: he steps out of it when the scene starts, and once he
        /// has the rifle E in front of it takes him back out to the factory yard.</summary>
        private static void CreateDoor()
        {
            float left = WorldX(DoorPixels.xMin), right = WorldX(DoorPixels.xMax);
            float top = WorldY(DoorPixels.yMin), bottom = WorldY(DoorPixels.yMax);
            var go = new GameObject("Entrance Door");
            LevelDoor door = go.AddComponent<LevelDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("door").rectValue = new Rect(left, bottom, right - left, top - bottom);
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.FindProperty("usable").boolValue = true;
            so.FindProperty("opensWithRifle").boolValue = true;
            so.FindProperty("nextScene").stringValue = Level3Builder.SceneName;
            so.FindProperty("openMessage").stringValue = string.Empty;
            so.FindProperty("useHint").stringValue = "E: DIŞARI ÇIK";
            so.FindProperty("useRange").floatValue = 1.6f;
            so.FindProperty("arriveOnStart").boolValue = true;
            so.FindProperty("sizeAtDoor").floatValue = 0.85f;
            so.FindProperty("walkInTime").floatValue = 0.9f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateMan(ComicCutscene comic)
        {
            var go = new GameObject("Rifle Man");
            NpcTalk talk = go.AddComponent<NpcTalk>();
            var so = new SerializedObject(talk);
            so.FindProperty("markerPosition").vector2Value = new Vector2(WorldX(ManPixelX), WorldY(ManHeadPixelY) + 0.6f);
            so.FindProperty("comic").objectReferenceValue = comic;
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateDanceRoom()
        {
            if (!File.Exists(DanceRoomPath) || !File.Exists(DanceFramesPath))
            {
                Debug.LogWarning("[Level 3 Interior] Dance room art missing; no dance room.");
                return;
            }

            ThemeBuilder.ImportSprite(DanceRoomPath, DanceRoomPixelsPerUnit, 4096, SpriteAlignment.BottomLeft);
            Vector2 roomPixels = DanceRoomPixels;
            float width = roomPixels.x / DanceRoomPixelsPerUnit, height = roomPixels.y / DanceRoomPixelsPerUnit;

            AssetDatabase.ImportAsset(DanceFramesPath, ImportAssetOptions.ForceSynchronousImport);
            EditorBuildUtility.ImportSpriteStrip(DanceFramesPath, "hero_dance", DanceFrameWidth, DanceFrameHeight, DancePixelsPerUnit,
                new Vector2(0.5f, 3f / DanceFrameHeight));
            if (AssetImporter.GetAtPath(DanceFramesPath) is TextureImporter frameImporter)
            {
                frameImporter.filterMode = FilterMode.Bilinear;
                frameImporter.SaveAndReimport();
            }

            Sprite[] frames = EditorBuildUtility.LoadSlicedSprites(DanceFramesPath);

            AudioClip music = null;
            if (File.Exists(DanceMusicPath))
            {
                AssetDatabase.ImportAsset(DanceMusicPath, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(DanceMusicPath) is AudioImporter audioImporter)
                {
                    AudioImporterSampleSettings settings = audioImporter.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.Streaming;
                    audioImporter.defaultSampleSettings = settings;
                    audioImporter.SaveAndReimport();
                }

                music = AssetDatabase.LoadAssetAtPath<AudioClip>(DanceMusicPath);
            }

            var root = new GameObject("Dance Room");
            root.transform.position = DanceRoomOrigin;
            var picture = new GameObject("Disco");
            picture.transform.SetParent(root.transform, false);
            var renderer = picture.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(DanceRoomPath);
            renderer.sortingOrder = -100;
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            if (unlit != null) renderer.sharedMaterial = unlit;

            Vector2 spot = DanceRoomOrigin + new Vector2(DanceSpotPixels.x, roomPixels.y - DanceSpotPixels.y) / DanceRoomPixelsPerUnit;
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            AddBox(root.transform, "Dance Floor", new Vector2(DanceRoomOrigin.x + width / 2f, spot.y - 2f), new Vector2(width, 4f), groundLayer);

            DanceRoom room = root.AddComponent<DanceRoom>();
            var so = new SerializedObject(room);
            so.FindProperty("roomBounds").rectValue = new Rect(DanceRoomOrigin.x, DanceRoomOrigin.y, width, height);
            so.FindProperty("danceSpot").vector2Value = spot;
            so.FindProperty("cameraSize").floatValue = DanceCameraSize;
            SerializedProperty frameList = so.FindProperty("frames");
            frameList.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++) frameList.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            SerializedProperty sequence = so.FindProperty("sequence");
            sequence.arraySize = DanceSequence.Length;
            SerializedProperty durations = so.FindProperty("durations");
            durations.arraySize = DanceDurations.Length;
            for (int i = 0; i < DanceSequence.Length; i++)
            {
                sequence.GetArrayElementAtIndex(i).intValue = DanceSequence[i];
                durations.GetArrayElementAtIndex(i).floatValue = DanceDurations[i];
            }

            so.FindProperty("music").objectReferenceValue = music;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettingsAfterLevel3()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int previous = scenes.FindIndex(s => s.path == Level3Builder.ScenePath);
            scenes.Insert(previous >= 0 ? previous + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
