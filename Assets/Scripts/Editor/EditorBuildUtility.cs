using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Core;
using DarkFantasy.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Shared helpers for the one-click setup menus: layers, sprite import and slicing,
    /// animation clips, the locomotion animator controller and the player prefab.
    /// </summary>
    public static class EditorBuildUtility
    {
        // ---------------------------------------------------------------- layers

        public static void EnsureLayer(string layerName, int preferredIndex)
        {
            if (LayerMask.NameToLayer(layerName) >= 0)
            {
                return;
            }

            var tagManager = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("ProjectSettings/TagManager.asset"));
            SerializedProperty layers = tagManager.FindProperty("layers");

            int index = IsFreeUserLayer(layers, preferredIndex) ? preferredIndex : -1;
            for (int i = 3; index < 0 && i < layers.arraySize; i++)
            {
                if (IsFreeUserLayer(layers, i))
                {
                    index = i;
                }
            }

            if (index < 0)
            {
                Debug.LogError($"[Setup] No free layer slot for '{layerName}'.");
                return;
            }

            layers.GetArrayElementAtIndex(index).stringValue = layerName;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[Setup] Added layer '{layerName}' at index {index}.");
        }

        private static bool IsFreeUserLayer(SerializedProperty layers, int index)
        {
            // 4 (Water) and 5 (UI) are built in even though they sit in the user range.
            return index >= 3 && index != 4 && index != 5 && index < layers.arraySize
                   && string.IsNullOrEmpty(layers.GetArrayElementAtIndex(index).stringValue);
        }

        public static void EnsureGameLayers()
        {
            EnsureLayer(GameLayers.GroundName, 6);
            EnsureLayer(GameLayers.PlayerName, 7);
            EnsureLayer(GameLayers.EnemyName, 8);
            EnsureLayer(Environment.Townsfolk.LayerName, 9);
        }

        // --------------------------------------------------------------- sprites

        /// <summary>Imports a texture as one pixel-art sprite.</summary>
        public static void ImportSingleSprite(string path, float pixelsPerUnit, Vector2 pivot,
            SpriteMeshType meshType = SpriteMeshType.Tight)
        {
            TextureImporter importer = PrepareImporter(path, pixelsPerUnit, SpriteImportMode.Single);
            if (importer == null)
            {
                return;
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteMeshType = meshType;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Imports a texture as several sprites. Rects use Unity's convention (origin bottom-left).
        /// Sprite IDs are kept for names that already exist, so references survive a rebuild.
        /// </summary>
        public static void ImportSlicedSprites(string path, float pixelsPerUnit, IList<SpriteSlice> slices)
        {
            TextureImporter importer = PrepareImporter(path, pixelsPerUnit, SpriteImportMode.Multiple);
            if (importer == null)
            {
                return;
            }

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            Dictionary<string, GUID> existingIds = provider.GetSpriteRects()
                .GroupBy(r => r.name)
                .ToDictionary(g => g.Key, g => g.First().spriteID);

            SpriteRect[] rects = slices.Select(slice => new SpriteRect
            {
                name = slice.Name,
                rect = slice.Rect,
                pivot = slice.Pivot,
                alignment = SpriteAlignment.Custom,
                spriteID = existingIds.TryGetValue(slice.Name, out GUID id) ? id : GUID.Generate()
            }).ToArray();

            provider.SetSpriteRects(rects);

            var nameIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            nameIds?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

            provider.Apply();
            importer.SaveAndReimport();
        }

        /// <summary>Slices a horizontal strip of equally sized frames.</summary>
        public static void ImportSpriteStrip(string path, string namePrefix, int frameWidth, int frameHeight,
            float pixelsPerUnit, Vector2 pivot)
        {
            Vector2Int size = GetTextureSize(path);
            int count = size.x / frameWidth;
            var slices = new List<SpriteSlice>(count);
            for (int i = 0; i < count; i++)
            {
                slices.Add(new SpriteSlice($"{namePrefix}_{i}", new Rect(i * frameWidth, size.y - frameHeight, frameWidth, frameHeight), pivot));
            }

            ImportSlicedSprites(path, pixelsPerUnit, slices);
        }

        private static TextureImporter PrepareImporter(string path, float pixelsPerUnit, SpriteImportMode mode)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogWarning($"[Setup] Missing texture {path}.");
                return null;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            return importer;
        }

        public static Vector2Int GetTextureSize(string path)
        {
            // Read the PNG header so the size is right regardless of current import settings.
            using (var stream = File.OpenRead(path))
            {
                var header = new byte[24];
                stream.Read(header, 0, header.Length);
                int width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                int height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                return new Vector2Int(width, height);
            }
        }

        public static Sprite LoadSprite(string path)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>All sprites in a sliced texture, ordered by the number at the end of their name.</summary>
        public static Sprite[] LoadSlicedSprites(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => TrailingNumber(s.name))
                .ToArray();
        }

        public static Dictionary<string, Sprite> LoadSpritesByName(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .GroupBy(s => s.name)
                .ToDictionary(g => g.Key, g => g.First());
        }

        /// <summary>Files in a folder ordered naturally (walk-2 before walk-10).</summary>
        public static string[] NaturalSortedFiles(string folder, string pattern)
        {
            return Directory.GetFiles(folder, pattern)
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => TrailingNumber(Path.GetFileNameWithoutExtension(p)))
                .ToArray();
        }

        private static int TrailingNumber(string name)
        {
            int end = name.Length;
            int start = end;
            while (start > 0 && char.IsDigit(name[start - 1]))
            {
                start--;
            }

            return start < end && int.TryParse(name.Substring(start), out int value) ? value : 0;
        }

        public static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetFolder));
        }

        // ------------------------------------------------------------- animation

        public static AnimationClip BuildClip(string path, Sprite[] frames, float fps, bool loop)
        {
            var clip = new AnimationClip { frameRate = Mathf.Max(fps, 1f) };

            if (frames == null || frames.Length == 0)
            {
                Debug.LogWarning($"[Setup] No frames for clip '{path}'.");
            }
            else
            {
                // An extra key repeating the last frame holds it for its full duration.
                var keys = new ObjectReferenceKeyframe[frames.Length + 1];
                for (int i = 0; i < frames.Length; i++)
                {
                    keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
                }

                keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[frames.Length - 1] };

                EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
                AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));

            // Update an existing clip in place: deleting and recreating it would give it a new
            // GUID and break every controller, prefab and open scene still pointing at the old one.
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }

            clip.name = existing.name;
            EditorUtility.CopySerialized(clip, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(clip);
            return existing;
        }

        /// <summary>Animator with Idle / Walk / Jump / Fall driven by the "State" int, as PlayerAnimator expects.</summary>
        public static AnimatorController BuildLocomotionController(string path, Motion idle, Motion walk, Motion jump, Motion fall,
            params ActionClip[] actions)
        {
            AnimatorController controller = LoadOrResetController(path);

            controller.AddParameter("State", AnimatorControllerParameterType.Int);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "WalkSpeedMultiplier",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            });
            controller.AddParameter(AnimatorParams.ActionName, AnimatorControllerParameterType.Bool);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AddState(machine, "Idle", idle, PlayerMovementState.Idle, new Vector3(300f, 0f), true);
            AnimatorState walkState = AddState(machine, "Walk", walk, PlayerMovementState.Walk, new Vector3(300f, 80f), false);
            walkState.speedParameterActive = true;
            walkState.speedParameter = "WalkSpeedMultiplier";
            AddState(machine, "Jump", jump, PlayerMovementState.Jump, new Vector3(300f, 160f), false);
            AddState(machine, "Fall", fall, PlayerMovementState.Fall, new Vector3(300f, 240f), false);

            // One-shot actions (attacks, hurt, death) fire from Any State on a trigger. While the
            // "Action" bool is true the locomotion transitions above are blocked, so the clip plays out.
            for (int i = 0; i < actions.Length; i++)
            {
                ActionClip action = actions[i];
                controller.AddParameter(action.Trigger, AnimatorControllerParameterType.Trigger);
                AnimatorState state = machine.AddState(action.StateName, new Vector3(600f, i * 80f));
                state.motion = action.Motion;
                state.writeDefaultValues = false;

                AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
                transition.AddCondition(AnimatorConditionMode.If, 0f, action.Trigger);
                transition.hasExitTime = false;
                transition.duration = 0f;
                transition.canTransitionToSelf = true;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        /// <summary>
        /// Returns the controller at <paramref name="path"/> emptied of parameters, states and
        /// transitions, or a new one. Reusing the asset keeps its GUID, so the Animators that
        /// reference it (prefabs, scene objects, the running editor) never lose their controller.
        /// </summary>
        private static AnimatorController LoadOrResetController(string path)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
                return AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            foreach (AnimatorControllerParameter parameter in controller.parameters)
            {
                controller.RemoveParameter(parameter);
            }

            while (controller.layers.Length > 1)
            {
                controller.RemoveLayer(controller.layers.Length - 1);
            }

            if (controller.layers.Length == 0)
            {
                controller.AddLayer("Base Layer");
            }

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                machine.RemoveAnyStateTransition(transition);
            }

            foreach (ChildAnimatorState child in machine.states)
            {
                machine.RemoveState(child.state);
            }

            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
            {
                machine.RemoveStateMachine(child.stateMachine);
            }

            return controller;
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string stateName, Motion motion,
            PlayerMovementState value, Vector3 position, bool isDefault)
        {
            AnimatorState state = machine.AddState(stateName, position);
            state.motion = motion;
            state.writeDefaultValues = false;

            if (isDefault)
            {
                machine.defaultState = state;
            }

            AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
            transition.AddCondition(AnimatorConditionMode.Equals, (int)value, AnimatorParams.StateName);
            transition.AddCondition(AnimatorConditionMode.IfNot, 0f, AnimatorParams.ActionName);
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.canTransitionToSelf = false;
            return state;
        }

        // ---------------------------------------------------------------- prefab

        public class PlayerPrefabSpec
        {
            public string PrefabPath;
            public Sprite DefaultSprite;
            public RuntimeAnimatorController Animator;
            public PhysicsMaterial2D Material;
            public Vector2 ColliderSize = new Vector2(0.55f, 1.74f);
            public float GravityScale = 3f;
            public float MoveSpeed = 6f;
            public float JumpForce = 12f;
            public int SortingOrder = 10;
        }

        public static PhysicsMaterial2D LoadOrCreateNoFrictionMaterial(string path)
        {
            PhysicsMaterial2D material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (material == null)
            {
                material = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
                EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        /// <summary>
        /// Player root (Rigidbody2D + capsule + input + controller) with a GroundSensor child at the
        /// feet and a Visual child holding SpriteRenderer, Animator and PlayerAnimator. The sprite's
        /// pivot must be at the feet.
        /// </summary>
        public static GameObject BuildPlayerPrefab(PlayerPrefabSpec spec)
        {
            float feetOffset = -spec.ColliderSize.y * 0.5f;
            var root = new GameObject(Path.GetFileNameWithoutExtension(spec.PrefabPath));
            try
            {
                int playerLayer = LayerMask.NameToLayer(GameLayers.PlayerName);
                if (playerLayer >= 0)
                {
                    root.layer = playerLayer;
                }

                var body = root.AddComponent<Rigidbody2D>();
                body.gravityScale = spec.GravityScale;
                body.freezeRotation = true;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var capsule = root.AddComponent<CapsuleCollider2D>();
                capsule.direction = CapsuleDirection2D.Vertical;
                capsule.size = spec.ColliderSize;
                capsule.offset = Vector2.zero;
                capsule.sharedMaterial = spec.Material;

                root.AddComponent<KeyboardPlayerInput>();
                var controller = root.AddComponent<PlayerController>();
                // PlayerController.Reset() puts in its own default size; the spec's size wins.
                capsule.size = spec.ColliderSize;
                capsule.offset = Vector2.zero;

                var sensorObject = new GameObject("GroundSensor");
                sensorObject.transform.SetParent(root.transform, false);
                sensorObject.layer = root.layer;
                var sensor = sensorObject.AddComponent<GroundSensor>();
                var sensorSo = new SerializedObject(sensor);
                sensorSo.FindProperty("offset").vector2Value = new Vector2(0f, feetOffset - 0.03f);
                sensorSo.FindProperty("size").vector2Value = new Vector2(spec.ColliderSize.x - 0.1f, 0.1f);
                sensorSo.FindProperty("groundLayers").intValue = GameLayers.Ground.value;
                sensorSo.ApplyModifiedPropertiesWithoutUndo();

                var visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = new Vector3(0f, feetOffset, 0f);
                visual.layer = root.layer;
                var spriteRenderer = visual.AddComponent<SpriteRenderer>();
                spriteRenderer.sprite = spec.DefaultSprite;
                spriteRenderer.sortingOrder = spec.SortingOrder;
                var animator = visual.AddComponent<Animator>();
                animator.runtimeAnimatorController = spec.Animator;
                var playerAnimator = visual.AddComponent<PlayerAnimator>();

                var controllerSo = new SerializedObject(controller);
                controllerSo.FindProperty("groundSensor").objectReferenceValue = sensor;
                controllerSo.FindProperty("visualRoot").objectReferenceValue = visual.transform;
                controllerSo.FindProperty("moveSpeed").floatValue = spec.MoveSpeed;
                controllerSo.FindProperty("jumpForce").floatValue = spec.JumpForce;
                controllerSo.ApplyModifiedPropertiesWithoutUndo();

                var animatorSo = new SerializedObject(playerAnimator);
                animatorSo.FindProperty("controller").objectReferenceValue = controller;
                animatorSo.ApplyModifiedPropertiesWithoutUndo();

                EnsureFolder(Path.GetDirectoryName(spec.PrefabPath)?.Replace('\\', '/'));
                return PrefabUtility.SaveAsPrefabAsset(root, spec.PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }

    public readonly struct ActionClip
    {
        public readonly string StateName;
        public readonly Motion Motion;
        public readonly string Trigger;

        public ActionClip(string stateName, Motion motion, string trigger)
        {
            StateName = stateName;
            Motion = motion;
            Trigger = trigger;
        }
    }

    public readonly struct SpriteSlice
    {
        public readonly string Name;
        public readonly Rect Rect;
        public readonly Vector2 Pivot;

        public SpriteSlice(string name, Rect rect, Vector2 pivot)
        {
            Name = name;
            Rect = rect;
            Pivot = pivot;
        }
    }
}
