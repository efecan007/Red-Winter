using System.Collections.Generic;
using System.IO;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Enemies;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Adds the combat layer to the town: attack/hurt/death animations, Health and PlayerCombat
    /// on the existing Warrior prefab (edited in place so scene references survive), the
    /// soldier enemy prefab (shoots bullets), enemies in the scene, the combat director, HUD and game
    /// over screen. Everything else in the scene is left untouched. Safe to run again.
    /// </summary>
    public static class CombatSetupBuilder
    {
        // Kept at its old path so the scene's reference to it survives.
        private const string EnemyPrefabPath = "Assets/Prefabs/ShadowKnight.prefab";
        internal const string BulletPrefabPath = "Assets/Prefabs/Bullet.prefab";
        private const string EnemyArtFolder = "Assets/Art/Enemies";
        private const string SoldierWalkPath = EnemyArtFolder + "/SoldierWalk.png";
        private const string BulletSpritePath = EnemyArtFolder + "/Bullet.png";
        private const string MuzzleFlashPath = EnemyArtFolder + "/MuzzleFlash.png";
        private const string ShieldSpritePath = "Assets/Art/Theme/Shield.png";
        // The shield art is 229 px tall: about 2.05 units, up to the hero's chin (he is 2.85 tall).
        private const float ShieldPixelsPerUnit = 112f;

        // SoldierWalk.png: 8 frames of 353x503 px side by side, heads lined up, feet 2 px above the
        // bottom. Frame 1 is the standing pose (also used for shooting): feet centred at x = 132,
        // gun muzzle at (349, 142) from the cell's top-left.
        private const int SoldierFrames = 8;
        private static readonly Vector2Int SoldierCell = new Vector2Int(353, 503);
        private const float SoldierPixelsPerUnit = 172f;
        private static readonly Vector2 SoldierPivot = new Vector2(132f / 353f, 2f / 503f);
        private static readonly Vector2 SoldierMuzzle = new Vector2((349f - 132f) / 172f, (503f - 2f - 142f) / 172f);
        private const string EnemiesRootName = "Enemies";
        internal const string SpawnRootName = "Enemy Spawns";
        private const string HudName = "HUD";
        private const string GameOverName = "Game Over Screen";


        // Street level is y = 2; enemies spawn a little above it and drop in.
        // Both map edges plus the middle, so waves come from both sides.
        private static readonly float[] SpawnX = { 3.5f, 38f, 73f };
        private const float SpawnY = 4f;

        [MenuItem("Dark Fantasy/Add Combat To Town Scene", priority = 1)]
        public static void AddCombatMenu()
        {
            AddCombatMenuInternal();
        }

        /// <returns>False when the user cancelled or the town scene is missing.</returns>
        internal static bool AddCombatMenuInternal()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Dark Fantasy", "Stop Play mode first, then run this again.", "OK");
                return false;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }

            if (!File.Exists(TownLevelBuilder.ScenePath))
            {
                EditorUtility.DisplayDialog("Dark Fantasy", "Build the town first: Dark Fantasy > Build Town Level.", "OK");
                return false;
            }

            if (EditorSceneManager.GetActiveScene().path != TownLevelBuilder.ScenePath)
            {
                EditorSceneManager.OpenScene(TownLevelBuilder.ScenePath);
            }

            ApplyCombatToOpenScene();
            return true;
        }

        // Bump when the setup changes in a way existing projects must re-run.
        // 2: animation assets are updated in place, repairing controllers lost by v1's delete-and-recreate.
        // 3: winter city theme (background, star health bar, pixel font menus).
        // 4: Soviet winter buildings replace the GothicVania houses.
        // 5: the old GothicVania street props are shrunk to suit the new buildings.
        // 6: the new buildings are drawn larger.
        // 7: enemies are rifle soldiers that shoot bullets.
        // 8: the player's collider gets its intended size back.
        // 9: soldiers walk with an 8-frame animation.
        // 25: the last wave leads to Level 2 instead of ending the game.
        // 26: the controls list mentions climbing (Level 2 ladders).
        // 27: level select screen under "OYNA" on the title menu.
        // 28: Level 3 (factory yard) on the level select; the Komutan leads there.
        // 29: the rifle on the hero's back (shown once the factory man gives it); the factory hall.
        // 30: the rifle fires (hold U), 40-round magazine, R changes it; ammo in the HUD.
        // 31: no magazine change (40 rounds in all); the rifle only from the Level 3 hall on.
        // 32: Level 4 (the bunker) on the level select.
        // 33: no art credit line on the title screen.
        // 34: Level 5 (the fortress, the Komutan's last fight) on the level select.
        // 35: The_Empty_Terminal plays while the game is paused.
        // 36: the owner's title painting as the main menu (painted words as buttons, star marker).
        // 37: the castle's two drawn sword moves follow the usual three swings everywhere.
        // 38: the hero's sword-swing frames have their boots back and the idle picture's height.
        // 39: walking behind the raised shield has its own frames (owner's sheet).
        // 40: jump frames, with and without the raised shield (owner's sheets).
        internal const int SetupVersion = 40;
        private static string VersionKey => "DarkFantasy.CombatSetupVersion." + Application.dataPath;

        /// <summary>True when the Warrior prefab has combat and the town scene has wave spawns.</summary>
        internal static bool IsCombatInstalled()
        {
            if (EditorPrefs.GetInt(VersionKey, 0) < SetupVersion)
            {
                return false;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TownLevelBuilder.WarriorPrefabPath);
            bool playerReady = prefab != null && prefab.GetComponent<PlayerCombat>() != null;
            bool wavesReady = File.Exists(TownLevelBuilder.ScenePath)
                              && File.ReadAllText(TownLevelBuilder.ScenePath).Contains("m_Name: " + SpawnRootName)
                              && File.ReadAllText(TownLevelBuilder.ScenePath).Contains(BuildingsBuilder.SceneMarker);
            return playerReady && wavesReady;
        }

        internal static void ApplyCombatToOpenScene()
        {
            EditorBuildUtility.EnsureGameLayers();
            ThemeBuilder.ImportAssets();
            BuildingsBuilder.ImportAssets();

            AnimatorController controller = TownLevelBuilder.BuildWarriorController(out Sprite _);
            UpgradePlayerPrefab(controller);
            GameObject enemyPrefab = BuildEnemyPrefab();

            CombatDirector director = EnsureDirector();
            SetUpWaves(director, enemyPrefab);
            EnsureUI();
            ThemeBuilder.ApplyBackground();
            BuildingsBuilder.ApplyToOpenScene();

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            EditorPrefs.SetInt(VersionKey, SetupVersion);
            Debug.Log("[Setup] Combat and waves added: J or left click to attack. Waves: 3, 7 soldiers.");
        }

        // ---------------------------------------------------------------- player

        private static void UpgradePlayerPrefab(AnimatorController controller)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(TownLevelBuilder.WarriorPrefabPath);
            try
            {
                var animator = root.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    animator.runtimeAnimatorController = controller;
                }

                // Earlier builds lost the collider size to PlayerController.Reset(), leaving a capsule
                // much shorter than the warrior: feet sank into the street and bullets flew over the head.
                if (root.TryGetComponent(out CapsuleCollider2D capsule))
                {
                    capsule.size = TownLevelBuilder.WarriorCollider;
                    capsule.offset = Vector2.zero;
                }

                Health health = GetOrAdd<Health>(root);
                var healthSo = new SerializedObject(health);
                healthSo.FindProperty("maxHealth").floatValue = 100f;
                healthSo.FindProperty("invulnerabilityAfterHit").floatValue = 0.8f;
                healthSo.ApplyModifiedPropertiesWithoutUndo();

                HitFlash flash = GetOrAdd<HitFlash>(root);
                var flashSo = new SerializedObject(flash);
                flashSo.FindProperty("target").objectReferenceValue = root.GetComponentInChildren<SpriteRenderer>();
                flashSo.ApplyModifiedPropertiesWithoutUndo();

                PlayerCombat combat = GetOrAdd<PlayerCombat>(root);
                var combatSo = new SerializedObject(combat);
                combatSo.FindProperty("targetLayers").intValue = GameLayers.Enemy.value;
                combatSo.ApplyModifiedPropertiesWithoutUndo();

                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    visual = animator != null ? animator.transform : root.transform;
                }

                AddShield(root, visual);
                GetOrAdd<PlayerRoll>(root);
                HeroBuilder.ApplyHero(root, visual);

                PrefabUtility.SaveAsPrefabAsset(root, TownLevelBuilder.WarriorPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AddShield(GameObject root, Transform visual)
        {
            ThemeBuilder.ImportSprite(ShieldSpritePath, ShieldPixelsPerUnit, 256, SpriteAlignment.BottomCenter);
            Sprite sprite = EditorBuildUtility.LoadSprite(ShieldSpritePath);
            if (sprite == null)
            {
                return;
            }

            // A child of the visual, so it turns with the warrior.
            Transform existing = visual.Find("Shield");
            GameObject shieldObject = existing != null ? existing.gameObject : new GameObject("Shield");
            shieldObject.transform.SetParent(visual, false);
            shieldObject.layer = root.layer;
            SpriteRenderer renderer = GetOrAdd<SpriteRenderer>(shieldObject);
            renderer.sprite = sprite;
            renderer.sortingOrder = 9;

            PlayerShield playerShield = GetOrAdd<PlayerShield>(root);
            var so = new SerializedObject(playerShield);
            so.FindProperty("shield").objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        // ----------------------------------------------------------------- enemy

        private static void ImportEnemyArt()
        {
            ThemeBuilder.ImportSprite(BulletSpritePath, 64f, 64);
            ThemeBuilder.ImportSprite(MuzzleFlashPath, 40f, 64);

            // Feet as the pivot, so the soldier stands on the ground and falls over around them.
            var slices = new List<SpriteSlice>();
            for (int i = 0; i < SoldierFrames; i++)
            {
                var rect = new Rect(i * SoldierCell.x, 0f, SoldierCell.x, SoldierCell.y);
                slices.Add(new SpriteSlice($"soldier_walk_{i + 1}", rect, SoldierPivot));
            }

            EditorBuildUtility.ImportSlicedSprites(SoldierWalkPath, SoldierPixelsPerUnit, slices);

            // Shown smaller than painted, so smooth filtering looks better than point sampling.
            if (AssetImporter.GetAtPath(SoldierWalkPath) is TextureImporter importer
                && (importer.filterMode != FilterMode.Bilinear || importer.mipmapEnabled))
            {
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 4096;
                importer.SaveAndReimport();
            }
        }

        internal static Bullet BuildBulletPrefab()
        {
            var root = new GameObject("Bullet");
            try
            {
                var renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = EditorBuildUtility.LoadSprite(BulletSpritePath);
                renderer.sortingOrder = 12;
                root.AddComponent<Bullet>();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, BulletPrefabPath);
                return prefab.GetComponent<Bullet>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject BuildEnemyPrefab()
        {
            ImportEnemyArt();

            Vector2 colliderSize = TownLevelBuilder.WarriorCollider;
            float feetOffset = -colliderSize.y * 0.5f;

            var root = new GameObject("Soldier");
            try
            {
                int enemyLayer = LayerMask.NameToLayer(GameLayers.EnemyName);
                if (enemyLayer >= 0)
                {
                    root.layer = enemyLayer;
                }

                var body = root.AddComponent<Rigidbody2D>();
                body.gravityScale = 3f;
                body.freezeRotation = true;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var capsule = root.AddComponent<CapsuleCollider2D>();
                capsule.direction = CapsuleDirection2D.Vertical;
                capsule.size = colliderSize;
                capsule.sharedMaterial = EditorBuildUtility.LoadOrCreateNoFrictionMaterial(TownLevelBuilder.NoFrictionPath);

                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = new Vector3(0f, feetOffset, 0f);
                visual.layer = root.layer;
                var spriteRenderer = visual.AddComponent<SpriteRenderer>();
                Sprite[] walkFrames = EditorBuildUtility.LoadSlicedSprites(SoldierWalkPath);
                spriteRenderer.sprite = walkFrames.Length > 0 ? walkFrames[0] : null;
                spriteRenderer.sortingOrder = 9;
                SpriteRig rig = visual.AddComponent<SpriteRig>();
                var rigSo = new SerializedObject(rig);
                rigSo.FindProperty("target").objectReferenceValue = spriteRenderer;
                rigSo.FindProperty("idleSprite").objectReferenceValue = spriteRenderer.sprite;
                SerializedProperty frames = rigSo.FindProperty("walkFrames");
                frames.arraySize = walkFrames.Length;
                for (int i = 0; i < walkFrames.Length; i++)
                {
                    frames.GetArrayElementAtIndex(i).objectReferenceValue = walkFrames[i];
                }

                rigSo.ApplyModifiedPropertiesWithoutUndo();

                // Muzzle flash, child of the visual so it flips with the soldier.
                var flashObject = new GameObject("Muzzle Flash");
                flashObject.transform.SetParent(visual.transform, false);
                flashObject.transform.localPosition = new Vector3(SoldierMuzzle.x + 0.15f, SoldierMuzzle.y, 0f);
                var flashRenderer = flashObject.AddComponent<SpriteRenderer>();
                flashRenderer.sprite = EditorBuildUtility.LoadSprite(MuzzleFlashPath);
                flashRenderer.sortingOrder = 10;
                flashRenderer.enabled = false;

                EnemyGun gun = root.AddComponent<EnemyGun>();
                var gunSo = new SerializedObject(gun);
                gunSo.FindProperty("bulletPrefab").objectReferenceValue = BuildBulletPrefab();
                gunSo.FindProperty("muzzleOffset").vector2Value = new Vector2(SoldierMuzzle.x, SoldierMuzzle.y + feetOffset);
                gunSo.FindProperty("damage").floatValue = 12f;
                gunSo.FindProperty("knockback").floatValue = 5f;
                gunSo.FindProperty("targetLayers").intValue = GameLayers.Player.value;
                gunSo.FindProperty("blockLayers").intValue = GameLayers.Ground.value;
                gunSo.FindProperty("muzzleFlash").objectReferenceValue = flashRenderer;
                gunSo.ApplyModifiedPropertiesWithoutUndo();

                Health health = root.AddComponent<Health>();
                var healthSo = new SerializedObject(health);
                healthSo.FindProperty("maxHealth").floatValue = 70f;
                healthSo.FindProperty("invulnerabilityAfterHit").floatValue = 0.05f;
                healthSo.ApplyModifiedPropertiesWithoutUndo();

                HitFlash flash = root.AddComponent<HitFlash>();
                var flashSo = new SerializedObject(flash);
                flashSo.FindProperty("target").objectReferenceValue = spriteRenderer;
                flashSo.FindProperty("flashColor").colorValue = new Color(1f, 0.35f, 0.35f);
                flashSo.ApplyModifiedPropertiesWithoutUndo();

                EnemyController enemy = root.AddComponent<EnemyController>();
                var enemySo = new SerializedObject(enemy);
                enemySo.FindProperty("visual").objectReferenceValue = visual.transform;
                enemySo.FindProperty("animator").objectReferenceValue = null;
                enemySo.FindProperty("rig").objectReferenceValue = visual.GetComponent<SpriteRig>();
                enemySo.FindProperty("gun").objectReferenceValue = gun;
                // Stops 3-6 units away and shoots from there.
                enemySo.FindProperty("attackRange").floatValue = 7f;
                enemySo.FindProperty("attackCooldown").floatValue = 1.4f;
                enemySo.FindProperty("targetLayers").intValue = GameLayers.Player.value;
                enemySo.FindProperty("groundLayers").intValue = GameLayers.Ground.value;
                enemySo.ApplyModifiedPropertiesWithoutUndo();

                EditorBuildUtility.EnsureFolder(Path.GetDirectoryName(EnemyPrefabPath)?.Replace('\\', '/'));
                return PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ----------------------------------------------------------------- scene

        private static void SetUpWaves(CombatDirector director, GameObject enemyPrefab)
        {
            // Hand-placed enemies from the earlier setup are replaced by wave spawns.
            GameObject placed = GameObject.Find(EnemiesRootName);
            if (placed != null)
            {
                Object.DestroyImmediate(placed);
            }

            GameObject oldSpawns = GameObject.Find(SpawnRootName);
            if (oldSpawns != null)
            {
                Object.DestroyImmediate(oldSpawns);
            }

            var root = new GameObject(SpawnRootName);
            var points = new Transform[SpawnX.Length];
            for (int i = 0; i < SpawnX.Length; i++)
            {
                var point = new GameObject($"Spawn {i + 1}");
                point.transform.SetParent(root.transform, false);
                point.transform.position = new Vector3(SpawnX[i], SpawnY, 0f);
                points[i] = point.transform;
            }

            var so = new SerializedObject(director);
            so.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            // Clearing the town leads to the rail depot (comic intro first).
            so.FindProperty("nextScene").stringValue = Level2Builder.SceneName;
            // The level ends after the second wave; the third was removed at the owner's request.
            SerializedProperty waves = so.FindProperty("waves");
            if (waves.arraySize > 2)
            {
                waves.arraySize = 2;
            }
            SerializedProperty spawnList = so.FindProperty("spawnPoints");
            spawnList.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++)
            {
                spawnList.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CombatDirector EnsureDirector()
        {
            CombatDirector director = Object.FindFirstObjectByType<CombatDirector>();
            if (director != null)
            {
                return director;
            }

            GameManager manager = Object.FindFirstObjectByType<GameManager>();
            GameObject host = manager != null ? manager.gameObject : new GameObject("CombatDirector");
            return host.AddComponent<CombatDirector>();
        }

        private static void EnsureUI()
        {
            GameScreensUI screens = Object.FindFirstObjectByType<GameScreensUI>();
            if (screens == null)
            {
                Debug.LogWarning("[Setup] No GameScreensUI in the scene; HUD and game over screen not added.");
                return;
            }

            Transform canvas = screens.transform;

            // Refresh the controls line on the title screen so it mentions attacking.
            Transform controls = FindDeep(canvas, "Controls");
            if (controls != null && controls.TryGetComponent(out Text controlsText))
            {
                controlsText.text = TownLevelBuilder.ControlsText;
                EditorUtility.SetDirty(controlsText);
            }

            DestroyChild(canvas, HudName);
            DestroyChild(canvas, GameOverName);

            // HUD: health bar top-left, enemy counter top-right. Drawn first so menus cover it.
            var hud = new GameObject(HudName, typeof(RectTransform));
            hud.transform.SetParent(canvas, false);
            hud.transform.SetAsFirstSibling();
            Stretch((RectTransform)hud.transform);

            // Star badge health bar (top-left) and wave / enemy counter (top-right), as in the reference art.
            ThemeBuilder.HudParts bars = ThemeBuilder.CreateHealthBar(hud.transform);

            Text enemies = ThemeBuilder.CreateText(hud.transform, "Enemies Left", string.Empty, 8, Vector2.zero, new Vector2(200f, 28f));
            var enemiesRect = (RectTransform)enemies.transform;
            enemiesRect.anchorMin = enemiesRect.anchorMax = new Vector2(1f, 1f);
            enemiesRect.pivot = new Vector2(1f, 1f);
            enemiesRect.anchoredPosition = new Vector2(-10f, -10f);
            enemies.alignment = TextAnchor.UpperRight;

            Text banner = ThemeBuilder.CreateText(hud.transform, "Wave Banner", string.Empty, 16, new Vector2(0f, 45f), new Vector2(420f, 24f));
            banner.color = new Color(banner.color.r, banner.color.g, banner.color.b, 0f);

            CombatHUD hudComponent = hud.AddComponent<CombatHUD>();
            var hudSo = new SerializedObject(hudComponent);
            hudSo.FindProperty("healthFill").objectReferenceValue = bars.HealthFill;
            hudSo.FindProperty("damageTrail").objectReferenceValue = bars.DamageTrail;
            hudSo.FindProperty("waveFill").objectReferenceValue = bars.WaveFill;
            hudSo.FindProperty("killsLabel").objectReferenceValue = bars.Kills;
            hudSo.FindProperty("enemiesLabel").objectReferenceValue = enemies;
            hudSo.FindProperty("bannerLabel").objectReferenceValue = banner;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
            hud.SetActive(false);

            // Game over / victory
            GameObject gameOver = TownLevelBuilder.CreatePanel(canvas, GameOverName, new Color(0.02f, 0.01f, 0.03f, 0.7f));
            Text title = ThemeBuilder.CreateText(gameOver.transform, "Title", string.Empty, 16, new Vector2(0f, 15f), new Vector2(400f, 24f));
            ThemeBuilder.CreateText(gameOver.transform, "Hint", "TEKRAR OYNA: ENTER", 8, new Vector2(0f, -18f), new Vector2(300f, 12f));
            gameOver.SetActive(false);

            var screensSo = new SerializedObject(screens);
            screensSo.FindProperty("hud").objectReferenceValue = hud;
            screensSo.FindProperty("gameOverScreen").objectReferenceValue = gameOver;
            screensSo.FindProperty("gameOverTitle").objectReferenceValue = title;
            screensSo.ApplyModifiedPropertiesWithoutUndo();

            ThemeBuilder.ApplyMenus(screens);
            // After ApplyMenus, which restyles every text on the canvas.
            StoryIntroBuilder.Apply(screens);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void DestroyChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null)
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Installs combat into the existing town scene automatically whenever these scripts load
    /// (or play mode ends) and the Warrior prefab has no combat yet. Says what it did in the Console.
    /// </summary>
    [InitializeOnLoad]
    internal static class CombatAutoSetup
    {
        private static bool _declinedThisSession;

        static CombatAutoSetup()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.delayCall += TryInstall;
                }
            };

            EditorApplication.delayCall += TryInstall;
        }

        private static void TryInstall()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryInstall;
                return;
            }

            if (_declinedThisSession || EditorApplication.isPlayingOrWillChangePlaymode
                || !File.Exists(TownLevelBuilder.ScenePath))
            {
                return;
            }

            if (!CombatSetupBuilder.IsCombatInstalled())
            {
                Debug.Log("[Setup] Installing combat into the Town scene...");
                if (!CombatSetupBuilder.AddCombatMenuInternal())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] Combat was NOT installed (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Add Combat To Town Scene.");
                    return;
                }
            }

            // A prefab of its own; no scene is touched.
            if (!LevelMapBuilder.IsUpToDate())
            {
                LevelMapBuilder.Build();
            }

            if (!StoryIntroBuilder.IsUpToDate())
            {
                Debug.Log("[Setup] Adding the story page to the Town scene...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] The story page was NOT added (scene save was cancelled).");
                    return;
                }

                StoryIntroBuilder.Build();
            }

            if (!ThemeBuilder.IsControlsHelpUpToDate())
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] The controls list was NOT updated (scene save was cancelled).");
                    return;
                }

                ThemeBuilder.UpdateControlsHelp();
            }

            if (!Level2Builder.IsUpToDate())
            {
                Debug.Log("[Setup] Building Level 2 (rail depot)...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] Level 2 was NOT built (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Build Level 2 (Rail Depot).");
                    return;
                }

                Level2Builder.Build();
            }

            if (!Level3Builder.IsUpToDate())
            {
                Debug.Log("[Setup] Building Level 3 (factory yard)...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] Level 3 was NOT built (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Build Level 3 (Factory).");
                    return;
                }

                Level3Builder.Build();
            }

            if (!Level3InteriorBuilder.IsUpToDate())
            {
                Debug.Log("[Setup] Building the Level 3 factory hall...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] The factory hall was NOT built (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Build Level 3 Interior (Factory Hall).");
                    return;
                }

                Level3InteriorBuilder.Build();
            }

            if (!Level4Builder.IsUpToDate())
            {
                Debug.Log("[Setup] Building Level 4 (the bunker)...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] Level 4 was NOT built (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Build Level 4 (Bunker).");
                    return;
                }

                Level4Builder.Build();
            }

            if (!Level4InteriorBuilder.IsUpToDate())
            {
                Debug.Log("[Setup] Building the Level 4 bunker hall...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] The bunker hall was NOT built (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Build Level 4 Interior (Bunker Hall).");
                    return;
                }

                Level4InteriorBuilder.Build();
            }

            if (!Level4UpperBuilder.IsUpToDate())
            {
                Debug.Log("[Setup] Building the Level 4 upper floor...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] The upper floor was NOT built (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Build Level 4 Upper Floor.");
                    return;
                }

                Level4UpperBuilder.Build();
            }

            if (!Level5Builder.IsUpToDate())
            {
                Debug.Log("[Setup] Building Level 5 (the fortress)...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] Level 5 was NOT built (scene save was cancelled). " +
                                     "Run it from the menu: Dark Fantasy > Build Level 5 (Fortress).");
                    return;
                }

                Level5Builder.Build();
            }

            if (!Level5InsideBuilder.IsUpToDate())
            {
                Debug.Log("[Setup] Building Level 5's castle hall...");
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    _declinedThisSession = true;
                    Debug.LogWarning("[Setup] The castle hall was NOT built (scene save was cancelled).");
                    return;
                }

                Level5InsideBuilder.Build();
            }
        }
    }
}
