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
    /// Builds Level 2 (the rail depot, painted map Level2.jpeg) from the finished Town scene:
    /// it keeps the player, camera, HUD, menus and music, swaps the town for the painted map
    /// with a ground and side walls, and adds the comic intro that plays before the level.
    /// The Town scene's last wave loads this scene.
    /// </summary>
    internal static class Level2Builder
    {
        internal const string SceneName = "Level2";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level2/Level2Background.png";
        private const string LadderPath = "Assets/Art/Level2/Ladder.png";
        private const string CutsceneFolder = "Assets/Art/Cutscene";
        private const string PagePath = CutsceneFolder + "/Page.png";
        private const string CutsceneName = "Comic Cutscene";
        // After the Komutan falls: the same page layout, new words (he swears to meet the hero again).
        private const string OutroName = "Comic Outro";

        // Boss: BossSheet.png holds 4 rows of 8 cells (320x280 px): walk, sabre, draw pistol,
        // shoot. Feet are 6 px above each cell's bottom, centred.
        private const string BossSheetPath = "Assets/Art/Level2/BossSheet.png";
        private const string BossBarFramePath = "Assets/Art/Level2/BossBarFrame.png";
        private const string BossBarFillPath = "Assets/Art/Level2/BossBarFill.png";
        private const string BossBarStaggerPath = "Assets/Art/Level2/BossBarStagger.png";
        private const string BulletPrefabPath = "Assets/Prefabs/Bullet.prefab";
        private static readonly string[] BossRows = { "boss_walk", "boss_sword", "boss_draw", "boss_shoot" };
        private const int BossCellW = 320, BossCellH = 280, BossFeetPx = 6;
        private const float BossPixelsPerUnit = 80f;
        private const float BossHealth = 5000f;
        private const float BossStartX = 21.5f;
        private const string BossName = "Komutan";
        private const string BossBarName = "Boss Bar";
        // Boss bar art (1258x285): rects in its pixels, x and y from the top-left.
        private static readonly Rect BarRed = new Rect(303f, 113f, 870f, 56f);
        private static readonly Rect BarGold = new Rect(296f, 232f, 400f, 12f);
        private static readonly Rect BarHpText = new Rect(308f, 178f, 245f, 37f);
        private static readonly Rect BarPercent = new Rect(1065f, 113f, 100f, 56f);
        private static readonly Rect BarPhase = new Rect(1065f, 190f, 92f, 28f);
        private const float BarWidth = 300f;
        private const float BarCornerScale = 0.6f; // the whole bar, shrunk into the top-right corner

        // Health hearts: 3 out at a time on these floor spots (map x in world units, floor:
        // 0 snow, 1 bottom, 2 middle, 3 top walkway); every 12 s they move somewhere else.
        internal const string HeartPath = "Assets/Art/Level2/Heart.png";
        private static readonly (float x, int floor)[] HeartSpots =
        {
            (6f, 0), (12f, 0), (18f, 0), (24f, 0), (33f, 0),
            (6f, 1), (11f, 1), (20f, 1), (26f, 1),
            (10f, 2), (19f, 2), (25f, 2),
            (13f, 3), (21f, 3),
        };

        // Bump when the build changes; the Town's combat setup version is part of the stamp too,
        // so Level 2 is rebuilt whenever the Town (which it is copied from) is.
        // 2: the three steel walkways are one-way platforms joined by ladders.
        // 3: the Komutan boss fight on the top walkway, with its health bar.
        // 4: the boss hunts the player over the whole map (drops down, leaps up).
        // 5: health hearts that move to new spots every 12 seconds.
        // 6: the Komutan's fall leads to Level 3 (the factory yard).
        // 7: no "KOMUTAN DÜŞTÜ!" banner; an outro comic plays before Level 3.
        private const int BuildVersion = 8; // 8: boss bar smaller, top-right
        private static string VersionKey => "DarkFantasy.Level2Version." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // The painting is 2720x1530; drawn 20 units tall the camera (14 units) sees its lower
        // part and scrolls sideways along the 35.6 units of width.
        private const float MapHeight = 20f;
        private const float MapPixelHeight = 1530f;
        private const float MapPixelWidth = 2720f;
        // Feet stand on the snow in front of the nearest rails.
        private const float GroundPixelFromTop = 1400f;
        private const float PlayerStartX = 3f;

        // The painted steel walkways, in map pixels: left x, right x, deck surface y (from the top).
        // Bottom, middle and top; the boss fight is meant for the top one.
        private static readonly Vector3[] Walkways =
        {
            new Vector3(338f, 2380f, 915f),
            new Vector3(610f, 2112f, 600f),
            new Vector3(919f, 1800f, 285f),
        };

        // Ladders in map pixels: centre x, foot y, top y. The two from the snow up to the bottom
        // walkway are drawn by the game (the painting has none); the other two are painted.
        private static readonly (float x, float bottom, float top, bool drawn)[] Ladders =
        {
            (640f, GroundPixelFromTop, 915f, true),
            (2265f, GroundPixelFromTop, 915f, true),
            (1010f, 915f, 600f, false),
            (1192f, 600f, 285f, false),
        };
        private const float PlatformThickness = 0.3f;
        // Rails stick up a little above the platform they reach, as on the painted ladders.
        private const float LadderRailsAbove = 0.55f;

        // Comic panels on the 1920x1080 page: x, y (from the top), width, height.
        private static readonly RectInt[] PanelRects =
        {
            new RectInt(37, 39, 1181, 511),
            new RectInt(1173, 39, 735, 511),
            new RectInt(37, 545, 760, 525),
            new RectInt(729, 545, 1179, 525),
        };
        private const float PageWidth = 1920f, PageHeight = 1080f;

        // Town objects that do not belong in the depot.
        private static readonly string[] TownOnlyRoots =
        {
            "Background", "Lamp Lights", "Level", "Winter Buildings", "Townsfolk", "Props",
            "World Bounds", CombatSetupBuilder.SpawnRootName,
        };

        [MenuItem("Dark Fantasy/Build Level 2 (Rail Depot)", priority = 3)]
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
                Debug.LogWarning("[Level 2] The Town scene is missing; build it first.");
                return;
            }

            string previousScene = EditorSceneManager.GetActiveScene().path;
            ImportArt();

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

            foreach (CombatDirector director in Object.FindObjectsByType<CombatDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(director);
            }

            float width = MapHeight * MapPixelWidth / MapPixelHeight;
            float groundY = MapHeight * (1f - GroundPixelFromTop / MapPixelHeight);

            CreateMap();
            CreateGround(width, groundY);
            CreateWalkways();
            CreateLadders();
            PlacePlayerAndCamera(width, groundY);
            SetStartState();
            CreateCutscene(CutsceneName, PanelPath, true);
            ComicCutscene outro = CreateCutscene(OutroName, OutroPanelPath, false);
            CreateBoss(outro);
            CreateBossBar();
            CreateHearts(groundY);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettingsAfterTown();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 2] Rail depot level built: the Town's last wave now leads here, after the comic intro.");

            // Back to where the user was (the Town, normally), so the game still starts from level 1.
            string reopen = !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) ? previousScene : TownLevelBuilder.ScenePath;
            if (reopen != ScenePath)
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        // ------------------------------------------------------------------- art

        private static void ImportArt()
        {
            ThemeBuilder.ImportSprite(MapPath, MapPixelHeight / MapHeight, 4096, SpriteAlignment.BottomLeft);
            ThemeBuilder.ImportSprite(PagePath, 100f, 2048);
            ThemeBuilder.ImportSprite(LadderPath, MapPixelHeight / MapHeight, 256, SpriteAlignment.BottomCenter);
            // Point filtering so the tiled rungs stay crisp and seamless.
            if (AssetImporter.GetAtPath(LadderPath) is TextureImporter ladder)
            {
                ladder.filterMode = FilterMode.Point;
                ladder.wrapMode = TextureWrapMode.Repeat;
                ladder.SaveAndReimport();
            }
            for (int i = 0; i < PanelRects.Length; i++)
            {
                ThemeBuilder.ImportSprite(PanelPath(i), 100f, 2048);
                ThemeBuilder.ImportSprite(OutroPanelPath(i), 100f, 2048);
            }

            ThemeBuilder.ImportSprite(BossBarFramePath, 100f, 2048);
            ThemeBuilder.ImportSprite(BossBarFillPath, 100f, 1024);
            ThemeBuilder.ImportSprite(BossBarStaggerPath, 100f, 512);
            // 48 px wide, drawn about 0.75 units: crisp pixel art.
            ThemeBuilder.ImportSprite(HeartPath, 64f, 256);
            if (AssetImporter.GetAtPath(HeartPath) is TextureImporter heart && heart.filterMode != FilterMode.Point)
            {
                heart.filterMode = FilterMode.Point;
                heart.SaveAndReimport();
            }

            ImportBossSheet();
        }

        /// <summary>One even walk cycle of the Komutan: the sheet draws both strides twice in a row,
        /// which reads as a limp, so frames 4 and 7 are left out.</summary>
        internal static Sprite[] LoadBossWalkCycle()
        {
            ImportBossSheet();
            Dictionary<string, Sprite> sprites = EditorBuildUtility.LoadSpritesByName(BossSheetPath);
            return new[] { 0, 1, 2, 3, 5, 6 }.Select(i => sprites[$"{BossRows[0]}_{i}"]).ToArray();
        }

        internal static void ImportBossSheet()
        {
            var slices = new List<SpriteSlice>();
            for (int row = 0; row < BossRows.Length; row++)
            {
                for (int i = 0; i < 8; i++)
                {
                    var rect = new Rect(i * BossCellW, (BossRows.Length - 1 - row) * BossCellH, BossCellW, BossCellH);
                    slices.Add(new SpriteSlice($"{BossRows[row]}_{i}", rect, new Vector2(0.5f, (float)BossFeetPx / BossCellH)));
                }
            }

            EditorBuildUtility.ImportSlicedSprites(BossSheetPath, BossPixelsPerUnit, slices);
            // Drawn a little smaller than painted: smooth filtering looks better than point.
            if (AssetImporter.GetAtPath(BossSheetPath) is TextureImporter boss && boss.filterMode != FilterMode.Bilinear)
            {
                boss.filterMode = FilterMode.Bilinear;
                boss.SaveAndReimport();
            }
        }

        private static string PanelPath(int index) => $"{CutsceneFolder}/Panel{index + 1}.png";
        private static string OutroPanelPath(int index) => $"{CutsceneFolder}/Outro{index + 1}.png";

        // ----------------------------------------------------------------- level

        private static void CreateMap()
        {
            var go = new GameObject("Rail Depot");
            go.transform.position = Vector3.zero;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(MapPath);
            renderer.sortingOrder = -100;
            // Unlit: the painting has its own lighting.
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

        private static float WorldX(float pixelX) => pixelX * MapHeight / MapPixelHeight;
        private static float WorldY(float pixelY) => MapHeight * (1f - pixelY / MapPixelHeight);

        /// <summary>One-way platforms: stand on them, jump or climb up through them from below.</summary>
        private static void CreateWalkways()
        {
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            var root = new GameObject("Walkways");
            string[] names = { "Bottom Walkway", "Middle Walkway", "Top Walkway" };
            for (int i = 0; i < Walkways.Length; i++)
            {
                Vector3 w = Walkways[i];
                float left = WorldX(w.x), right = WorldX(w.y), top = WorldY(w.z);
                var go = new GameObject(names[i]);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3((left + right) / 2f, top - PlatformThickness / 2f, 0f);
                if (groundLayer >= 0)
                {
                    go.layer = groundLayer;
                }

                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(right - left, PlatformThickness);
                box.usedByEffector = true;
                var effector = go.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.surfaceArc = 170f;
                effector.useSideFriction = false;
                effector.useSideBounce = false;
            }
        }

        private static void CreateLadders()
        {
            var root = new GameObject("Ladders");
            Sprite sprite = EditorBuildUtility.LoadSprite(LadderPath);
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            for (int i = 0; i < Ladders.Length; i++)
            {
                var l = Ladders[i];
                float x = WorldX(l.x), bottom = WorldY(l.bottom), top = WorldY(l.top);
                var go = new GameObject($"Ladder {i + 1}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(x, bottom, 0f);
                var ladder = go.AddComponent<Ladder>();
                var so = new SerializedObject(ladder);
                so.FindProperty("bottomY").floatValue = bottom;
                so.FindProperty("topY").floatValue = top;
                so.ApplyModifiedPropertiesWithoutUndo();

                if (l.drawn && sprite != null)
                {
                    var renderer = go.AddComponent<SpriteRenderer>();
                    renderer.sprite = sprite;
                    renderer.drawMode = SpriteDrawMode.Tiled;
                    renderer.tileMode = SpriteTileMode.Continuous;
                    renderer.size = new Vector2(sprite.bounds.size.x, top - bottom + LadderRailsAbove);
                    // In front of the painting, behind the player.
                    renderer.sortingOrder = -50;
                    if (unlit != null)
                    {
                        renderer.sharedMaterial = unlit;
                    }

                    renderer.color = new Color(0.86f, 0.86f, 0.9f);
                }
            }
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
                if (player.GetComponent<PlayerLadder>() == null)
                {
                    player.gameObject.AddComponent<PlayerLadder>();
                }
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
            camera.backgroundColor = new Color(0.16f, 0.17f, 0.24f);
            EditorUtility.SetDirty(camera);
        }

        private static void SetStartState()
        {
            GameManager manager = Object.FindFirstObjectByType<GameManager>();
            if (manager == null)
            {
                return;
            }

            var so = new SerializedObject(manager);
            so.FindProperty("initialState").enumValueIndex = (int)GameState.Cutscene;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------- cutscene

        internal static ComicCutscene CreateCutscene(string name, System.Func<int, string> panelPath, bool intro)
        {
            GameScreensUI screens = Object.FindFirstObjectByType<GameScreensUI>(FindObjectsInactive.Include);
            if (screens == null)
            {
                Debug.LogWarning($"[Level 2] No UI canvas found; the {name} was not added.");
                return null;
            }

            Transform canvas = screens.transform;
            Transform old = canvas.Find(name);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            // Dark backdrop over the whole screen, drawn above every other screen.
            GameObject root = TownLevelBuilder.CreatePanel(canvas, name, new Color(0.03f, 0.03f, 0.05f, 1f));
            root.transform.SetAsLastSibling();
            var group = root.AddComponent<CanvasGroup>();

            // The page keeps 16:9 and fits inside any screen shape.
            var pageObject = new GameObject("Page", typeof(RectTransform));
            pageObject.transform.SetParent(root.transform, false);
            var page = (RectTransform)pageObject.transform;
            page.anchorMin = page.anchorMax = new Vector2(0.5f, 0.5f);
            page.sizeDelta = new Vector2(PageWidth, PageHeight);
            var fitter = pageObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = PageWidth / PageHeight;
            var pageImage = pageObject.AddComponent<Image>();
            pageImage.sprite = EditorBuildUtility.LoadSprite(PagePath);
            pageImage.raycastTarget = false;

            var panels = new List<Image>();
            for (int i = 0; i < PanelRects.Length; i++)
            {
                RectInt r = PanelRects[i];
                var panelObject = new GameObject($"Panel {i + 1}", typeof(RectTransform));
                panelObject.transform.SetParent(page, false);
                var rect = (RectTransform)panelObject.transform;
                rect.anchorMin = new Vector2(r.x / PageWidth, 1f - (r.y + r.height) / PageHeight);
                rect.anchorMax = new Vector2((r.x + r.width) / PageWidth, 1f - r.y / PageHeight);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var image = panelObject.AddComponent<Image>();
                image.sprite = EditorBuildUtility.LoadSprite(panelPath(i));
                image.raycastTarget = false;
                panels.Add(image);
            }

            Text prompt = ThemeBuilder.CreateText(root.transform, "Prompt", string.Empty, 7, Vector2.zero, new Vector2(240f, 12f));
            var promptRect = (RectTransform)prompt.transform;
            promptRect.anchorMin = promptRect.anchorMax = promptRect.pivot = new Vector2(1f, 0f);
            promptRect.anchoredPosition = new Vector2(-8f, 6f);
            prompt.alignment = TextAnchor.LowerRight;

            ComicCutscene cutscene = root.AddComponent<ComicCutscene>();
            var so = new SerializedObject(cutscene);
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("page").objectReferenceValue = page;
            SerializedProperty list = so.FindProperty("panels");
            list.arraySize = panels.Count;
            for (int i = 0; i < panels.Count; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = panels[i];
            }

            so.FindProperty("prompt").objectReferenceValue = prompt;
            so.FindProperty("playAtStart").boolValue = intro;
            if (!intro)
            {
                so.FindProperty("startHint").stringValue = "DEVAM: ENTER";
                root.SetActive(false);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return cutscene;
        }

        // ------------------------------------------------------------------ boss

        private static void CreateBoss(ComicCutscene outro)
        {
            Vector3 deck = Walkways[2];
            CreateBossAt(new Vector2(BossStartX, WorldY(deck.z)), MapHeight * MapPixelWidth / MapPixelHeight,
                         BossHealth, Level3Builder.SceneName, outro, 2);
        }

        /// <summary>The Komutan (sheet frames, sabre and pistol, stagger meter) standing at feet
        /// position <paramref name="feet"/>; used by Level 2 and again for his last fight in Level 5.</summary>
        internal static BossController CreateBossAt(Vector2 feet, float worldRight, float maxHealth, string nextScene,
                                                    ComicCutscene outro, int levelNumber)
        {
            ImportBossSheet();
            Dictionary<string, Sprite> sprites = EditorBuildUtility.LoadSpritesByName(BossSheetPath);
            Sprite[] Row(string prefix) => Enumerable.Range(0, 8)
                .Select(i => sprites.TryGetValue($"{prefix}_{i}", out Sprite sp) ? sp : null).ToArray();

            var root = new GameObject(BossName);
            int enemyLayer = LayerMask.NameToLayer(GameLayers.EnemyName);
            if (enemyLayer >= 0) root.layer = enemyLayer;
            root.transform.position = new Vector3(feet.x, feet.y + 0.02f, 0f);

            var body = root.AddComponent<Rigidbody2D>();
            body.gravityScale = 3f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var capsule = root.AddComponent<CapsuleCollider2D>();
            capsule.direction = CapsuleDirection2D.Vertical;
            capsule.size = new Vector2(1.1f, 2.9f);
            capsule.offset = new Vector2(0f, 1.45f);
            capsule.sharedMaterial = EditorBuildUtility.LoadOrCreateNoFrictionMaterial(TownLevelBuilder.NoFrictionPath);

            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.layer = root.layer;
            var renderer = visual.AddComponent<SpriteRenderer>();
            Sprite[] draw = Row(BossRows[2]);
            renderer.sprite = draw[0];
            renderer.sortingOrder = 9;

            Health health = root.AddComponent<Health>();
            var healthSo = new SerializedObject(health);
            healthSo.FindProperty("maxHealth").floatValue = maxHealth;
            healthSo.FindProperty("invulnerabilityAfterHit").floatValue = 0.05f;
            healthSo.ApplyModifiedPropertiesWithoutUndo();

            HitFlash flash = root.AddComponent<HitFlash>();
            var flashSo = new SerializedObject(flash);
            flashSo.FindProperty("target").objectReferenceValue = renderer;
            flashSo.FindProperty("flashColor").colorValue = new Color(1f, 0.45f, 0.4f);
            flashSo.ApplyModifiedPropertiesWithoutUndo();

            BossController boss = root.AddComponent<BossController>();
            var so = new SerializedObject(boss);
            so.FindProperty("worldLeft").floatValue = 0f;
            so.FindProperty("worldRight").floatValue = worldRight;
            so.FindProperty("groundLayers").intValue = GameLayers.Ground.value;
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.FindProperty("body").objectReferenceValue = renderer;
            so.FindProperty("idleSprite").objectReferenceValue = draw[0];
            SetSprites(so.FindProperty("walkFrames"), Row(BossRows[0]));
            SetSprites(so.FindProperty("swordFrames"), Row(BossRows[1]));
            SetSprites(so.FindProperty("drawFrames"), draw);
            SetSprites(so.FindProperty("shootFrames"), Row(BossRows[3]));
            GameObject bullet = AssetDatabase.LoadAssetAtPath<GameObject>(BulletPrefabPath);
            so.FindProperty("bulletPrefab").objectReferenceValue = bullet != null ? bullet.GetComponent<Bullet>() : null;
            so.FindProperty("nextScene").stringValue = nextScene ?? string.Empty;
            so.FindProperty("outro").objectReferenceValue = outro;
            so.FindProperty("deathMessage").stringValue = string.Empty;
            so.FindProperty("levelNumber").intValue = levelNumber;
            so.ApplyModifiedPropertiesWithoutUndo();
            return boss;
        }

        private static void CreateHearts(float groundY)
        {
            var go = new GameObject("Health Hearts");
            HeartPickups hearts = go.AddComponent<HeartPickups>();
            var so = new SerializedObject(hearts);
            so.FindProperty("heartSprite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(HeartPath);
            SerializedProperty list = so.FindProperty("spots");
            list.arraySize = HeartSpots.Length;
            for (int i = 0; i < HeartSpots.Length; i++)
            {
                (float x, int floor) = HeartSpots[i];
                float y = floor == 0 ? groundY : WorldY(Walkways[floor - 1].z);
                list.GetArrayElementAtIndex(i).vector2Value = new Vector2(x, y);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetSprites(SerializedProperty list, Sprite[] sprites)
        {
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }

        /// <summary>The boss4.png health bar, small in the top-right corner of the HUD.</summary>
        internal static void CreateBossBar()
        {
            CombatHUD hud = Object.FindFirstObjectByType<CombatHUD>(FindObjectsInactive.Include);
            if (hud == null)
            {
                Debug.LogWarning("[Boss] No HUD found; the boss health bar was not added.");
                return;
            }

            Transform old = hud.transform.Find(BossBarName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            Sprite frameSprite = EditorBuildUtility.LoadSprite(BossBarFramePath);
            Vector2 art = frameSprite != null ? frameSprite.rect.size : new Vector2(1258f, 285f);
            float scale = BarWidth / art.x;

            var rootObject = new GameObject(BossBarName, typeof(RectTransform));
            rootObject.transform.SetParent(hud.transform, false);
            var root = (RectTransform)rootObject.transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(1f, 1f);
            root.anchoredPosition = new Vector2(-4f, -4f);
            root.sizeDelta = art * scale;
            root.localScale = Vector3.one * BarCornerScale;
            var group = rootObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            Image frame = BarImage(root, "Frame Art", frameSprite, new Rect(0f, 0f, art.x, art.y), scale);
            frame.preserveAspect = false;
            Sprite red = EditorBuildUtility.LoadSprite(BossBarFillPath);
            Image trail = BarImage(root, "Damage Trail", red, BarRed, scale);
            trail.color = new Color(1f, 0.78f, 0.55f, 0.9f);
            Image fill = BarImage(root, "Health Fill", red, BarRed, scale);
            Image stagger = BarImage(root, "Stagger Fill", EditorBuildUtility.LoadSprite(BossBarStaggerPath), BarGold, scale);
            foreach (Image image in new[] { trail, fill, stagger })
            {
                image.type = Image.Type.Filled;
                image.fillMethod = Image.FillMethod.Horizontal;
                image.fillOrigin = (int)Image.OriginHorizontal.Left;
                image.fillAmount = 1f;
            }

            stagger.fillAmount = 0f;

            Text hp = BarText(root, "HP Label", "HP 5000 / 5000", 4, BarHpText, scale, TextAnchor.MiddleLeft);
            hp.supportRichText = true;
            Text percent = BarText(root, "Percent Label", "100%", 5, BarPercent, scale, TextAnchor.MiddleCenter);
            Text phase = BarText(root, "Phase Label", "EVRE 1", 4, BarPhase, scale, TextAnchor.MiddleCenter);
            phase.color = new Color(0.95f, 0.8f, 0.45f);

            BossHealthBar bar = rootObject.AddComponent<BossHealthBar>();
            var so = new SerializedObject(bar);
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("fill").objectReferenceValue = fill;
            so.FindProperty("trail").objectReferenceValue = trail;
            so.FindProperty("stagger").objectReferenceValue = stagger;
            so.FindProperty("hpLabel").objectReferenceValue = hp;
            so.FindProperty("percentLabel").objectReferenceValue = percent;
            so.FindProperty("phaseLabel").objectReferenceValue = phase;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A child placed over the given rect of the bar art (pixels, from the top-left).</summary>
        private static RectTransform BarRect(RectTransform root, GameObject go, Rect pixels, float scale)
        {
            go.transform.SetParent(root, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(pixels.x, -pixels.y) * scale;
            rect.sizeDelta = pixels.size * scale;
            return rect;
        }

        private static Image BarImage(RectTransform root, string name, Sprite sprite, Rect pixels, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform));
            BarRect(root, go, pixels, scale);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private static Text BarText(RectTransform root, string name, string content, int size, Rect pixels, float scale, TextAnchor alignment)
        {
            Text text = ThemeBuilder.CreateText(root, name, content, size, Vector2.zero, pixels.size * scale);
            BarRect(root, text.gameObject, pixels, scale);
            text.alignment = alignment;
            return text;
        }

        // ---------------------------------------------------------- build list

        private static void AddToBuildSettingsAfterTown()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int town = scenes.FindIndex(s => s.path == TownLevelBuilder.ScenePath);
            scenes.Insert(town >= 0 ? town + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
