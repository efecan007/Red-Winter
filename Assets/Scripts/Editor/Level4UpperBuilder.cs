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
    /// The bunker's upper floor (the owner's painting, "ЭТАЖ 2 - СЕКТОР УПРАВЛЕНИЯ"). The hero
    /// comes up through the big door on the left, walks the rising walkway, the stairs up to the
    /// control room and the stairs down on its right to the deck by the red door. Under it all
    /// (as downstairs) a grated walkway, a ramp up to the deck and a ladder to the snow. The left
    /// door takes him back down to the bunker hall; the red door leads on (not made yet).
    /// Two jetpack robots fly back and forth over the hall and throw bombs at him (a red
    /// lock-on marker follows him, then the bomb lands on it). He can jump and cut them down.
    /// No soldiers yet.
    /// </summary>
    internal static class Level4UpperBuilder
    {
        internal const string SceneName = "Level4Upper";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level4/UpperBackground.png";

        // 1: the floor, its walkways and stairs; in and out by the left door, the red door (soon).
        // 2: no grip on the strips (steep stairs); SlopeHold keeps him still on them instead.
        // 3: two jetpack robots flying over the hall (the owner's robot and thrust frames).
        // 4: the robots throw bombs at him from their fists, onto a red lock-on marker.
        // 5: bigger bomb, marker and blast.
        // 6: they bomb more often (every 1.8-3 s each instead of 3.5-5.5 s).
        // 7: he can cut them down (Health 60, a hit box on the Enemy layer); they fall and explode.
        // 8: tougher: Health 140, and after each hit they jet up out of reach and throw back.
        // 9: bombs hurt more (30); the villain stands in the control room.
        // 10: once the robots are down, E in front of him: a talk, then both walk into the red door.
        // 11: the talk is a comic page (level 2 layout).
        // 12: the red door leads to Level 5 (the fortress).
        private const int BuildVersion = 12;
        private static string VersionKey => "DarkFantasy.Level4UpperVersion." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // Like the hall below: the 2720x1530 painting with its top 225 rows (a painted HUD) cut off,
        // the hero ~210 px tall in it, the full height (18 units) in view.
        private const float MapPixelHeight = 1305f;
        private const float MapPixelWidth = 2720f;
        private const float CropTop = 225f;
        private const float HeroPixelHeight = 210f;
        private const float HeroUnits = 2.9f;
        private const float MapHeight = MapPixelHeight / HeroPixelHeight * HeroUnits;

        // Map pixels below are in the uncropped painting (as measured).
        private const float LeftWallPixelX = 120f;
        private const float RightWallPixelX = 2700f;
        // The concrete landing in front of the left door (solid down to the bottom).
        private const float LandingPixelY = 1020f;
        private const float LandingEdgePixelX = 620f;
        // The snow at the bottom, right of the landing.
        private const float SnowPixelY = 1440f;

        // The walkways and stairs, each a one-way strip from (x0, y0) to (x1, y1).
        private static readonly (string name, float x0, float y0, float x1, float y1)[] Strips =
        {
            ("Upper Walkway", LandingEdgePixelX - 4f, LandingPixelY, 1000f, 952f),
            ("Crate Landing", 1000f, 952f, 1200f, 952f),
            ("Stairs Up", 1200f, 952f, 1380f, 855f),
            ("Control Room Floor", 1380f, 855f, 2160f, 855f),
            ("Stairs Down", 2160f, 855f, 2420f, 1090f),
            ("Deck", 2040f, 1092f, RightWallPixelX + 20f, 1092f),
            ("Ramp", 1720f, 1205f, 2040f, 1092f),
            ("Lower Walkway", 730f, 1205f, 1720f, 1205f),
        };
        private const float PlatformThickness = 0.3f;

        // The little ladder from the lower walkway to the snow.
        private const float LadderPixelX = 1590f;
        private const float LadderTopPixelY = 1205f;

        // The big door on the left (painted open): left, top, right, bottom.
        private static readonly Rect StairDoorPixels = Rect.MinMaxRect(185f, 560f, 470f, 1000f);
        private const float PlayerStartPixelX = 560f;
        // The red door on the right of the deck.
        private static readonly Rect RedDoorPixels = Rect.MinMaxRect(2500f, 861f, 2659f, 1088f);

        // The flying robots (the owner's robot, its baked flames cut out; 560 px tall, 3.4 units)
        // and the jetpack thrust frames (cut below their nozzle cap, top-centre pivot).
        private const string RobotPath = "Assets/Art/Level4/FlyingRobot.png";
        private const string ThrustFolder = "Assets/Art/Level4/Thrust";
        private const int ThrustFrameCount = 8;
        private const float RobotUnits = 3.4f;
        private const float RobotPixelsPerUnit = 560f / RobotUnits;
        private const float ThrustPixelsPerUnit = 330f;
        // The jetpack nozzles, in units from the robot's centre (measured on the full-size cut).
        private static readonly Vector2[] NozzleOffsets = { new Vector2(-0.97f, 0.50f), new Vector2(0.31f, 0.61f) };
        // Its turnaround (the owner's sheet, cut at the sheet's own size, centred like the robot
        // picture): its back, and its arm swinging across as it comes round to the right.
        private const string RobotBackPath = "Assets/Art/Level4/FlyingRobotBack.png";
        private const string RobotArmPath = "Assets/Art/Level4/FlyingRobotArm.png";
        private const float RobotTurnPixelsPerUnit = RobotPixelsPerUnit * 0.93f;
        private static readonly Vector2[] BackNozzleOffsets = { new Vector2(-0.93f, 0.36f), new Vector2(-0.33f, 0.29f) };
        // Each robot's route (painting px): from x, to x, height, speed, start phase.
        private static readonly (float x0, float x1, float y, float speed, float phase)[] Robots =
        {
            (950f, 1550f, 540f, 1.3f, 0.15f),
            (1750f, 2450f, 500f, 1.1f, 0.6f),
        };

        // Their bombs (the owner's bomb, its 8 tumbling frames, the 8 lock-on marker frames).
        private const string BombFolder = "Assets/Art/Level4/Bomb";
        private const string LockOnFolder = "Assets/Art/Level4/LockOn";
        private const float BombPixelsPerUnit = 200f;      // the bomb ~1 unit across in flight
        private const float HeldBombPixelsPerUnit = 245f;  // the same size in his fist
        private const float LockOnPixelsPerUnit = 80f;     // the marker ellipse ~2.6 units wide
        // The round fist (from the full-size cut), a little below its middle.
        private static readonly Vector2 FistOffset = new Vector2(-0.72f, -0.3f);
        private const float BombDamage = 30f;

        // The villain (the owner's art, 600 px tall): in the control room at the top of the right-hand
        // stairs, about as tall as the hero. Once the robots are down he is to be talked to (not yet).
        private const string VillainPath = "Assets/Art/Level4/Villain.png";
        private const float VillainUnits = 2.95f;
        private const float VillainPixelX = 1990f;
        private const float ControlRoomFloorPixelY = 855f;
        // The meeting comic (level 2 page layout): his and the hero's lines, then off to the red door.
        private const string MeetComicName = "Comic Meeting";
        private static string MeetPanelPath(int index) => $"Assets/Art/Cutscene/Meet{index + 1}.png";

        // Five or six sword cuts (20 / 25 / 40) bring one down; it jets up after each.
        private const float RobotHealth = 140f;
        // The hit box: his torso, helmet and thighs (not the jets, fist or cannon).
        private static readonly Vector2 RobotHitBoxSize = new Vector2(1.7f, 2.6f);
        private static readonly Vector2 RobotHitBoxOffset = new Vector2(0f, 0.15f);

        [MenuItem("Dark Fantasy/Build Level 4 Upper Floor", priority = 8)]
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

        private static float WorldX(float px) => px * MapHeight / MapPixelHeight;
        private static float WorldY(float paintingPy) => MapHeight * (1f - (paintingPy - CropTop) / MapPixelHeight);

        internal static void Build()
        {
            if (!File.Exists(TownLevelBuilder.ScenePath))
            {
                Debug.LogWarning("[Level 4 Upper] The Town scene is missing; build it first.");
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
            float landingY = WorldY(LandingPixelY);

            CreateMap();
            CreateGround(landingY);
            CreateLadder();
            PlacePlayerAndCamera(width, landingY);
            SetStartState();
            CreateStairDoor();
            LevelDoor redDoor = CreateRedDoor();
            CreateFlyingRobots();
            CreateVillain(redDoor);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettingsAfterInterior();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 4 Upper] Upper floor built: up from the bunker hall, control room, red door.");

            string reopen = !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) ? previousScene : TownLevelBuilder.ScenePath;
            if (reopen != ScenePath)
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        private static void CreateMap()
        {
            var go = new GameObject("Upper Floor");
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

        private static void CreateGround(float landingY)
        {
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            var root = new GameObject("World Bounds");
            float left = WorldX(LeftWallPixelX), right = WorldX(RightWallPixelX);
            float edge = WorldX(LandingEdgePixelX);
            float snowY = WorldY(SnowPixelY);
            float bottom = snowY - 4f;

            // The landing by the door: solid down to the bottom (a wall for the snow below it).
            Level4InteriorBuilder.AddBox(root.transform, "Landing", new Vector2((left - 1f + edge) / 2f, (landingY + bottom) / 2f), new Vector2(edge - left + 1f, landingY - bottom), groundLayer);
            Level4InteriorBuilder.AddBox(root.transform, "Snow Below", new Vector2((edge + right + 1f) / 2f, snowY - 2f), new Vector2(right + 1f - edge, 4f), groundLayer);

            // Walkways, stairs, the control room floor, the deck and the ramp: thin one-way strips
            // (stood on from above, passed from below). No grip: the stairs are steep and friction
            // would stop him going up them; SlopeHold on the hero keeps him from sliding down instead.
            foreach (var strip in Strips)
            {
                Vector2 a = new Vector2(WorldX(strip.x0), WorldY(strip.y0));
                Vector2 b = new Vector2(WorldX(strip.x1), WorldY(strip.y1));
                var go = new GameObject(strip.name);
                go.transform.SetParent(root.transform, false);
                if (groundLayer >= 0) go.layer = groundLayer;
                var polygon = go.AddComponent<PolygonCollider2D>();
                Vector2 down = Vector2.down * PlatformThickness;
                polygon.points = new[] { a, b, b + down, a + down };
                // Down + jump drops off them (the only way down to the lower walkway and the snow).
                Level4InteriorBuilder.MakeOneWay(go, true);
            }

            Level4InteriorBuilder.AddBox(root.transform, "Left", new Vector2(left - 0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);
            Level4InteriorBuilder.AddBox(root.transform, "Right", new Vector2(right + 0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);
        }

        private static void CreateLadder()
        {
            var go = new GameObject("Snow Ladder");
            float bottom = WorldY(SnowPixelY);
            go.transform.position = new Vector3(WorldX(LadderPixelX), bottom, 0f);
            Ladder ladder = go.AddComponent<Ladder>();
            var so = new SerializedObject(ladder);
            so.FindProperty("bottomY").floatValue = bottom + 0.08f;
            so.FindProperty("topY").floatValue = WorldY(LadderTopPixelY);
            so.FindProperty("grabRange").floatValue = 0.7f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void PlacePlayerAndCamera(float width, float landingY)
        {
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            float startX = WorldX(PlayerStartPixelX);
            if (player != null)
            {
                Transform root = player.transform.root;
                root.position = new Vector3(startX, landingY + 0.05f, 0f);
                if (player.GetComponent<PlayerLadder>() == null)
                {
                    player.gameObject.AddComponent<PlayerLadder>();
                }

                if (player.GetComponent<SlopeHold>() == null)
                {
                    player.gameObject.AddComponent<SlopeHold>();
                }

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

            camera.orthographicSize = MapHeight / 2f;
            if (camera.TryGetComponent(out UnityEngine.Rendering.Universal.PixelPerfectCamera pixelPerfect))
            {
                Object.DestroyImmediate(pixelPerfect);
            }

            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * 16f / 9f;
            camera.transform.position = new Vector3(Mathf.Max(startX, halfWidth), halfHeight, -10f);
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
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

        private static Rect ToWorld(Rect pixels)
        {
            float left = WorldX(pixels.xMin), right = WorldX(pixels.xMax);
            float top = WorldY(pixels.yMin), bottom = WorldY(pixels.yMax);
            return new Rect(left, bottom, right - left, top - bottom);
        }

        /// <summary>The big door on the left: he comes up through it, and E in front of it takes
        /// him back down to the bunker hall (out of its door at the back of the deck).</summary>
        private static void CreateStairDoor()
        {
            var go = new GameObject("Stair Door");
            LevelDoor door = go.AddComponent<LevelDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("door").rectValue = ToWorld(StairDoorPixels);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(Level4InteriorBuilder.DialogueFontPath);
            so.FindProperty("font").objectReferenceValue = font != null ? font : ThemeBuilder.LoadFont();
            so.FindProperty("usable").boolValue = true;
            so.FindProperty("startsOpen").boolValue = true;
            so.FindProperty("nextScene").stringValue = Level4InteriorBuilder.SceneName;
            so.FindProperty("openMessage").stringValue = string.Empty;
            so.FindProperty("useHint").stringValue = "E: AŞAĞI İN";
            so.FindProperty("useRange").floatValue = 1.8f;
            so.FindProperty("arriveOnStart").boolValue = true;
            so.FindProperty("sizeAtDoor").floatValue = 0.85f;
            so.FindProperty("walkInTime").floatValue = 0.9f;
            // Painted standing open on a lit corridor: no dark doorway over it.
            so.FindProperty("insideColor").colorValue = new Color(0f, 0f, 0f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The red door on the right: what is behind it is not made yet.</summary>
        private static LevelDoor CreateRedDoor()
        {
            var go = new GameObject("Red Door");
            LevelDoor door = go.AddComponent<LevelDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("door").rectValue = ToWorld(RedDoorPixels);
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.FindProperty("usable").boolValue = true;
            so.FindProperty("startsOpen").boolValue = true;
            so.FindProperty("nextScene").stringValue = string.Empty;
            so.FindProperty("openMessage").stringValue = string.Empty;
            so.FindProperty("useRange").floatValue = 1.3f;
            so.FindProperty("reachBelow").floatValue = 1.5f;
            so.FindProperty("sizeAtDoor").floatValue = 0.85f;
            so.FindProperty("walkInTime").floatValue = 0.9f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }

        /// <summary>Two robots flying over the hall, behind the hero, jetpack flames looping.</summary>
        private static void CreateFlyingRobots()
        {
            var root = new GameObject("Flying Robots");
            for (int r = 0; r < Robots.Length; r++)
            {
                var route = Robots[r];
                // The two robots take turns rather than throwing together.
                CreateRobot(root.transform, "Flying Robot " + (r + 1), new Vector3(WorldX(route.x0), WorldY(route.y), 0f),
                    WorldX(route.x0), WorldX(route.x1), route.speed, route.phase, 2f + r * 1.2f);
            }
        }

        /// <summary>One bombing robot (the owner's art, flames, bombs, health, hit box), flying between
        /// minX and maxX at the height it is placed. Also used for the castle hall's waves.</summary>
        internal static GameObject CreateRobot(Transform parent, string name, Vector3 position, float minX, float maxX, float speed, float phase, float firstDelay)
        {
            ThemeBuilder.ImportSprite(RobotPath, RobotPixelsPerUnit, 1024, SpriteAlignment.Center);
            ThemeBuilder.ImportSprite(RobotBackPath, RobotTurnPixelsPerUnit, 1024, SpriteAlignment.Center);
            ThemeBuilder.ImportSprite(RobotArmPath, RobotTurnPixelsPerUnit, 1024, SpriteAlignment.Center);
            var frames = new Sprite[ThrustFrameCount];
            for (int i = 0; i < ThrustFrameCount; i++)
            {
                string path = ThrustFolder + "/Thrust_" + i + ".png";
                ThemeBuilder.ImportSprite(path, ThrustPixelsPerUnit, 512, SpriteAlignment.TopCenter);
                frames[i] = EditorBuildUtility.LoadSprite(path);
            }

            Sprite[] bombFrames = ImportFrames(BombFolder + "/Bomb_", BombPixelsPerUnit);
            Sprite[] lockOnFrames = ImportFrames(LockOnFolder + "/LockOn_", LockOnPixelsPerUnit);
            ThemeBuilder.ImportSprite(BombFolder + "/BombHeld.png", HeldBombPixelsPerUnit, 512, SpriteAlignment.Center);
            ThemeBuilder.ImportSprite(BombFolder + "/Blast.png", 100f, 256, SpriteAlignment.Center);
            Sprite heldBomb = EditorBuildUtility.LoadSprite(BombFolder + "/BombHeld.png");
            Sprite blast = EditorBuildUtility.LoadSprite(BombFolder + "/Blast.png");

            Sprite robotSprite = EditorBuildUtility.LoadSprite(RobotPath);
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            {
                var robot = new GameObject(name);
                robot.transform.SetParent(parent, false);
                robot.transform.position = position;

                var body = new GameObject("Body");
                body.transform.SetParent(robot.transform, false);
                var renderer = body.AddComponent<SpriteRenderer>();
                renderer.sprite = robotSprite;
                renderer.sortingOrder = -20;
                renderer.color = new Color(0.92f, 0.92f, 0.95f);
                if (unlit != null) renderer.sharedMaterial = unlit;

                var flames = new SpriteRenderer[NozzleOffsets.Length];
                for (int f = 0; f < NozzleOffsets.Length; f++)
                {
                    var flame = new GameObject("Thrust " + (f + 1));
                    flame.transform.SetParent(body.transform, false);
                    flame.transform.localPosition = NozzleOffsets[f];
                    // Angled a little back, as he leans forward into his flight.
                    flame.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                    flames[f] = flame.AddComponent<SpriteRenderer>();
                    flames[f].sprite = frames[0];
                    flames[f].sortingOrder = -21;
                    if (unlit != null) flames[f].sharedMaterial = unlit;
                }

                FlyingRobot flyer = robot.AddComponent<FlyingRobot>();
                var so = new SerializedObject(flyer);
                so.FindProperty("body").objectReferenceValue = body.transform;
                SerializedProperty flameList = so.FindProperty("flames");
                flameList.arraySize = flames.Length;
                for (int f = 0; f < flames.Length; f++) flameList.GetArrayElementAtIndex(f).objectReferenceValue = flames[f];
                SerializedProperty frameList = so.FindProperty("thrustFrames");
                frameList.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) frameList.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                so.FindProperty("minX").floatValue = minX;
                so.FindProperty("maxX").floatValue = maxX;
                so.FindProperty("speed").floatValue = speed;
                so.FindProperty("phase").floatValue = phase;
                so.FindProperty("backSprite").objectReferenceValue = EditorBuildUtility.LoadSprite(RobotBackPath);
                so.FindProperty("armSprite").objectReferenceValue = EditorBuildUtility.LoadSprite(RobotArmPath);
                SerializedProperty backNozzles = so.FindProperty("backNozzles");
                backNozzles.arraySize = BackNozzleOffsets.Length;
                for (int f = 0; f < BackNozzleOffsets.Length; f++) backNozzles.GetArrayElementAtIndex(f).vector2Value = BackNozzleOffsets[f];
                so.ApplyModifiedPropertiesWithoutUndo();

                int enemyLayer = LayerMask.NameToLayer(GameLayers.EnemyName);
                if (enemyLayer >= 0) robot.layer = enemyLayer;
                var rigidbody = robot.AddComponent<Rigidbody2D>();
                rigidbody.bodyType = RigidbodyType2D.Kinematic;
                var hitBox = robot.AddComponent<BoxCollider2D>();
                hitBox.isTrigger = true;
                hitBox.size = RobotHitBoxSize;
                hitBox.offset = RobotHitBoxOffset;
                Health health = robot.AddComponent<Health>();
                var hso = new SerializedObject(health);
                hso.FindProperty("maxHealth").floatValue = RobotHealth;
                hso.FindProperty("invulnerabilityAfterHit").floatValue = 0.1f;
                hso.ApplyModifiedPropertiesWithoutUndo();

                RobotBomber bomber = robot.AddComponent<RobotBomber>();
                var bso = new SerializedObject(bomber);
                bso.FindProperty("body").objectReferenceValue = body.transform;
                bso.FindProperty("handOffset").vector2Value = FistOffset;
                bso.FindProperty("heldBomb").objectReferenceValue = heldBomb;
                SetSprites(bso.FindProperty("bombFrames"), bombFrames);
                SetSprites(bso.FindProperty("lockOnFrames"), lockOnFrames);
                bso.FindProperty("blastFlash").objectReferenceValue = blast;
                SetSprites(bso.FindProperty("blastFlames"), frames);
                bso.FindProperty("firstDelay").floatValue = firstDelay;
                bso.FindProperty("cooldownMin").floatValue = 1.8f;
                bso.FindProperty("cooldownMax").floatValue = 3f;
                bso.FindProperty("material").objectReferenceValue = unlit;
                bso.FindProperty("damage").floatValue = BombDamage;
                bso.ApplyModifiedPropertiesWithoutUndo();
                return robot;
            }
        }

        /// <summary>The villain, standing in the control room, turned towards the hero.</summary>
        private static void CreateVillain(LevelDoor redDoor)
        {
            ThemeBuilder.ImportSprite(VillainPath, 600f / VillainUnits, 1024, SpriteAlignment.BottomCenter);
            var go = new GameObject("Villain");
            // A hair into the floor strip so his boots stand on it, not above it.
            go.transform.position = new Vector3(WorldX(VillainPixelX), WorldY(ControlRoomFloorPixelY) - 0.05f, 0f);
            var art = new GameObject("Sprite");
            art.transform.SetParent(go.transform, false);
            var renderer = art.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(VillainPath);
            renderer.sortingOrder = 8;
            renderer.color = new Color(0.92f, 0.92f, 0.95f);
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            if (unlit != null) renderer.sharedMaterial = unlit;
            FaceHero face = go.AddComponent<FaceHero>();
            var so = new SerializedObject(face);
            so.FindProperty("sprite").objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Once the robots are down: E in front of him plays the talk, then he leads the hero
            // across the room, down the right stairs and along the deck into the red door.
            VillainCutscene cutscene = go.AddComponent<VillainCutscene>();
            var cs = new SerializedObject(cutscene);
            cs.FindProperty("figure").objectReferenceValue = renderer;
            cs.FindProperty("faceHero").objectReferenceValue = face;
            // He walks there with his drawn walk (the same frames as in the boss fight).
            Level2Builder.SetSprites(cs.FindProperty("walkFrames"), Level2Builder.LoadBossWalkCycle());
            cs.FindProperty("door").objectReferenceValue = redDoor;
            for (int i = 0; i < 4; i++) ThemeBuilder.ImportSprite(MeetPanelPath(i), 100f, 2048);
            ComicCutscene comic = Level2Builder.CreateCutscene(MeetComicName, MeetPanelPath, false);
            if (comic != null)
            {
                var comicSo = new SerializedObject(comic);
                // Fades back to the scene: the walk to the door follows.
                comicSo.FindProperty("stayOnScreenAtEnd").boolValue = false;
                comicSo.FindProperty("startHint").stringValue = "DEVAM: ENTER";
                comicSo.ApplyModifiedPropertiesWithoutUndo();
            }

            cs.FindProperty("comic").objectReferenceValue = comic;
            // Through the red door: Level 5 (the fortress); level 4 counts as done.
            cs.FindProperty("nextScene").stringValue = Level5Builder.SceneName;
            cs.FindProperty("completesLevel").intValue = 4;
            Font font = AssetDatabase.LoadAssetAtPath<Font>(Level4InteriorBuilder.DialogueFontPath);
            cs.FindProperty("font").objectReferenceValue = font != null ? font : ThemeBuilder.LoadFont();
            Vector2[] path =
            {
                new Vector2(WorldX(1380f), WorldY(ControlRoomFloorPixelY)),
                new Vector2(WorldX(2160f), WorldY(ControlRoomFloorPixelY)),
                new Vector2(WorldX(2420f), WorldY(1090f)),
                new Vector2(WorldX(RedDoorPixels.center.x), WorldY(1092f)),
            };
            SerializedProperty list = cs.FindProperty("path");
            list.arraySize = path.Length;
            for (int i = 0; i < path.Length; i++) list.GetArrayElementAtIndex(i).vector2Value = path[i];
            cs.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite[] ImportFrames(string prefix, float pixelsPerUnit)
        {
            var sprites = new Sprite[8];
            for (int i = 0; i < sprites.Length; i++)
            {
                string path = prefix + i + ".png";
                ThemeBuilder.ImportSprite(path, pixelsPerUnit, 512, SpriteAlignment.Center);
                sprites[i] = EditorBuildUtility.LoadSprite(path);
            }

            return sprites;
        }

        private static void SetSprites(SerializedProperty list, Sprite[] sprites)
        {
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void AddToBuildSettingsAfterInterior()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int previous = scenes.FindIndex(s => s.path == Level4InteriorBuilder.ScenePath);
            scenes.Insert(previous >= 0 ? previous + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
