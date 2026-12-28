using DarkFantasy.Combat;
using DarkFantasy.Player;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Turns the player into the owner-supplied hero picture. The picture has a single
    /// pose, so <see cref="HeroRig"/> animates it in code. The warrior's sword and slash effects
    /// are cut from the Fantasy Warrior sheets and kept; the shield is left as it is.
    /// </summary>
    internal static class HeroBuilder
    {
        private const string Folder = "Assets/Art/Hero";
        private const string HeroPath = Folder + "/Hero.png";
        private const string SwordPath = Folder + "/Sword.png";
        // The owner's sheet: 8 walk and 8 roll frames, cut and scaled to the hero picture's size.
        private const string WalkPath = Folder + "/HeroWalk.png";
        private const string RollPath = Folder + "/HeroRoll.png";
        // Owner's shield sheet: 16 frames of pulling the shield off the back, holding it and putting
        // it back. The drawn shield was erased; the game's own shield is placed where it was.
        private const string ShieldPosePath = Folder + "/HeroShield.png";
        // Per frame: bottom-centre of the shield (units from the feet), angle, 1 = in front of the body.
        private static readonly Vector4[] ShieldPoses =
        {
            new Vector4(-0.201f, 0.579f, 0.0f, 0f), new Vector4(-0.213f, 0.652f, 3.0f, 0f), new Vector4(-0.629f, 1.049f, -11.4f, 0f),
            new Vector4(-0.116f, 0.614f, 20.5f, 1f), new Vector4(0.129f, 0.416f, 29.2f, 1f), new Vector4(0.576f, 0.222f, 0.0f, 1f),
            new Vector4(0.568f, 0.231f, 1.9f, 1f), new Vector4(0.547f, 0.305f, 1.9f, 1f), new Vector4(0.602f, 0.310f, 0.0f, 1f),
            new Vector4(0.573f, 0.299f, 0.0f, 1f), new Vector4(-0.763f, 1.343f, -20.3f, 0f), new Vector4(-0.179f, 0.678f, 5.0f, 0f),
            new Vector4(-0.616f, 0.560f, -5.6f, 1f), new Vector4(-0.217f, 0.573f, 0.0f, 0f), new Vector4(-0.216f, 0.574f, 0.0f, 0f),
            new Vector4(-0.216f, 0.574f, 0.0f, 0f)
        };
        // The shield is 1.88 units long in every frame (its art is 2.045 units at scale 1).
        private const float PoseShieldScale = 0.9187f;
        private static readonly int[] DrawSequence = { 1, 2, 3, 4, 5, 6 };
        // Owner's 8 frames of walking behind the raised shield. The drawn shield was erased; the
        // game's own shield goes where it was (per frame: bottom-centre x, y from the feet, angle, front).
        private const string ShieldWalkPath = Folder + "/HeroShieldWalk.png";
        private static readonly Vector4[] ShieldWalkPoses =
        {
            new Vector4(0.602f, 0.288f, 2.0f, 1f), new Vector4(0.602f, 0.207f, 2.0f, 1f), new Vector4(0.602f, 0.331f, 2.0f, 1f), new Vector4(0.602f, 0.312f, 2.0f, 1f),
            new Vector4(0.602f, 0.294f, 2.0f, 1f), new Vector4(0.602f, 0.211f, 2.0f, 1f), new Vector4(0.602f, 0.331f, 2.0f, 1f), new Vector4(0.602f, 0.287f, 2.0f, 1f)
        };
        // Owner's jump sheets (8 frames each, in JumpPhase order: crouch, take-off, rise, top, fall,
        // land, squat, stand), in taller cells so the raised fists fit. The plain one is scaled to the
        // idle picture's height (its dust under the take-off was left out); in the shield one the drawn
        // shield was erased and the game's own shield goes where it was.
        private const string JumpPath = Folder + "/HeroJump.png";
        private const string ShieldJumpPath = Folder + "/HeroShieldJump.png";
        private const int JumpFrameWidth = 480, JumpFrameHeight = 600;
        // Per frame: sword fist x, y (units from the feet) and sword rotation.
        private static readonly Vector3[] JumpSwordPoses =
        {
            new Vector3(0.580f, 0.945f, -15f), new Vector3(0.746f, 2.602f, 60f), new Vector3(0.718f, 2.740f, 75f), new Vector3(0.691f, 1.110f, -20f),
            new Vector3(0.762f, 1.453f, -15f), new Vector3(0.652f, 1.204f, -18f), new Vector3(0.541f, 0.724f, -8f), new Vector3(0.663f, 1.177f, -12f)
        };
        // Per frame: the carried shield's bottom-centre x, y (units from the feet) and angle, following the back.
        private static readonly Vector3[] JumpShieldPoses =
        {
            new Vector3(-0.225f, 0.580f, -8f), new Vector3(-0.085f, 0.731f, 4f), new Vector3(-0.080f, 0.969f, 4f), new Vector3(-0.289f, 0.528f, -5f),
            new Vector3(-0.230f, 0.891f, -3f), new Vector3(-0.214f, 0.836f, -3f), new Vector3(-0.480f, 0.274f, -12f), new Vector3(-0.102f, 0.872f, 0f)
        };
        // Per frame of the shield jump: shield bottom-centre x, y (units from the feet), angle, front.
        private static readonly Vector4[] ShieldJumpPoses =
        {
            new Vector4(0.602f, 0.079f, 2.0f, 1f), new Vector4(0.602f, 0.308f, 2.0f, 1f), new Vector4(0.602f, 0.383f, 2.0f, 1f), new Vector4(0.602f, 0.276f, 2.0f, 1f),
            new Vector4(0.602f, 0.306f, 2.0f, 1f), new Vector4(0.602f, 0.212f, 2.0f, 1f), new Vector4(0.602f, -0.008f, 2.0f, 1f), new Vector4(0.602f, 0.275f, 2.0f, 1f)
        };
        private const int HoldFrame = 7;
        private static readonly int[] PutAwaySequence = { 10, 11, 13, 15 };
        // Boots put back from the owner's sheet (they had been cut off, so the feet looked sunk into the
        // ground) and the frames scaled to the idle picture's height; poses moved to match.
        // Owner's sword sheet: 16 frames of two swings (top row: from over the shoulder down to the
        // front; bottom row: over the head, down, back to guard). The drawn sword, its trails and the
        // drawn shield were erased; the game's own sword and shield are placed where they were.
        private const string AttackPath = Folder + "/HeroAttack.png";
        // The warrior's slash effects, fitted to the hero's swings (owner's wish): per combo hit
        // x, y (units from the feet), angle, scale, so each arc runs along the game sword's tip.
        private static readonly Vector4[] EffectPlacements =
        {
            new Vector4(0.027f, 0.149f, 17.000f, 0.860f),
            new Vector4(1.517f, 1.353f, 78.600f, 0.416f),
            new Vector4(-0.706f, 1.297f, -68.500f, 0.432f)
        };
        // Per frame: sword grip x, y (units from the feet), sword rotation, 1 = sword in front of the body.
        private static readonly Vector4[] AttackSwordPoses =
        {
            new Vector4(-0.595f, 1.936f, 60.600f, 0.0f), new Vector4(-0.564f, 2.011f, 49.600f, 0.0f), new Vector4(0.581f, 1.671f, 131.700f, 1.0f),
            new Vector4(0.602f, 1.770f, 49.700f, 1.0f), new Vector4(0.241f, 1.080f, -0.400f, 1.0f), new Vector4(0.156f, 0.972f, 4.500f, 1.0f),
            new Vector4(-0.353f, 1.138f, 56.600f, 1.0f), new Vector4(-0.298f, 1.085f, 56.600f, 1.0f), new Vector4(0.428f, 2.195f, 168.900f, 1.0f),
            new Vector4(0.484f, 2.308f, 168.100f, 1.0f), new Vector4(0.525f, 1.556f, 133.800f, 1.0f), new Vector4(0.003f, 0.796f, -10.300f, 1.0f),
            new Vector4(-0.085f, 0.679f, -4.300f, 1.0f), new Vector4(-0.572f, 0.818f, -5.500f, 1.0f), new Vector4(-0.300f, 1.062f, 62.500f, 1.0f),
            new Vector4(-0.286f, 1.042f, 57.600f, 1.0f)
        };
        // Per frame: the carried shield's bottom-centre x, y (units from the feet) and angle, following the back.
        private static readonly Vector3[] AttackShieldPoses =
        {
            new Vector3(-0.237f, 0.818f, -5.600f), new Vector3(-0.153f, 0.818f, -5.600f), new Vector3(-0.243f, 0.759f, -10.000f),
            new Vector3(-0.265f, 0.765f, -11.600f), new Vector3(-0.290f, 0.753f, -12.600f), new Vector3(-0.245f, 0.763f, -12.600f),
            new Vector3(-0.225f, 0.788f, -7.100f), new Vector3(-0.176f, 0.780f, -7.200f), new Vector3(-0.160f, 0.724f, -3.800f),
            new Vector3(-0.087f, 0.704f, -3.500f), new Vector3(-0.385f, 0.719f, -14.000f), new Vector3(-0.254f, 0.683f, -13.100f),
            new Vector3(-0.328f, 0.544f, -15.800f), new Vector3(-0.358f, 0.566f, -13.900f), new Vector3(-0.172f, 0.711f, -7.100f),
            new Vector3(-0.163f, 0.736f, -7.200f)
        };
        // Combo hits: frames before, during and after each hit window.
        private static readonly int[][] AttackWindUp = { new[] { 0, 1, 2 }, new[] { 9, 10 }, new[] { 8, 9, 10 } };
        private static readonly int[][] AttackStrike = { new[] { 3, 4 }, new[] { 11, 12 }, new[] { 11, 12 } };
        private static readonly int[][] AttackRecover = { new[] { 5, 6, 7 }, new[] { 13, 14, 15 }, new[] { 13, 15 } };
        private const int FrameWidth = 440, FrameHeight = 560;
        private static readonly Vector2 FramePivot = new Vector2(0.5f, 4f / FrameHeight);
        // Sword fist in each walk frame, px from the feet (measured on the frames).
        private static readonly Vector2[] WalkFistPixels =
        {
            new Vector2(115.3f, 206.9f), new Vector2(68.5f, 171.2f), new Vector2(92.7f, 183.2f), new Vector2(111.7f, 205.3f),
            new Vector2(113.1f, 200.3f), new Vector2(71.2f, 199f), new Vector2(90.7f, 182.4f), new Vector2(113.1f, 206.4f)
        };
        private static readonly string[] EffectPaths = { Folder + "/FX_Attack1.png", Folder + "/FX_Attack2.png", Folder + "/FX_Attack3.png" };

        // Hero.png: 292x520 px (516 px feet to hair); pivot between the feet. 181 px per unit makes
        // him 2.85 units tall, the same as the soldiers (owner's request).
        private const float HeroPixelsPerUnit = 181f;
        // The owner wanted him a touch smaller. This scales the whole picture from the feet, with
        // everything he carries; all other numbers here stay in full-size units.
        private const float HeroSize = 0.92f;
        // The rifle the man in the factory gives (owner's art): slung on the back behind the shield,
        // shown once owned. 320 px long, drawn about 1.7 units.
        private const string RiflePath = "Assets/Art/Weapons/Rifle.png";
        private const float RiflePixelsPerUnit = 188f;
        // Sword and shield sized to the hero: the sword a little shorter than on the warrior, the
        // shield up to his chin. Positions are from the feet, in units, for the right-facing hero.
        private const float SwordScale = 0.85f;
        private static readonly Vector2 ShieldRaised = new Vector2(0.62f, 0.05f);
        private static readonly Vector2 ShieldCarried = new Vector2(-0.35f, 0.5f);
        private static readonly Vector2 HeroPivot = new Vector2(0.4722f, 0.0038f);
        // Front fist, from the feet, in units (measured on the picture).
        private static readonly Vector2 FrontFist = new Vector2(130.6f / HeroPixelsPerUnit, 207f / HeroPixelsPerUnit);
        // Sword.png: 31x15 px of warrior pixel art; pivot on the grip.
        private static readonly Vector2 SwordPivot = new Vector2(3.5f / 31f, 1f - 3.5f / 15f);
        // Effect strips use the warrior's 162 px frames with the feet 61 px up.
        private static readonly Vector2 EffectPivot = new Vector2(0.5f, 61f / 162f);

        internal static void ApplyHero(GameObject root, Transform visual)
        {
            if (AssetImporter.GetAtPath(HeroPath) == null && !System.IO.File.Exists(HeroPath))
            {
                Debug.LogWarning($"[Hero] Missing {HeroPath}; the warrior stays.");
                return;
            }

            AssetDatabase.ImportAsset(HeroPath, ImportAssetOptions.ForceSynchronousImport);
            EditorBuildUtility.ImportSingleSprite(HeroPath, HeroPixelsPerUnit, HeroPivot, SpriteMeshType.FullRect);
            SetFilter(HeroPath, FilterMode.Bilinear, 1024);
            AssetDatabase.ImportAsset(SwordPath, ImportAssetOptions.ForceSynchronousImport);
            EditorBuildUtility.ImportSingleSprite(SwordPath, 16f, SwordPivot, SpriteMeshType.FullRect);

            Sprite[] walk = ImportFrames(WalkPath, "hero_walk");
            Sprite[] rollFrames = ImportFrames(RollPath, "hero_roll");
            Sprite[] attackFrames = ImportFrames(AttackPath, "hero_attack");

            var effects = new Sprite[EffectPaths.Length][];
            for (int i = 0; i < EffectPaths.Length; i++)
            {
                AssetDatabase.ImportAsset(EffectPaths[i], ImportAssetOptions.ForceSynchronousImport);
                EditorBuildUtility.ImportSpriteStrip(EffectPaths[i], $"hero_fx{i + 1}", 162, 162, 16f, EffectPivot);
                effects[i] = EditorBuildUtility.LoadSlicedSprites(EffectPaths[i]);
            }

            // The picture replaces the animated warrior: no animator on the visual any more.
            // PlayerAnimator requires the Animator, so it goes first; HeroRig does its landing squash.
            PlayerAnimator playerAnimator = visual.GetComponent<PlayerAnimator>();
            if (playerAnimator != null)
            {
                Object.DestroyImmediate(playerAnimator, true);
            }

            Animator animator = visual.GetComponent<Animator>();
            if (animator != null)
            {
                Object.DestroyImmediate(animator, true);
            }

            SpriteRenderer body = visual.GetComponent<SpriteRenderer>();
            body.sprite = EditorBuildUtility.LoadSprite(HeroPath);
            body.sortingOrder = 10;
            visual.localScale = new Vector3(HeroSize, HeroSize, 1f);

            SpriteRenderer sword = Child(visual, "Sword", root.layer);
            sword.sprite = EditorBuildUtility.LoadSprite(SwordPath);
            sword.sortingOrder = 11;
            sword.transform.localPosition = FrontFist;
            sword.transform.localScale = new Vector3(SwordScale, SwordScale, 1f);

            SpriteRenderer effect = Child(visual, "Slash Effect", root.layer);
            effect.sprite = null;
            effect.sortingOrder = 13;
            effect.enabled = false;
            effect.transform.localPosition = Vector3.zero;

            // The raised shield goes in front of the sword.
            if (root.TryGetComponent(out PlayerShield shield))
            {
                var shieldSo = new SerializedObject(shield);
                shieldSo.FindProperty("raisedSortingOrder").intValue = 12;
                // Behind the body and behind a sword held over the shoulder (order 9).
                shieldSo.FindProperty("carriedSortingOrder").intValue = 8;
                shieldSo.FindProperty("raisedPosition").vector2Value = ShieldRaised;
                Sprite[] poses = ImportFrames(ShieldPosePath, "hero_shield");
                if (poses.Length == ShieldPoses.Length)
                {
                    // Carried exactly as in the first frame, so drawing starts without a jump.
                    shieldSo.FindProperty("carriedPosition").vector2Value = new Vector2(ShieldPoses[0].x, ShieldPoses[0].y);
                    shieldSo.FindProperty("carriedAngle").floatValue = 0f;
                    shieldSo.FindProperty("carriedScale").floatValue = PoseShieldScale;
                    SetSprites(shieldSo.FindProperty("poseFrames"), poses);
                    SerializedProperty poseList = shieldSo.FindProperty("shieldPoses");
                    poseList.arraySize = ShieldPoses.Length;
                    for (int i = 0; i < ShieldPoses.Length; i++)
                    {
                        poseList.GetArrayElementAtIndex(i).vector4Value = ShieldPoses[i];
                    }

                    shieldSo.FindProperty("poseShieldScale").floatValue = PoseShieldScale;
                    SetInts(shieldSo.FindProperty("drawSequence"), DrawSequence);
                    shieldSo.FindProperty("holdFrame").intValue = HoldFrame;
                    SetInts(shieldSo.FindProperty("putAwaySequence"), PutAwaySequence);
                    Sprite[] walkPoses = ImportFrames(ShieldWalkPath, "hero_shieldwalk");
                    bool hasWalk = walkPoses.Length == ShieldWalkPoses.Length;
                    SetSprites(shieldSo.FindProperty("walkFrames"), hasWalk ? walkPoses : new Sprite[0]);
                    SerializedProperty walkList = shieldSo.FindProperty("walkShieldPoses");
                    walkList.arraySize = hasWalk ? ShieldWalkPoses.Length : 0;
                    for (int i = 0; hasWalk && i < ShieldWalkPoses.Length; i++)
                    {
                        walkList.GetArrayElementAtIndex(i).vector4Value = ShieldWalkPoses[i];
                    }

                    Sprite[] jumpPoses = ImportFrames(ShieldJumpPath, "hero_shieldjump", JumpFrameWidth, JumpFrameHeight);
                    bool hasShieldJump = jumpPoses.Length == ShieldJumpPoses.Length;
                    SetSprites(shieldSo.FindProperty("jumpFrames"), hasShieldJump ? jumpPoses : new Sprite[0]);
                    SerializedProperty jumpList = shieldSo.FindProperty("jumpShieldPoses");
                    jumpList.arraySize = hasShieldJump ? ShieldJumpPoses.Length : 0;
                    for (int i = 0; hasShieldJump && i < ShieldJumpPoses.Length; i++)
                    {
                        jumpList.GetArrayElementAtIndex(i).vector4Value = ShieldJumpPoses[i];
                    }
                }
                else
                {
                    shieldSo.FindProperty("carriedPosition").vector2Value = ShieldCarried;
                }
                shieldSo.ApplyModifiedPropertiesWithoutUndo();
            }

            HeroRig rig = visual.GetComponent<HeroRig>();
            if (rig == null)
            {
                rig = visual.gameObject.AddComponent<HeroRig>();
            }
            var so = new SerializedObject(rig);
            so.FindProperty("controller").objectReferenceValue = root.GetComponent<PlayerController>();
            so.FindProperty("combat").objectReferenceValue = root.GetComponent<PlayerCombat>();
            so.FindProperty("roll").objectReferenceValue = root.GetComponent<PlayerRoll>();
            so.FindProperty("swordPivot").objectReferenceValue = sword.transform;
            so.FindProperty("effect").objectReferenceValue = effect;
            SetSprites(so.FindProperty("attack1Effect"), effects[0]);
            SetSprites(so.FindProperty("attack2Effect"), effects[1]);
            SetSprites(so.FindProperty("attack3Effect"), effects[2]);
            so.FindProperty("bodyHeight").floatValue = 516f / HeroPixelsPerUnit;
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("idleSprite").objectReferenceValue = body.sprite;
            so.FindProperty("idleFist").vector2Value = FrontFist;
            SetSprites(so.FindProperty("walkFrames"), walk);
            SetSprites(so.FindProperty("rollFrames"), rollFrames);
            Sprite[] jumpFrames = ImportFrames(JumpPath, "hero_jump", JumpFrameWidth, JumpFrameHeight);
            bool hasJump = jumpFrames.Length == JumpSwordPoses.Length;
            SetSprites(so.FindProperty("jumpFrames"), hasJump ? jumpFrames : new Sprite[0]);
            SerializedProperty jumpSword = so.FindProperty("jumpSwordPoses");
            jumpSword.arraySize = hasJump ? JumpSwordPoses.Length : 0;
            SerializedProperty jumpShield = so.FindProperty("jumpShieldPoses");
            jumpShield.arraySize = hasJump ? JumpShieldPoses.Length : 0;
            for (int i = 0; hasJump && i < JumpSwordPoses.Length; i++)
            {
                jumpSword.GetArrayElementAtIndex(i).vector3Value = JumpSwordPoses[i];
                jumpShield.GetArrayElementAtIndex(i).vector3Value = JumpShieldPoses[i];
            }
            so.FindProperty("shield").objectReferenceValue = shield;
            so.FindProperty("swordFrontOrder").intValue = 11;
            so.FindProperty("swordBehindOrder").intValue = 9;
            bool hasAttack = attackFrames.Length == AttackSwordPoses.Length;
            SetSprites(so.FindProperty("attackFrames"), hasAttack ? attackFrames : new Sprite[0]);
            SerializedProperty swordPoses = so.FindProperty("attackSwordPoses");
            SerializedProperty shieldPoses = so.FindProperty("attackShieldPoses");
            swordPoses.arraySize = hasAttack ? AttackSwordPoses.Length : 0;
            shieldPoses.arraySize = hasAttack ? AttackShieldPoses.Length : 0;
            for (int i = 0; hasAttack && i < AttackSwordPoses.Length; i++)
            {
                swordPoses.GetArrayElementAtIndex(i).vector4Value = AttackSwordPoses[i];
                shieldPoses.GetArrayElementAtIndex(i).vector3Value = AttackShieldPoses[i];
            }

            SerializedProperty placements = so.FindProperty("attackEffectPlacements");
            placements.arraySize = hasAttack ? EffectPlacements.Length : 0;
            for (int i = 0; hasAttack && i < EffectPlacements.Length; i++)
            {
                placements.GetArrayElementAtIndex(i).vector4Value = EffectPlacements[i];
            }

            SerializedProperty sequences = so.FindProperty("attackSequences");
            sequences.arraySize = hasAttack ? AttackWindUp.Length : 0;
            for (int i = 0; hasAttack && i < AttackWindUp.Length; i++)
            {
                SerializedProperty sequence = sequences.GetArrayElementAtIndex(i);
                SetInts(sequence.FindPropertyRelative("windUp"), AttackWindUp[i]);
                SetInts(sequence.FindPropertyRelative("strike"), AttackStrike[i]);
                SetInts(sequence.FindPropertyRelative("recover"), AttackRecover[i]);
            }
            SerializedProperty fists = so.FindProperty("walkFists");
            fists.arraySize = WalkFistPixels.Length;
            for (int i = 0; i < WalkFistPixels.Length; i++)
            {
                fists.GetArrayElementAtIndex(i).vector2Value = WalkFistPixels[i] / HeroPixelsPerUnit;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            AddBackRifle(visual, root.layer, shield != null ? shield.Renderer : null);
            AddRifleInHands(root, visual);
            // The castle's spin slash and thrust follow the three usual swings everywhere.
            if (hasAttack) HeroDrawnMoves.Apply(root);
        }

        // The owner's rifle sheet: 8 x 3 cells of 900 x 560 (draw, fire, magazine change), feet at
        // 260 px from the left of each cell, 4 px up, drawn at the same size as the other hero frames.
        private const string RifleFramesPath = Folder + "/HeroRifle.png";
        private const int RifleCellWidth = 900, RifleCellHeight = 560, RifleColumns = 8, RifleRows = 3;
        private static readonly Vector2 RifleFramePivot = new Vector2(260f / RifleCellWidth, 4f / RifleCellHeight);
        // The barrel tip in the aim frame: 250 px ahead of the feet, 317 px up.
        private static readonly Vector2 RifleMuzzle = new Vector2(250f / HeroPixelsPerUnit, 317f / HeroPixelsPerUnit);

        private static void AddRifleInHands(GameObject root, Transform visual)
        {
            if (!System.IO.File.Exists(RifleFramesPath))
            {
                return;
            }

            AssetDatabase.ImportAsset(RifleFramesPath, ImportAssetOptions.ForceSynchronousImport);
            var slices = new System.Collections.Generic.List<SpriteSlice>();
            for (int row = 0; row < RifleRows; row++)
            {
                for (int column = 0; column < RifleColumns; column++)
                {
                    var rect = new Rect(column * RifleCellWidth, (RifleRows - 1 - row) * RifleCellHeight, RifleCellWidth, RifleCellHeight);
                    slices.Add(new SpriteSlice($"hero_rifle_{row * RifleColumns + column}", rect, RifleFramePivot));
                }
            }

            EditorBuildUtility.ImportSlicedSprites(RifleFramesPath, HeroPixelsPerUnit, slices);
            SetFilter(RifleFramesPath, FilterMode.Bilinear, 4096);
            Sprite[] frames = EditorBuildUtility.LoadSlicedSprites(RifleFramesPath);

            PlayerRifle rifle = root.GetComponent<PlayerRifle>();
            if (rifle == null) rifle = root.AddComponent<PlayerRifle>();
            Bullet bullet = AssetDatabase.LoadAssetAtPath<Bullet>(CombatSetupBuilder.BulletPrefabPath);
            if (bullet == null) bullet = CombatSetupBuilder.BuildBulletPrefab();
            var so = new SerializedObject(rifle);
            SetSprites(so.FindProperty("frames"), frames);
            so.FindProperty("bulletPrefab").objectReferenceValue = bullet;
            so.FindProperty("visual").objectReferenceValue = visual;
            so.FindProperty("muzzle").vector2Value = RifleMuzzle;
            so.FindProperty("icon").objectReferenceValue = EditorBuildUtility.LoadSprite(RiflePath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddBackRifle(Transform visual, int layer, SpriteRenderer shieldRenderer)
        {
            ThemeBuilder.ImportSprite(RiflePath, RiflePixelsPerUnit, 512);
            SpriteRenderer rifle = Child(visual, "Back Rifle", layer);
            rifle.sprite = EditorBuildUtility.LoadSprite(RiflePath);
            rifle.sortingOrder = 7;
            rifle.enabled = false;
            BackRifle back = visual.GetComponent<BackRifle>();
            if (back == null) back = visual.gameObject.AddComponent<BackRifle>();
            var so = new SerializedObject(back);
            so.FindProperty("rifle").objectReferenceValue = rifle;
            so.FindProperty("shield").objectReferenceValue = shieldRenderer;
            so.FindProperty("carriedShieldOrder").intValue = 8;
            so.FindProperty("restShieldPosition").vector2Value = new Vector2(ShieldPoses[0].x, ShieldPoses[0].y);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetInts(SerializedProperty list, int[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                list.GetArrayElementAtIndex(i).intValue = values[i];
            }
        }

        private static Sprite[] ImportFrames(string path, string prefix)
        {
            return ImportFrames(path, prefix, FrameWidth, FrameHeight);
        }

        /// <summary>A strip of hero frames of the given cell size, feet 4 px above the cell bottom.</summary>
        private static Sprite[] ImportFrames(string path, string prefix, int width, int height)
        {
            if (!System.IO.File.Exists(path))
            {
                return new Sprite[0];
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            EditorBuildUtility.ImportSpriteStrip(path, prefix, width, height, HeroPixelsPerUnit, new Vector2(0.5f, 4f / height));
            SetFilter(path, FilterMode.Bilinear, 4096);
            return EditorBuildUtility.LoadSlicedSprites(path);
        }

        private static SpriteRenderer Child(Transform parent, string name, int layer)
        {
            Transform t = parent.Find(name);
            GameObject go = t != null ? t.gameObject : new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
            return renderer != null ? renderer : go.AddComponent<SpriteRenderer>();
        }

        private static void SetSprites(SerializedProperty list, Sprite[] sprites)
        {
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }

        private static void SetFilter(string path, FilterMode filter, int maxSize)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.filterMode = filter;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = maxSize;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }
    }
}
