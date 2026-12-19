using System.Collections.Generic;
using System.IO;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Player;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// The owner's two drawn sword moves (first made for the Level 5 castle hall): a spin slash and
    /// a thrust. They go after the hero's usual three swings, so attack presses play swing 1, 2, 3,
    /// the spin, the thrust, then swing 1 again, in every level.
    /// </summary>
    internal static class HeroDrawnMoves
    {
        // 5 frames each, feet-aligned cells.
        private const string SpinMovePath = "Assets/Art/Hero/HeroMoveSpin.png";
        private const string ThrustMovePath = "Assets/Art/Hero/HeroMoveThrust.png";
        private const int MoveCellWidth = 560, MoveCellHeight = 224;
        // Same height on screen as the hero's usual picture (186 px here = 2.87 units there).
        private const float MovePixelsPerUnit = 65f;

        internal static void Apply(GameObject hero)
        {
            if (hero == null || hero.GetComponent<PlayerCombat>() == null) return;
            if (!File.Exists(SpinMovePath) || !File.Exists(ThrustMovePath))
            {
                Debug.LogWarning("[Hero] Drawn sword move sheets missing; only the usual swings.");
                return;
            }

            var pivot = new Vector2(0.5f, 4f / MoveCellHeight);
            var frames = new List<Sprite>();
            foreach (string path in new[] { SpinMovePath, ThrustMovePath })
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                EditorBuildUtility.ImportSpriteStrip(path, Path.GetFileNameWithoutExtension(path), MoveCellWidth, MoveCellHeight, MovePixelsPerUnit, pivot);
                if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.filterMode != FilterMode.Bilinear)
                {
                    importer.filterMode = FilterMode.Bilinear;
                    importer.SaveAndReimport();
                }

                frames.AddRange(EditorBuildUtility.LoadSlicedSprites(path));
            }

            if (frames.Count != 10)
            {
                Debug.LogWarning($"[Hero] Expected 10 sword move frames, found {frames.Count}; not added.");
                return;
            }

            HeroMoveSet set = hero.GetComponent<HeroMoveSet>() ?? hero.AddComponent<HeroMoveSet>();
            var so = new SerializedObject(set);
            so.FindProperty("afterUsualSwings").boolValue = true;
            SerializedProperty list = so.FindProperty("frames");
            list.arraySize = frames.Count;
            for (int i = 0; i < frames.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];

            // Spin: ready, swing back, spin (two frames, the hit), finish. Thrust: ready, the lunge
            // with its flash and sparks (the hit), back on guard.
            int[][] windUp = { new[] { 0, 1 }, new[] { 5 } };
            int[][] strike = { new[] { 2, 3 }, new[] { 6, 7, 8 } };
            int[][] recover = { new[] { 4 }, new[] { 9 } };
            SerializedProperty sequences = so.FindProperty("sequences");
            sequences.arraySize = 2;
            for (int i = 0; i < 2; i++)
            {
                SerializedProperty seq = sequences.GetArrayElementAtIndex(i);
                SetInts(seq.FindPropertyRelative("windUp"), windUp[i]);
                SetInts(seq.FindPropertyRelative("strike"), strike[i]);
                SetInts(seq.FindPropertyRelative("recover"), recover[i]);
            }

            MeleeAttack[] moves =
            {
                // The spin reaches all round him.
                new MeleeAttack
                {
                    trigger = AnimatorParams.Attack1Name, duration = 0.7f, hitStart = 0.24f, hitEnd = 0.46f,
                    damage = 28f, knockback = 6f, hitboxOffset = new Vector2(0.5f, 0.2f), hitboxSize = new Vector2(4.6f, 2.6f),
                    moveMultiplier = 0.15f, comboOpensAt = 0.46f, hitShake = 0.1f
                },
                // The thrust reaches far ahead.
                new MeleeAttack
                {
                    trigger = AnimatorParams.Attack2Name, duration = 0.66f, hitStart = 0.14f, hitEnd = 0.44f,
                    damage = 34f, knockback = 9f, hitboxOffset = new Vector2(2.1f, 0.3f), hitboxSize = new Vector2(3.6f, 1.6f),
                    moveMultiplier = 0f, comboOpensAt = 0.44f, hitShake = 0.16f
                },
            };
            SerializedProperty moveList = so.FindProperty("moves");
            moveList.arraySize = moves.Length;
            for (int i = 0; i < moves.Length; i++)
            {
                SerializedProperty m = moveList.GetArrayElementAtIndex(i);
                m.FindPropertyRelative("trigger").stringValue = moves[i].trigger;
                m.FindPropertyRelative("duration").floatValue = moves[i].duration;
                m.FindPropertyRelative("hitStart").floatValue = moves[i].hitStart;
                m.FindPropertyRelative("hitEnd").floatValue = moves[i].hitEnd;
                m.FindPropertyRelative("damage").floatValue = moves[i].damage;
                m.FindPropertyRelative("knockback").floatValue = moves[i].knockback;
                m.FindPropertyRelative("hitboxOffset").vector2Value = moves[i].hitboxOffset;
                m.FindPropertyRelative("hitboxSize").vector2Value = moves[i].hitboxSize;
                m.FindPropertyRelative("moveMultiplier").floatValue = moves[i].moveMultiplier;
                m.FindPropertyRelative("comboOpensAt").floatValue = moves[i].comboOpensAt;
                m.FindPropertyRelative("hitShake").floatValue = moves[i].hitShake;
            }

            // The cyan slashes of the usual swings: the big arc (FX_Attack3) in front of the spin,
            // the crescent (FX_Attack1) round the tip of the thrust.
            SetSprites(so.FindProperty("move1Effect"), EditorBuildUtility.LoadSlicedSprites("Assets/Art/Hero/FX_Attack3.png"));
            SetSprites(so.FindProperty("move2Effect"), EditorBuildUtility.LoadSlicedSprites("Assets/Art/Hero/FX_Attack1.png"));
            SerializedProperty placements = so.FindProperty("effectPlacements");
            placements.arraySize = 2;
            placements.GetArrayElementAtIndex(0).vector4Value = new Vector4(0.95f, 0.7f, -15f, 0.42f);
            placements.GetArrayElementAtIndex(1).vector4Value = new Vector4(1.95f, 1.05f, 0f, 0.55f);

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSprites(SerializedProperty list, Sprite[] sprites)
        {
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void SetInts(SerializedProperty list, int[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) list.GetArrayElementAtIndex(i).intValue = values[i];
        }
    }
}
