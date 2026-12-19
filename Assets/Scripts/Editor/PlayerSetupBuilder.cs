using System.IO;
using System.Linq;
using DarkFantasy.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the self-drawn placeholder player (the kalpak-wearing warrior) and a grey test
    /// level. Kept as a fallback and for quick physics testing; the real game scene is
    /// built by <see cref="TownLevelBuilder"/>.
    /// </summary>
    public static class PlayerSetupBuilder
    {
        private const string MenuRoot = "Dark Fantasy/Placeholder/";

        private const string ArtFolder = "Assets/Art/Placeholder";
        private const string PlayerArtFolder = ArtFolder + "/Player";
        private const string AnimationFolder = PlayerArtFolder + "/Animations";
        private const string GroundTilePath = ArtFolder + "/ground_tile.png";
        private const string ControllerPath = AnimationFolder + "/Player.controller";
        private const string PhysicsMaterialPath = ArtFolder + "/PlayerNoFriction.physicsMaterial2D";
        private const string PrefabPath = "Assets/Prefabs/PlayerPlaceholder.prefab";

        private const int PixelsPerUnit = 32;
        private static readonly Vector2 ColliderSize = new Vector2(0.55f, 1.74f);

        [MenuItem(MenuRoot + "Build Placeholder Player", priority = 100)]
        public static void BuildAll()
        {
            EditorBuildUtility.EnsureGameLayers();

            foreach (string path in FramePaths())
            {
                EditorBuildUtility.ImportSingleSprite(path, PixelsPerUnit, new Vector2(0.5f, 0f));
            }

            EditorBuildUtility.ImportSingleSprite(GroundTilePath, PixelsPerUnit, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect);

            AnimatorController controller = EditorBuildUtility.BuildLocomotionController(ControllerPath,
                EditorBuildUtility.BuildClip(AnimationFolder + "/Player_Idle.anim", Frames("idle"), 2f, true),
                EditorBuildUtility.BuildClip(AnimationFolder + "/Player_Walk.anim", Frames("walk"), 8f, true),
                EditorBuildUtility.BuildClip(AnimationFolder + "/Player_Jump.anim", Frames("jump"), 1f, false),
                EditorBuildUtility.BuildClip(AnimationFolder + "/Player_Fall.anim", Frames("fall"), 1f, false));

            Sprite[] idle = Frames("idle");
            GameObject prefab = EditorBuildUtility.BuildPlayerPrefab(new EditorBuildUtility.PlayerPrefabSpec
            {
                PrefabPath = PrefabPath,
                DefaultSprite = idle.Length > 0 ? idle[0] : null,
                Animator = controller,
                Material = EditorBuildUtility.LoadOrCreateNoFrictionMaterial(PhysicsMaterialPath),
                ColliderSize = ColliderSize
            });

            AssetDatabase.SaveAssets();
            Selection.activeObject = prefab;
            Debug.Log($"[Setup] Placeholder player built at {PrefabPath}.");
        }

        [MenuItem(MenuRoot + "Add Placeholder Player And Test Ground To Open Scene", priority = 101)]
        public static void AddToScene()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                BuildAll();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }

            if (Object.FindFirstObjectByType<PlayerController>() == null)
            {
                var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                player.transform.position = new Vector3(-5f, -2f, 0f);
                Undo.RegisterCreatedObjectUndo(player, "Add Player");
            }

            if (GameObject.Find("TestLevel") == null)
            {
                BuildTestLevel();
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        private static string[] FramePaths()
        {
            return Directory.GetFiles(PlayerArtFolder, "player_*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();
        }

        private static Sprite[] Frames(string prefix)
        {
            return FramePaths()
                .Where(p => Path.GetFileNameWithoutExtension(p).StartsWith("player_" + prefix + "_"))
                .Select(EditorBuildUtility.LoadSprite)
                .Where(s => s != null)
                .ToArray();
        }

        private static void BuildTestLevel()
        {
            Sprite groundSprite = EditorBuildUtility.LoadSprite(GroundTilePath);
            int groundLayer = LayerMask.NameToLayer(Core.GameLayers.GroundName);

            var level = new GameObject("TestLevel");
            Undo.RegisterCreatedObjectUndo(level, "Add Test Level");

            CreateBlock(level.transform, "Floor", new Vector2(0f, -4.25f), new Vector2(18f, 1.5f), groundSprite, groundLayer);
            CreateBlock(level.transform, "Platform_Low", new Vector2(0f, -2f), new Vector2(3f, 0.5f), groundSprite, groundLayer);
            CreateBlock(level.transform, "Platform_High", new Vector2(4f, 0f), new Vector2(3f, 0.5f), groundSprite, groundLayer);
            CreateBlock(level.transform, "Wall_Left", new Vector2(-9.25f, 0f), new Vector2(0.5f, 10f), groundSprite, groundLayer);
            CreateBlock(level.transform, "Wall_Right", new Vector2(9.25f, 0f), new Vector2(0.5f, 10f), groundSprite, groundLayer);
        }

        private static void CreateBlock(Transform parent, string blockName, Vector2 position, Vector2 size, Sprite sprite, int layer)
        {
            var block = new GameObject(blockName);
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            if (layer >= 0)
            {
                block.layer = layer;
            }

            var spriteRenderer = block.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.drawMode = SpriteDrawMode.Tiled;
            spriteRenderer.size = size;

            var box = block.AddComponent<BoxCollider2D>();
            box.size = size;
        }
    }
}
