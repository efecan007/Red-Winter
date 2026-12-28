using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.CameraSystem;
using DarkFantasy.Core;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the playable town scene from the downloaded packs:
    ///   GothicVania Town (ansimuz, public domain)  - tilemap, props, parallax, townsfolk, title art
    ///   Fantasy Warrior (LuizMelo, CC0)            - the player character
    ///   Music by Pascal Belisle                    - credit required, shown on the title screen
    /// The level layout is read from the pack's own Tiled map (map.json), so it matches the original.
    /// </summary>
    public static class TownLevelBuilder
    {
        private const string MenuRoot = "Dark Fantasy/";

        private const string TownFolder = "Assets/Art/GothicVania-town-files";
        private const string TilesetPath = TownFolder + "/PNG/environment/layers/tileset.png";
        private const string BackgroundPath = TownFolder + "/PNG/environment/layers/background.png";
        private const string MiddlegroundPath = TownFolder + "/PNG/environment/layers/middleground.png";
        private const string PropsFolder = TownFolder + "/PNG/environment/props-sliced";
        private const string NpcFolder = TownFolder + "/PNG/sprites";
        private const string TitleFolder = TownFolder + "/PNG/title-screen";
        private const string MapJsonPath = TownFolder + "/code/phaser-code/assets/maps/map.json";
        private const string MusicPath = TownFolder + "/Music/rpg_village02__loop.ogg";

        private const string WarriorFolder = "Assets/Art/Fantasy Warrior/Sprites";
        // Owner-supplied roll frames, cut to the warrior's pixel scale: 64x64 cells, feet 4 px up.
        private const string WarriorRollPath = "Assets/Art/Warrior Roll/WarriorRoll.png";
        private const int WarriorRollCell = 64;
        private static readonly Vector2 WarriorRollPivot = new Vector2(0.5f, 4f / 64f);

        private const string GeneratedFolder = "Assets/Art/Generated";
        private const string TilesFolder = GeneratedFolder + "/Tiles";
        private const string WarriorAnimFolder = GeneratedFolder + "/Warrior";
        private const string WarriorControllerPath = WarriorAnimFolder + "/Warrior.controller";
        internal const string NoFrictionPath = GeneratedFolder + "/NoFriction.physicsMaterial2D";

        internal const string WarriorPrefabPath = "Assets/Prefabs/Warrior.prefab";
        internal const string ScenePath = "Assets/Scenes/Town.unity";

        private const int PixelsPerUnit = 16;
        private const int TileSize = 16;

        // Warrior sheets are strips of 162x162 frames; the feet sit 61 px above the frame bottom.
        private const int WarriorFrameSize = 162;
        private static readonly Vector2 WarriorPivot = new Vector2(0.5f, 61f / 162f);
        internal static readonly Vector2 WarriorCollider = new Vector2(1f, 2.7f);

        // Tile ids the original Phaser game marked as solid (Tiled gids).
        private static readonly HashSet<int> SolidGids = new HashSet<int> { 1, 354, 356, 203, 204, 206, 208, 209, 270, 271, 272 };
        // Everything from this map row down is the street and the earth below it.
        private const int FirstSolidGroundRow = 15;

        internal const string ControlsText =
            "A/D veya \u2190 \u2192  y\u00fcr\u00fc    Shift  ko\u015f    Space/W  z\u0131pla    J/Sol t\u0131k  sald\u0131r    K  kalkan    L  yuvarlan    W/S  t\u0131rman    Esc  duraklat";

        private static readonly Color AmbientColor = new Color(0.82f, 0.78f, 0.95f);
        private static readonly Color LampColor = new Color(1f, 0.72f, 0.38f);

        // Prop placements from the original game.js (pixels, top-left anchored, y down).
        private static readonly (string sprite, int x, int y)[] PropPlacements =
        {
            ("house-a", 25 * 16, 3 * 16 + 2),
            ("house-b", 35 * 16, -10),
            ("house-a", 48 * 16, 3 * 16 + 2),
            ("crate-stack", 1 * 16 - 32, 10 * 16 + 7),
            ("crate-stack", 76 * 16 - 32, 10 * 16 + 7),
            ("street-lamp", 1 * 16, 8 * 16),
            ("street-lamp", 26 * 16, 8 * 16),
            ("street-lamp", 60 * 16, 8 * 16),
            ("well", 17 * 16, 11 * 16 - 3),
            ("sign", 42 * 16 - 5, 10 * 16),
            ("barrel", 3 * 16, 13 * 16),
            ("barrel", 5 * 16, 13 * 16),
            ("barrel", 70 * 16, 13 * 16),
            ("barrel", 71 * 16 + 8, 13 * 16),
            ("wagon", 54 * 16 + 8, 10 * 16),
            ("crate", 23 * 16, 13 * 16 - 6),
        };

        // Villagers: sprite folder prefix, map column, map row, roaming radius.
        private static readonly (string name, float col, float row, float radius)[] Villagers =
        {
            ("bearded", 5f, 13f, 3f),
            ("hat-man", 18f, 6f, 2.5f),
            ("oldman", 35f, 13f, 3f),
            ("woman", 60f, 13f, 3f),
        };

        // ------------------------------------------------------------------ menu

        [MenuItem(MenuRoot + "Build Town Level (Full Game Scene)", priority = 0)]
        public static void BuildTown()
        {
            if (!File.Exists(MapJsonPath) || !Directory.Exists(WarriorFolder))
            {
                EditorUtility.DisplayDialog("Dark Fantasy", "GothicVania Town or Fantasy Warrior files were not found under Assets/Art.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Dark Fantasy", $"{ScenePath} already exists. Rebuild it from scratch?", "Rebuild", "Cancel"))
            {
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Dark Fantasy", "Layers", 0.05f);
                EditorBuildUtility.EnsureGameLayers();

                TiledMap map = JsonUtility.FromJson<TiledMap>(File.ReadAllText(MapJsonPath));
                TiledLayer tileLayer = map.layers.First(l => l.type == "tilelayer");

                EditorUtility.DisplayProgressBar("Dark Fantasy", "Tileset", 0.15f);
                Dictionary<int, TileBase> tiles = BuildTiles(map, tileLayer);

                EditorUtility.DisplayProgressBar("Dark Fantasy", "Sprites", 0.35f);
                ImportEnvironmentSprites();

                EditorUtility.DisplayProgressBar("Dark Fantasy", "Warrior", 0.55f);
                GameObject warriorPrefab = BuildWarrior();

                EditorUtility.DisplayProgressBar("Dark Fantasy", "Scene", 0.75f);
                BuildScene(map, tileLayer, tiles, warriorPrefab);

                EditorUtility.DisplayProgressBar("Dark Fantasy", "Combat", 0.9f);
                CombatSetupBuilder.ApplyCombatToOpenScene();

                AssetDatabase.SaveAssets();
                Debug.Log($"[Setup] Town scene built at {ScenePath}. Press Play, then Enter.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ----------------------------------------------------------------- tiles

        private static Dictionary<int, TileBase> BuildTiles(TiledMap map, TiledLayer layer)
        {
            TiledTileset tileset = map.tilesets[0];
            Vector2Int textureSize = EditorBuildUtility.GetTextureSize(TilesetPath);
            int columns = tileset.columns > 0 ? tileset.columns : textureSize.x / TileSize;

            int[] usedGids = layer.data.Where(g => g > 0).Distinct().OrderBy(g => g).ToArray();
            var slices = usedGids.Select(gid =>
            {
                int index = gid - tileset.firstgid;
                int x = index % columns * TileSize;
                int yFromTop = index / columns * TileSize;
                return new SpriteSlice(TileName(gid), new Rect(x, textureSize.y - yFromTop - TileSize, TileSize, TileSize), new Vector2(0.5f, 0.5f));
            }).ToList();

            EditorBuildUtility.ImportSlicedSprites(TilesetPath, PixelsPerUnit, slices);
            Dictionary<string, Sprite> sprites = EditorBuildUtility.LoadSpritesByName(TilesetPath);

            EditorBuildUtility.EnsureFolder(TilesFolder);
            var tiles = new Dictionary<int, TileBase>();
            foreach (int gid in usedGids)
            {
                sprites.TryGetValue(TileName(gid), out Sprite sprite);
                tiles[gid] = LoadOrCreateTile($"{TilesFolder}/{TileName(gid)}.asset", sprite, Tile.ColliderType.None);
            }

            // Invisible solid cell for the collision tilemap; the sprite only exists so the shape is valid.
            Sprite anySprite = sprites.Values.FirstOrDefault();
            tiles[0] = LoadOrCreateTile($"{TilesFolder}/collision.asset", anySprite, Tile.ColliderType.Grid);
            return tiles;
        }

        private static string TileName(int gid) => $"tile_{gid}";

        private static Tile LoadOrCreateTile(string path, Sprite sprite, Tile.ColliderType colliderType)
        {
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, path);
            }

            tile.sprite = sprite;
            tile.colliderType = colliderType;
            EditorUtility.SetDirty(tile);
            return tile;
        }

        // --------------------------------------------------------------- sprites

        private static void ImportEnvironmentSprites()
        {
            EditorBuildUtility.ImportSingleSprite(BackgroundPath, PixelsPerUnit, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect);
            EditorBuildUtility.ImportSingleSprite(MiddlegroundPath, PixelsPerUnit, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect);

            foreach (string path in EditorBuildUtility.NaturalSortedFiles(PropsFolder, "*.png"))
            {
                EditorBuildUtility.ImportSingleSprite(path, PixelsPerUnit, new Vector2(0f, 1f));
            }

            foreach (string folder in Directory.GetDirectories(NpcFolder))
            {
                foreach (string path in EditorBuildUtility.NaturalSortedFiles(folder, "*.png"))
                {
                    EditorBuildUtility.ImportSingleSprite(path, PixelsPerUnit, new Vector2(0.5f, 0f));
                }
            }

            foreach (string path in EditorBuildUtility.NaturalSortedFiles(TitleFolder, "*.png"))
            {
                EditorBuildUtility.ImportSingleSprite(path, PixelsPerUnit, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect);
            }
        }

        private static Sprite[] NpcFrames(string name, string animation)
        {
            string folder = $"{NpcFolder}/{name}-{animation}";
            return Directory.Exists(folder)
                ? EditorBuildUtility.NaturalSortedFiles(folder, "*.png").Select(EditorBuildUtility.LoadSprite).Where(s => s != null).ToArray()
                : new Sprite[0];
        }

        // --------------------------------------------------------------- warrior

        private static Dictionary<string, Sprite[]> ImportWarriorSheets()
        {
            var sheets = new Dictionary<string, Sprite[]>();
            foreach (string path in Directory.GetFiles(WarriorFolder, "*.png").Select(p => p.Replace('\\', '/')))
            {
                string sheet = Path.GetFileNameWithoutExtension(path);
                string prefix = "warrior_" + sheet.ToLowerInvariant().Replace(' ', '_');
                EditorBuildUtility.ImportSpriteStrip(path, prefix, WarriorFrameSize, WarriorFrameSize, PixelsPerUnit, WarriorPivot);
                sheets[sheet] = EditorBuildUtility.LoadSlicedSprites(path);
            }

            return sheets;
        }

        private static Sprite[] Sheet(Dictionary<string, Sprite[]> sheets, string sheetName)
        {
            return sheets.TryGetValue(sheetName, out Sprite[] frames) ? frames : new Sprite[0];
        }

        /// <summary>
        /// Slices the Fantasy Warrior sheets and (re)builds the shared animator: locomotion plus
        /// three attacks, hurt and death. Used by the player and, tinted, by the Shadow Knights.
        /// </summary>
        internal static AnimatorController BuildWarriorController(out Sprite firstIdleFrame)
        {
            Dictionary<string, Sprite[]> sheets = ImportWarriorSheets();
            Sprite[] idle = Sheet(sheets, "Idle");
            firstIdleFrame = idle.Length > 0 ? idle[0] : null;

            string folder = WarriorAnimFolder;
            return EditorBuildUtility.BuildLocomotionController(WarriorControllerPath,
                EditorBuildUtility.BuildClip(folder + "/Warrior_Idle.anim", idle, 10f, true),
                EditorBuildUtility.BuildClip(folder + "/Warrior_Run.anim", Sheet(sheets, "Run"), 12f, true),
                EditorBuildUtility.BuildClip(folder + "/Warrior_Jump.anim", Sheet(sheets, "Jump"), 10f, false),
                EditorBuildUtility.BuildClip(folder + "/Warrior_Fall.anim", Sheet(sheets, "Fall"), 10f, true),
                new ActionClip("Attack1", EditorBuildUtility.BuildClip(folder + "/Warrior_Attack1.anim", Sheet(sheets, "Attack1"), 14f, false), AnimatorParams.Attack1Name),
                new ActionClip("Attack2", EditorBuildUtility.BuildClip(folder + "/Warrior_Attack2.anim", Sheet(sheets, "Attack2"), 14f, false), AnimatorParams.Attack2Name),
                new ActionClip("Attack3", EditorBuildUtility.BuildClip(folder + "/Warrior_Attack3.anim", Sheet(sheets, "Attack3"), 14f, false), AnimatorParams.Attack3Name),
                new ActionClip("Hurt", EditorBuildUtility.BuildClip(folder + "/Warrior_Hurt.anim", Sheet(sheets, "Take hit"), 10f, false), AnimatorParams.HurtName),
                new ActionClip("Death", EditorBuildUtility.BuildClip(folder + "/Warrior_Death.anim", Sheet(sheets, "Death"), 10f, false), AnimatorParams.DeathName),
                // 8 frames over the 0.5 s roll (PlayerRoll.duration).
                new ActionClip("Roll", EditorBuildUtility.BuildClip(folder + "/Warrior_Roll.anim", ImportRollFrames(), 16f, false), AnimatorParams.RollName));
        }

        private static Sprite[] ImportRollFrames()
        {
            if (!File.Exists(WarriorRollPath))
            {
                return new Sprite[0];
            }

            AssetDatabase.ImportAsset(WarriorRollPath, ImportAssetOptions.ForceSynchronousImport);
            EditorBuildUtility.ImportSpriteStrip(WarriorRollPath, "warrior_roll", WarriorRollCell, WarriorRollCell, PixelsPerUnit, WarriorRollPivot);
            return EditorBuildUtility.LoadSlicedSprites(WarriorRollPath);
        }

        private static GameObject BuildWarrior()
        {
            AnimatorController controller = BuildWarriorController(out Sprite idleFrame);
            return EditorBuildUtility.BuildPlayerPrefab(new EditorBuildUtility.PlayerPrefabSpec
            {
                PrefabPath = WarriorPrefabPath,
                DefaultSprite = idleFrame,
                Animator = controller,
                Material = EditorBuildUtility.LoadOrCreateNoFrictionMaterial(NoFrictionPath),
                ColliderSize = WarriorCollider,
                GravityScale = 3f,
                MoveSpeed = 7f,
                // ~5.8 units high: enough to reach the window ledges 5 units above the street.
                JumpForce = 18.5f,
                SortingOrder = 10
            });
        }

        // ----------------------------------------------------------------- scene

        private static void BuildScene(TiledMap map, TiledLayer layer, Dictionary<int, TileBase> tiles, GameObject warriorPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            float mapWidth = layer.width;
            float mapHeight = layer.height;

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(warriorPrefab);
            player.transform.position = new Vector3(8f, 4f, 0f);

            Camera camera = CreateCamera(player.transform, new Rect(0f, 0f, mapWidth, mapHeight));
            CreateLighting();
            CreateBackgrounds(camera.transform, mapHeight);
            CreateTilemaps(layer, tiles);
            CreateBounds(mapWidth, mapHeight);
            CreateProps(mapHeight);
            CreateVillagers(mapHeight);
            CreateGameManager();
            CreateMusic();
            CreateUI();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettingsFirst(ScenePath);
        }

        private static Camera CreateCamera(Transform target, Rect bounds)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(target.position.x, 7f, -10f);

            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 7f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.11f, 0.2f);
            go.AddComponent<AudioListener>();

            // 400x224 reference at 16 PPU = 14 units tall, same as orthographicSize 7; keeps pixels crisp.
            var pixelPerfect = go.AddComponent<PixelPerfectCamera>();
            pixelPerfect.assetsPPU = PixelsPerUnit;
            pixelPerfect.refResolutionX = 400;
            pixelPerfect.refResolutionY = 224;

            var follow = go.AddComponent<CameraFollow2D>();
            var so = new SerializedObject(follow);
            so.FindProperty("target").objectReferenceValue = target;
            so.FindProperty("bounds").rectValue = bounds;
            so.ApplyModifiedPropertiesWithoutUndo();
            return camera;
        }

        private static void CreateLighting()
        {
            var go = new GameObject("Global Light 2D");
            Light2D light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 0.75f;
            light.color = AmbientColor;
            ApplyToAllSortingLayers(light);
        }

        private static void ApplyToAllSortingLayers(Light2D light)
        {
            var so = new SerializedObject(light);
            SerializedProperty layers = so.FindProperty("m_ApplyToSortingLayers");
            if (layers == null)
            {
                return;
            }

            SortingLayer[] all = SortingLayer.layers;
            layers.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                layers.GetArrayElementAtIndex(i).intValue = all[i].id;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateBackgrounds(Transform cameraTransform, float mapHeight)
        {
            var root = new GameObject("Background");
            // Images are 18 units tall and line up with the map's top edge, as in the original game.
            CreateParallax(root.transform, "Sky", BackgroundPath, -100, 0.8f, mapHeight, cameraTransform);
            CreateParallax(root.transform, "Town Silhouette", MiddlegroundPath, -90, 0.5f, mapHeight, cameraTransform);
        }

        private static void CreateParallax(Transform parent, string name, string spritePath, int order, float factor,
            float mapHeight, Transform cameraTransform)
        {
            Sprite sprite = EditorBuildUtility.LoadSprite(spritePath);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            float height = sprite != null ? sprite.bounds.size.y : 18f;
            float width = sprite != null ? sprite.bounds.size.x : 24f;
            go.transform.position = new Vector3(0f, mapHeight - height * 0.5f, 0f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.tileMode = SpriteTileMode.Continuous;
            renderer.size = new Vector2(width * 4f, height);
            renderer.sortingOrder = order;

            var parallax = go.AddComponent<ParallaxLayer>();
            var so = new SerializedObject(parallax);
            so.FindProperty("parallaxFactor").floatValue = factor;
            so.FindProperty("cameraTransform").objectReferenceValue = cameraTransform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateTilemaps(TiledLayer layer, Dictionary<int, TileBase> tiles)
        {
            var gridObject = new GameObject("Level");
            var grid = gridObject.AddComponent<Grid>();
            grid.cellSize = Vector3.one;

            // Visual tiles
            var visualObject = new GameObject("Tiles");
            visualObject.transform.SetParent(gridObject.transform, false);
            var visual = visualObject.AddComponent<Tilemap>();
            var visualRenderer = visualObject.AddComponent<TilemapRenderer>();
            visualRenderer.sortingOrder = -10;

            // Collision, kept separate so solid cells do not depend on which art tile is used
            var collisionObject = new GameObject("Collision");
            collisionObject.transform.SetParent(gridObject.transform, false);
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            if (groundLayer >= 0)
            {
                collisionObject.layer = groundLayer;
            }

            var collision = collisionObject.AddComponent<Tilemap>();
            var tilemapCollider = collisionObject.AddComponent<TilemapCollider2D>();
            var body = collisionObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var composite = collisionObject.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;

            for (int row = 0; row < layer.height; row++)
            {
                for (int col = 0; col < layer.width; col++)
                {
                    int gid = layer.data[row * layer.width + col];
                    var cell = new Vector3Int(col, layer.height - 1 - row, 0);

                    if (gid > 0 && tiles.TryGetValue(gid, out TileBase tile))
                    {
                        visual.SetTile(cell, tile);
                    }

                    if (row >= FirstSolidGroundRow || SolidGids.Contains(gid))
                    {
                        collision.SetTile(cell, tiles[0]);
                    }
                }
            }

            visual.CompressBounds();
            collision.CompressBounds();
        }

        private static void CreateBounds(float mapWidth, float mapHeight)
        {
            var root = new GameObject("World Bounds");
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            CreateWall(root.transform, "Left", new Vector2(-0.5f, mapHeight), new Vector2(1f, mapHeight * 3f), groundLayer);
            CreateWall(root.transform, "Right", new Vector2(mapWidth + 0.5f, mapHeight), new Vector2(1f, mapHeight * 3f), groundLayer);
        }

        private static void CreateWall(Transform parent, string name, Vector2 position, Vector2 size, int layer)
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

        private static void CreateProps(float mapHeight)
        {
            var root = new GameObject("Props");
            var lampLights = new GameObject("Lamp Lights");

            foreach ((string spriteName, int x, int y) in PropPlacements)
            {
                Sprite sprite = EditorBuildUtility.LoadSprite($"{PropsFolder}/{spriteName}.png");
                var go = new GameObject(spriteName);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(x / (float)PixelsPerUnit, mapHeight - y / (float)PixelsPerUnit, 0f);

                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = spriteName.StartsWith("house") ? -6 : -4;

                if (spriteName == "street-lamp" && sprite != null)
                {
                    // Warm glow around the lamp head.
                    var lightObject = new GameObject("Lamp Light");
                    lightObject.transform.SetParent(lampLights.transform, false);
                    lightObject.transform.position = go.transform.position + new Vector3(sprite.bounds.size.x * 0.5f, -0.8f, 0f);

                    Light2D light = lightObject.AddComponent<Light2D>();
                    light.lightType = Light2D.LightType.Point;
                    light.color = LampColor;
                    light.intensity = 1.1f;
                    light.pointLightInnerRadius = 0.5f;
                    light.pointLightOuterRadius = 6f;
                    ApplyToAllSortingLayers(light);
                }
            }
        }

        private static void CreateVillagers(float mapHeight)
        {
            var root = new GameObject("Townsfolk");
            int npcLayer = LayerMask.NameToLayer(Townsfolk.LayerName);
            PhysicsMaterial2D noFriction = EditorBuildUtility.LoadOrCreateNoFrictionMaterial(NoFrictionPath);

            foreach ((string name, float col, float row, float radius) in Villagers)
            {
                Sprite[] idle = NpcFrames(name, "idle");
                Sprite[] walk = NpcFrames(name, "walk");
                if (idle.Length == 0)
                {
                    continue;
                }

                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(col, mapHeight - row + 0.5f, 0f);
                if (npcLayer >= 0)
                {
                    go.layer = npcLayer;
                }

                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = idle[0];
                renderer.sortingOrder = 5;

                var body = go.AddComponent<Rigidbody2D>();
                body.gravityScale = 3f;
                body.freezeRotation = true;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;

                // Sprite pivot is at the feet, so the capsule sits above the transform.
                float height = idle[0].bounds.size.y * 0.9f;
                var capsule = go.AddComponent<CapsuleCollider2D>();
                capsule.size = new Vector2(0.8f, height);
                capsule.offset = new Vector2(0f, height * 0.5f);
                capsule.sharedMaterial = noFriction;

                var folk = go.AddComponent<Townsfolk>();
                var so = new SerializedObject(folk);
                SetSpriteArray(so.FindProperty("idleFrames"), idle);
                SetSpriteArray(so.FindProperty("walkFrames"), walk);
                so.FindProperty("wanderRadius").floatValue = radius;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetSpriteArray(SerializedProperty property, Sprite[] sprites)
        {
            property.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }

        private static void CreateGameManager()
        {
            var go = new GameObject("GameManager");
            var manager = go.AddComponent<GameManager>();
            var so = new SerializedObject(manager);
            so.FindProperty("initialState").enumValueIndex = (int)GameState.Booting;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateMusic()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath);
            if (clip == null)
            {
                return;
            }

            var go = new GameObject("Music");
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;
            source.volume = 0.45f;
        }

        // -------------------------------------------------------------------- UI

        private static void CreateUI()
        {
            var canvasObject = new GameObject("UI");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // Same logical resolution as the original game, so the pixel art title keeps its size.
            scaler.referenceResolution = new Vector2(430f, 272f);
            scaler.matchWidthOrHeight = 1f;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Title screen
            GameObject title = CreatePanel(canvasObject.transform, "Title Screen", new Color(0.05f, 0.03f, 0.08f, 0.6f));
            CreateImage(title.transform, "Logo", $"{TitleFolder}/title-screen.png", new Vector2(0f, 40f));
            GameObject prompt = CreateImage(title.transform, "Press Enter", $"{TitleFolder}/press-enter-text.png", new Vector2(0f, -55f));
            CreateText(title.transform, "Controls", font, ControlsText,
                9, new Vector2(0f, -85f), new Vector2(420f, 16f));

            // Pause screen
            GameObject pause = CreatePanel(canvasObject.transform, "Pause Screen", new Color(0f, 0f, 0f, 0.55f));
            CreateText(pause.transform, "Paused", font, "DURAKLATILDI", 20, new Vector2(0f, 10f), new Vector2(300f, 30f));
            CreateText(pause.transform, "Hint", font, "Devam etmek için Esc", 9, new Vector2(0f, -15f), new Vector2(300f, 16f));
            pause.SetActive(false);

            var screens = canvasObject.AddComponent<GameScreensUI>();
            var so = new SerializedObject(screens);
            so.FindProperty("titleScreen").objectReferenceValue = title;
            so.FindProperty("pauseScreen").objectReferenceValue = pause;
            so.FindProperty("blinkingPrompt").objectReferenceValue = prompt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static GameObject CreatePanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go;
        }

        internal static GameObject CreateImage(Transform parent, string name, string spritePath, Vector2 position)
        {
            Sprite sprite = EditorBuildUtility.LoadSprite(spritePath);
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = position;
            // One canvas unit per source pixel at the reference resolution.
            rect.sizeDelta = sprite != null ? sprite.rect.size : new Vector2(100f, 20f);
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return go;
        }

        internal static Text CreateText(Transform parent, string name, Font font, string content, int size, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = box;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.93f, 0.86f, 0.75f);
            text.raycastTarget = false;
            return text;
        }

        // ------------------------------------------------------------ build list

        private static void AddSceneToBuildSettingsFirst(string path)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------- Tiled map model
        // Filled by JsonUtility, so the compiler cannot see the assignments.
#pragma warning disable 0649
        [Serializable]
        private class TiledMap
        {
            public int width;
            public int height;
            public TiledLayer[] layers;
            public TiledTileset[] tilesets;
        }

        [Serializable]
        private class TiledLayer
        {
            public string name;
            public string type;
            public int width;
            public int height;
            public int[] data;
        }

        [Serializable]
        private class TiledTileset
        {
            public int firstgid;
            public int columns;
        }
#pragma warning restore 0649
    }
}
