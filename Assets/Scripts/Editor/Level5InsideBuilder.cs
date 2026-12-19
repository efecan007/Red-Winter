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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the castle hall (the owner's painting, its painted HUD cropped off the top) from the
    /// Town scene: the second half of the Komutan's last fight. Level 5's rage comic leads here; a
    /// one-page comic plays ("BU SAVAŞI BİTİRMENİN VAKTİ GELDİ!"), then he fights on in phase 2 with
    /// the health both had outside. His death ends the run with the victory screen.
    /// </summary>
    internal static class Level5InsideBuilder
    {
        internal const string SceneName = "Level5Inside";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level5/Level5InsideBackground.png";
        private const string CutsceneFolder = "Assets/Art/Cutscene";
        private const string FightMusicPath = "Assets/Audio/Music/The_Iron_Monolith.mp3";
        private const string ComicName = "Comic Hall";
        private static string ComicPanel(int index) => $"{CutsceneFolder}/Hall{index + 1}.png";
        private const string FinaleName = "Comic Finale";
        private static string FinalePanel(int index) => $"{CutsceneFolder}/Finale{index + 1}.png";

        // His perch for wave 1: the iron walkway in front of the map table (x from, x to, deck y).
        private static readonly Vector3 Perch = new Vector3(1100f, 1630f, 750f);
        private const float PerchPixelX = 1365f;
        // His men come in through the two side doors and the vault door (painting x).
        private static readonly float[] SoldierDoorX = { 160f, 1365f, 2560f };
        // Robot routes in world units: from x, to x, height above the floor, speed.
        private static readonly Vector4[] RobotRoutes =
        {
            new Vector4(3f, 15f, 4.0f, 1.3f),
            new Vector4(20f, 32f, 4.4f, 1.2f),
            new Vector4(8f, 27f, 3.8f, 1.5f),
            new Vector4(2f, 18f, 4.6f, 1.1f),
            new Vector4(17f, 33f, 4.1f, 1.4f),
        };

        // 1: the castle hall, its comic, phase 2 of the Komutan's fight.
        private const int BuildVersion = 9; // 9: the drawn sword moves now come with the hero everywhere; 8: boss bar top-right; 2: The_Iron_Monolith for the fight; 3: the hero's drawn sword moves; 4: cyan slashes on them; 5: his two waves and the finale comic; 6: ammo crates, more supplies from phase 3; 7: end credits
        private static string VersionKey => "DarkFantasy.Level5InsideVersion." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // Same scale as Level 5 outside (2720x1530 at 20 units tall); the top 225 rows (the painted
        // HUD) are cut off, so pixel rows below are still counted on the uncut painting.
        private const float MapHeight = 20f;
        private const float MapPixelHeight = 1530f;
        private const float MapPixelWidth = 2720f;
        private const float CroppedRows = 225f;
        // Feet on the hall floor, between the sandbags and the back wall.
        private const float GroundPixelFromTop = 1340f;
        private const float PlayerStartX = 3f;
        // He waits in front of the vault door; same maximum as outside (he goes on with what is left).
        private const float BossPixelX = 1360f;
        private const float BossHealth = 6500f;
        // Hearts on the floor (world x) and on the two balconies.
        private static readonly float[] HeartX = { 3f, 6f, 10.5f, 14f, 21.5f, 25f, 29f, 33f };
        private static readonly float[] BalconyHeartX = { 3f, 32f };
        // Painted crates that hold rounds (painting x, lid y). They fill up again a while after
        // being opened; much sooner from his third phase on.
        private static readonly Vector2[] AmmoCrates =
        {
            new Vector2(780f, 1265f),   // the wooden crates on the left
            new Vector2(1045f, 1245f),  // the crate left of the vault steps
            new Vector2(1738f, 1310f),  // the crate in front, by the sandbags
            new Vector2(1968f, 1250f),  // the green ammo boxes on the right
        };
        private const int CrateRounds = 20;
        private const float CrateRefill = 50f;
        // The two side balconies (left x, right x, deck y) and the painted ladders up to them (x).
        private static readonly Vector3[] Balconies = { new Vector3(0f, 560f, 1020f), new Vector3(2160f, 2720f, 1020f) };
        private static readonly float[] LadderX = { 604f, 2110f };
        private const float PlatformThickness = 0.3f;

        [MenuItem("Dark Fantasy/Build Level 5 Inside (Castle Hall)", priority = 10)]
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
                Debug.LogWarning("[Level 5 Inside] The Town scene is missing; build it first.");
                return;
            }

            string previousScene = EditorSceneManager.GetActiveScene().path;
            ThemeBuilder.ImportSprite(MapPath, MapPixelHeight / MapHeight, 4096, SpriteAlignment.BottomLeft);
            for (int i = 0; i < 4; i++)
            {
                ThemeBuilder.ImportSprite(ComicPanel(i), 100f, 2048);
                ThemeBuilder.ImportSprite(FinalePanel(i), 100f, 2048);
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
            CreateBalconies();
            CreateComic();
            // His last fight goes on: no scene after it, the run ends with the victory screen.
            BossController boss = Level2Builder.CreateBossAt(new Vector2(WorldX(BossPixelX), groundY), width, BossHealth, string.Empty, null, 5);
            ContinueFight(boss);
            CreateWaves(boss, width, groundY);
            CreateCredits(boss);
            Level2Builder.CreateBossBar();
            CreateHearts(groundY);
            SetFightMusic();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 5 Inside] Castle hall built: comic, then phase 2 of the Komutan's fight.");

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
            var go = new GameObject("Castle Hall");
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
                so.FindProperty("bounds").rectValue = new Rect(0f, 0f, width, MapHeight * (1f - CroppedRows / MapPixelHeight));
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * 16f / 9f;
            camera.transform.position = new Vector3(Mathf.Max(PlayerStartX, halfWidth), halfHeight, -10f);
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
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

        /// <summary>One-way platforms on the side balconies; the painted ladders lead up to them.</summary>
        private static void CreateBalconies()
        {
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            var root = new GameObject("Balconies");
            foreach (Vector3 b in Balconies)
            {
                float left = WorldX(b.x), right = WorldX(b.y), top = WorldY(b.z);
                var go = new GameObject("Balcony");
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3((left + right) / 2f, top - PlatformThickness / 2f, 0f);
                if (groundLayer >= 0) go.layer = groundLayer;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(right - left, PlatformThickness);
                box.usedByEffector = true;
                var effector = go.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.surfaceArc = 170f;
                effector.useSideFriction = false;
                effector.useSideBounce = false;
            }

            var ladders = new GameObject("Ladders");
            for (int i = 0; i < LadderX.Length; i++)
            {
                float bottom = WorldY(GroundPixelFromTop), top = WorldY(Balconies[i].z);
                var go = new GameObject($"Ladder {i + 1}");
                go.transform.SetParent(ladders.transform, false);
                go.transform.position = new Vector3(WorldX(LadderX[i]), bottom, 0f);
                var so = new SerializedObject(go.AddComponent<Ladder>());
                so.FindProperty("bottomY").floatValue = bottom;
                so.FindProperty("topY").floatValue = top;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>One page as the hall opens: only the Komutan speaks; closing it starts the fight.</summary>
        private static void CreateComic()
        {
            ComicCutscene comic = Level2Builder.CreateCutscene(ComicName, ComicPanel, true);
            if (comic == null) return;
            var so = new SerializedObject(comic);
            so.FindProperty("startHint").stringValue = "BAŞLA: ENTER";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>He picks up where Level 5 left him: phase 2, his and the hero's health carried over.</summary>
        private static void ContinueFight(BossController boss)
        {
            if (boss == null) return;
            var so = new SerializedObject(boss);
            so.FindProperty("continuesFight").boolValue = true;
            so.FindProperty("introMessage").stringValue = "EVRE 2: ÖFKE!";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>His reinforcements: wave 1 (3 robots, 4 soldiers) while he waits on the iron
        /// walkway at 40%, wave 2 (5 robots, 9 soldiers) at 10% while he fights on. When he and all
        /// of them are down, the finale comic: Hüseyin's sabre goes into him.</summary>
        private static void CreateWaves(BossController boss, float width, float groundY)
        {
            if (boss == null) return;
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);

            // The walkway: one-way, and the boss turns it off for the hero (only he stands on it).
            float left = WorldX(Perch.x), right = WorldX(Perch.y), top = WorldY(Perch.z);
            var perch = new GameObject("Komutan Perch");
            perch.transform.position = new Vector3((left + right) / 2f, top - PlatformThickness / 2f, 0f);
            if (groundLayer >= 0) perch.layer = groundLayer;
            var box = perch.AddComponent<BoxCollider2D>();
            box.size = new Vector2(right - left, PlatformThickness);
            box.usedByEffector = true;
            var effector = perch.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.surfaceArc = 170f;
            effector.useSideFriction = false;
            effector.useSideBounce = false;

            var root = new GameObject("Komutan Waves");
            BossWaves waves = root.AddComponent<BossWaves>();
            var spawns = new Transform[SoldierDoorX.Length];
            for (int i = 0; i < spawns.Length; i++)
            {
                var point = new GameObject($"Door {i + 1}");
                point.transform.SetParent(root.transform, false);
                point.transform.position = new Vector3(WorldX(SoldierDoorX[i]), groundY + 0.6f, 0f);
                spawns[i] = point.transform;
            }

            GameObject robot = Level4UpperBuilder.CreateRobot(root.transform, "Robot Template", new Vector3(width / 2f, groundY + 4f, 0f), 2f, width - 2f, 1.3f, 0f, 2f);
            robot.SetActive(false);

            var so = new SerializedObject(waves);
            so.FindProperty("soldierPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ShadowKnight.prefab");
            SerializedProperty spawnList = so.FindProperty("soldierSpawns");
            spawnList.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++) spawnList.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            so.FindProperty("robotTemplate").objectReferenceValue = robot;
            SerializedProperty routes = so.FindProperty("robotRoutes");
            routes.arraySize = RobotRoutes.Length;
            for (int i = 0; i < RobotRoutes.Length; i++)
            {
                Vector4 r = RobotRoutes[i];
                routes.GetArrayElementAtIndex(i).vector4Value = new Vector4(r.x, r.y, groundY + r.z, r.w);
            }

            SerializedProperty list = so.FindProperty("waves");
            list.arraySize = 2;
            (int soldiers, int robots, int maxAlive, float interval, float hp, float dmg)[] w =
            {
                (4, 3, 4, 1.3f, 1.2f, 1.1f),
                (9, 5, 5, 1.0f, 1.35f, 1.25f),
            };
            for (int i = 0; i < 2; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("soldiers").intValue = w[i].soldiers;
                e.FindPropertyRelative("robots").intValue = w[i].robots;
                e.FindPropertyRelative("maxSoldiersAlive").intValue = w[i].maxAlive;
                e.FindPropertyRelative("spawnInterval").floatValue = w[i].interval;
                e.FindPropertyRelative("soldierHealth").floatValue = w[i].hp;
                e.FindPropertyRelative("soldierDamage").floatValue = w[i].dmg;
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            ComicCutscene finale = Level2Builder.CreateCutscene(FinaleName, FinalePanel, false);
            if (finale != null)
            {
                var fso = new SerializedObject(finale);
                fso.FindProperty("startHint").stringValue = "DEVAM: ENTER";
                fso.FindProperty("firstPanelDelay").floatValue = 0.3f;
                fso.ApplyModifiedPropertiesWithoutUndo();
            }

            so = new SerializedObject(boss);
            so.FindProperty("waves").objectReferenceValue = waves;
            so.FindProperty("perchPoint").vector2Value = new Vector2(WorldX(PerchPixelX), top);
            so.FindProperty("perchPlatform").objectReferenceValue = box;
            so.FindProperty("finale").objectReferenceValue = finale;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const string CreditsMusicPath = "Assets/Audio/Music/Iron_Under_Rain.mp3";
        private static string CreditsPhoto(int index) => $"Assets/Art/Credits/Credits{index + 1}.png";

        /// <summary>After the finale comic: the owner's pictures change behind while the cast comes
        /// down the screen, to the owner's Iron_Under_Rain; then the victory screen.</summary>
        private static void CreateCredits(BossController boss)
        {
            GameScreensUI screens = Object.FindFirstObjectByType<GameScreensUI>(FindObjectsInactive.Include);
            if (screens == null || boss == null) return;
            Transform canvas = screens.transform;
            Transform old = canvas.Find("End Credits");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var photos = new Sprite[4];
            for (int i = 0; i < photos.Length; i++)
            {
                ThemeBuilder.ImportSprite(CreditsPhoto(i), 100f, 2048);
                photos[i] = EditorBuildUtility.LoadSprite(CreditsPhoto(i));
            }

            var root = new GameObject("End Credits", typeof(RectTransform));
            root.transform.SetParent(canvas, false);
            Stretch((RectTransform)root.transform);
            root.AddComponent<Image>().color = Color.black;
            CanvasGroup group = root.AddComponent<CanvasGroup>();

            var photoBox = new GameObject("Photos", typeof(RectTransform));
            photoBox.transform.SetParent(root.transform, false);
            Stretch((RectTransform)photoBox.transform);
            Image MakePhoto(string name)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(photoBox.transform, false);
                Stretch((RectTransform)go.transform);
                var image = go.AddComponent<Image>();
                image.raycastTarget = false;
                // The pictures are 16:9; cover the screen whatever its shape.
                var fitter = go.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = 16f / 9f;
                return image;
            }
            Image a = MakePhoto("Photo A");
            Image b = MakePhoto("Photo B");

            var rollGo = new GameObject("Roll", typeof(RectTransform));
            rollGo.transform.SetParent(root.transform, false);
            var roll = (RectTransform)rollGo.transform;
            roll.anchorMin = roll.anchorMax = new Vector2(0.5f, 1f);
            roll.pivot = new Vector2(0.5f, 0f);
            roll.sizeDelta = new Vector2(400f, 400f);
            var textGo = new GameObject("Names", typeof(RectTransform));
            textGo.transform.SetParent(roll, false);
            Stretch((RectTransform)textGo.transform);
            var text = textGo.AddComponent<Text>();
            Font font = AssetDatabase.LoadAssetAtPath<Font>(Level4InteriorBuilder.DialogueFontPath);
            text.font = font != null ? font : ThemeBuilder.LoadFont();
            text.fontSize = 12;
            text.alignment = TextAnchor.LowerCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            text.color = Color.white;
            text.raycastTarget = false;
            // A dark outline and drop shadow so the names read over any picture.
            var outline = textGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            outline.effectDistance = new Vector2(0.8f, -0.8f);
            var shadow = textGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(1.6f, -1.6f);

            EndCredits credits = root.AddComponent<EndCredits>();
            var so = new SerializedObject(credits);
            so.FindProperty("photoA").objectReferenceValue = a;
            so.FindProperty("photoB").objectReferenceValue = b;
            SetSpriteList(so.FindProperty("photos"), photos);
            so.FindProperty("roll").objectReferenceValue = roll;
            so.FindProperty("rollText").objectReferenceValue = text;
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("music").objectReferenceValue = ThemeBuilder.ImportMusic(CreditsMusicPath);
            // The owner's cast list.
            (string role, string name)[] cast =
            {
                ("HÜSEYİN (ANA KARAKTER)", "HÜSEYİN"),
                ("KOMUTAN", "EFE CAN"),
                ("FABRİKADAKİ ADAM", "EGE CAN"),
                ("SIĞINAKTAKİ ADAM", "ARTUN"),
            };
            SerializedProperty list = so.FindProperty("cast");
            list.arraySize = cast.Length;
            for (int i = 0; i < cast.Length; i++)
            {
                list.GetArrayElementAtIndex(i).FindPropertyRelative("role").stringValue = cast[i].role;
                list.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue = cast[i].name;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            root.SetActive(false);

            so = new SerializedObject(boss);
            so.FindProperty("credits").objectReferenceValue = credits;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>The usual game theme under the comic; The_Iron_Monolith from the moment the fight
        /// starts until the Komutan dies.</summary>
        private static void SetFightMusic()
        {
            MusicPlayer player = Object.FindFirstObjectByType<MusicPlayer>(FindObjectsInactive.Include);
            if (player == null)
            {
                Debug.LogWarning("[Level 5 Inside] No music player found; the fight music was not set.");
                return;
            }

            var so = new SerializedObject(player);
            so.FindProperty("introClip").objectReferenceValue = ThemeBuilder.ImportMusic(ThemeBuilder.GameMusicPath);
            so.FindProperty("gameClip").objectReferenceValue = ThemeBuilder.ImportMusic(FightMusicPath);
            so.FindProperty("stopWhenBossDies").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSpriteList(SerializedProperty list, Sprite[] sprites)
        {
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void CreateHearts(float groundY)
        {
            float balconyY = WorldY(Balconies[0].z);
            var go = new GameObject("Health Hearts");
            HeartPickups hearts = go.AddComponent<HeartPickups>();
            var so = new SerializedObject(hearts);
            so.FindProperty("heartSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Level2Builder.HeartPath);
            so.FindProperty("activeCount").intValue = 2;
            SerializedProperty list = so.FindProperty("spots");
            list.arraySize = HeartX.Length + BalconyHeartX.Length;
            for (int i = 0; i < HeartX.Length; i++)
            {
                list.GetArrayElementAtIndex(i).vector2Value = new Vector2(HeartX[i], groundY);
            }

            for (int i = 0; i < BalconyHeartX.Length; i++)
            {
                list.GetArrayElementAtIndex(HeartX.Length + i).vector2Value = new Vector2(BalconyHeartX[i], balconyY);
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            // The ammo crates, and the supplies that grow from his third phase.
            ThemeBuilder.ImportSprite(Level4InteriorBuilder.AmmoPackPath, 256f / 1.8f, 512, SpriteAlignment.Center);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(Level4InteriorBuilder.DialogueFontPath);
            var crates = new GameObject("Ammo Crates");
            var chests = new AmmoChest[AmmoCrates.Length];
            for (int i = 0; i < AmmoCrates.Length; i++)
            {
                var crate = new GameObject($"Ammo Crate {i + 1}");
                crate.transform.SetParent(crates.transform, false);
                crate.transform.position = new Vector3(WorldX(AmmoCrates[i].x), groundY, 0f);
                chests[i] = crate.AddComponent<AmmoChest>();
                var cso = new SerializedObject(chests[i]);
                cso.FindProperty("rounds").intValue = CrateRounds;
                cso.FindProperty("pack").objectReferenceValue = EditorBuildUtility.LoadSprite(Level4InteriorBuilder.AmmoPackPath);
                cso.FindProperty("lidHeight").floatValue = WorldY(AmmoCrates[i].y) - groundY;
                cso.FindProperty("useRange").floatValue = 1.7f;
                cso.FindProperty("font").objectReferenceValue = font != null ? font : ThemeBuilder.LoadFont();
                cso.FindProperty("rememberKey").stringValue = string.Empty;
                cso.FindProperty("refillAfter").floatValue = CrateRefill;
                cso.ApplyModifiedPropertiesWithoutUndo();
            }

            CastleSupplies supplies = go.AddComponent<CastleSupplies>();
            var sso = new SerializedObject(supplies);
            SerializedProperty chestList = sso.FindProperty("chests");
            chestList.arraySize = chests.Length;
            for (int i = 0; i < chests.Length; i++) chestList.GetArrayElementAtIndex(i).objectReferenceValue = chests[i];
            sso.FindProperty("hearts").objectReferenceValue = hearts;
            sso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int previous = scenes.FindIndex(s => s.path == Level5Builder.ScenePath);
            scenes.Insert(previous >= 0 ? previous + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
