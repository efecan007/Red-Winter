using System.IO;
using DarkFantasy.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the live level map (LevelMap prefab) from the parts cut out of the owner's picture.
    /// The HUD loads the prefab when play starts, so no scene has to be rebuilt for it.
    /// </summary>
    internal static class LevelMapBuilder
    {
        private const string ArtFolder = "Assets/Art/LevelMap/";
        private const string ResourcesFolder = "Assets/Resources";
        private const string PrefabPath = ResourcesFolder + "/" + LevelMap.ResourceName + ".prefab";

        // Panel.png pixels, from its top-left corner.
        private const float TrackLeft = 90f;
        private const float TrackRight = 1245f;
        private const float TrackY = 132f;
        private const float IconY = -36f; // from the line up to the skulls
        private const float HeaderBottom = 49f; // under the header's capitals
        private const float RightEdge = 1300f;
        private const float DigitCellWidth = 21f, DigitCellHeight = 28f, DigitPadding = 2f;
        private const float SmallDigits = 0.83f; // the counter's lettering is smaller than the title's

        internal static bool IsUpToDate()
        {
            return File.Exists(PrefabPath) || !File.Exists(ArtFolder + "Panel.png");
        }

        [MenuItem("Dark Fantasy/Rebuild Level Map (HUD)")]
        internal static void Build()
        {
            foreach (string name in new[] { "Panel", "Head", "Fill", "Arrow", "Skull", "Dot", "Turret", "Kalan", "Digits" })
            {
                Import(ArtFolder + name + ".png");
            }

            if (!AssetDatabase.IsValidFolder(ResourcesFolder)) AssetDatabase.CreateFolder("Assets", "Resources");

            var rootObject = new GameObject(LevelMap.ResourceName, typeof(RectTransform));
            try
            {
                Fill((RectTransform)rootObject.transform);
                PrefabUtility.SaveAsPrefabAsset(rootObject, PrefabPath);
                Debug.Log("[Setup] Level map built: the HUD shows it at the top of every level.");
            }
            finally
            {
                Object.DestroyImmediate(rootObject);
            }
        }

        private static void Fill(RectTransform root)
        {
            Sprite panel = Load("Panel");
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = panel.rect.size;
            var panelImage = root.gameObject.AddComponent<Image>();
            panelImage.sprite = panel;
            panelImage.raycastTarget = false;

            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            RectTransform fill = Picture(root, "Hero Line", "Fill", new Vector2(TrackLeft, TrackY), 1f);
            fill.pivot = new Vector2(0f, 0.5f);

            RectTransform soldier = Group(root, "Soldier Marker");
            Picture(soldier, "Dot", "Dot", Vector2.zero, 1.3f);
            Picture(soldier, "Icon", "Skull", new Vector2(0f, IconY), 1.3f);

            RectTransform robot = Group(root, "Robot Marker");
            Picture(robot, "Dot", "Skull", Vector2.zero, 1.2f);
            Picture(robot, "Icon", "Turret", new Vector2(0f, IconY), 1.2f);

            RectTransform boss = Group(root, "Boss Marker");
            Picture(boss, "Skull", "Skull", new Vector2(0f, -8f), 2.3f);

            RectTransform arrow = Picture(root, "Arrow", "Arrow", new Vector2(TrackLeft, TrackY), 1.3f);
            RectTransform head = Picture(root, "Hero Head", "Head", new Vector2(TrackLeft, TrackY), 1.3f);

            var digits = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "Digits.png");
            const float titleRight = 275f;
            RawImage level = Digit(root, "Level Digit", digits, titleRight, 1f, HeaderBottom);
            float smallWidth = (DigitCellWidth - DigitPadding * 2f) * SmallDigits;
            float smallBottom = HeaderBottom - 2f;
            RawImage ones = Digit(root, "Count Ones", digits, RightEdge - smallWidth, SmallDigits, smallBottom);
            float advance = smallWidth + 3f;
            RawImage tens = Digit(root, "Count Tens", digits, RightEdge - smallWidth - advance, SmallDigits, smallBottom);

            RectTransform label = Picture(root, "Count Label", "Kalan", Vector2.zero, 1f);
            label.pivot = new Vector2(1f, 1f);
            // Capitals end 80% down the picture (the cedilla hangs below).
            label.anchoredPosition = new Vector2(RightEdge - smallWidth - 9f, -(smallBottom - label.sizeDelta.y * 0.797f));

            LevelMap map = root.gameObject.AddComponent<LevelMap>();
            var so = new SerializedObject(map);
            so.FindProperty("trackLeft").floatValue = TrackLeft;
            so.FindProperty("trackRight").floatValue = TrackRight;
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("head").objectReferenceValue = head;
            so.FindProperty("fill").objectReferenceValue = fill;
            so.FindProperty("arrow").objectReferenceValue = arrow;
            so.FindProperty("soldierMarker").objectReferenceValue = soldier;
            so.FindProperty("robotMarker").objectReferenceValue = robot;
            so.FindProperty("bossMarker").objectReferenceValue = boss;
            so.FindProperty("levelDigit").objectReferenceValue = level;
            so.FindProperty("countTens").objectReferenceValue = tens;
            so.FindProperty("countOnes").objectReferenceValue = ones;
            so.FindProperty("countLabel").objectReferenceValue = label;
            so.FindProperty("digitAdvance").floatValue = advance;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>A marker's root on the line; its parts are placed around it.</summary>
        private static RectTransform Group(RectTransform root, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = new Vector2(TrackLeft, -TrackY);
            go.SetActive(false);
            return rect;
        }

        /// <summary>A picture centred on a point (pixels, y down from the parent's top-left).</summary>
        private static RectTransform Picture(RectTransform parent, string name, string sprite, Vector2 position, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(position.x, -position.y);
            rect.localScale = new Vector3(scale, scale, 1f);
            var image = go.AddComponent<Image>();
            image.sprite = Load(sprite);
            image.raycastTarget = false;
            rect.sizeDelta = image.sprite.rect.size;
            return rect;
        }

        /// <summary>One digit; left and bottom are those of the drawn number, not of its padded cell.</summary>
        private static RawImage Digit(RectTransform root, string name, Texture2D digits, float left, float scale, float bottom)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = Vector2.zero;
            rect.sizeDelta = new Vector2(DigitCellWidth, DigitCellHeight) * scale;
            rect.anchoredPosition = new Vector2(left - DigitPadding * scale, -(bottom + DigitPadding * scale));
            var image = go.AddComponent<RawImage>();
            image.texture = digits;
            image.uvRect = new Rect(0f, 0f, 0.1f, 1f);
            image.raycastTarget = false;
            return image;
        }

        private static Sprite Load(string name) => EditorBuildUtility.LoadSprite(ArtFolder + name + ".png");

        /// <summary>Shown smaller than drawn, so smooth filtering and mipmaps instead of the usual pixel look.</summary>
        private static void Import(string path)
        {
            EditorBuildUtility.ImportSingleSprite(path, 100f, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.filterMode = FilterMode.Trilinear;
                importer.mipmapEnabled = true;
                importer.mipMapBias = -0.5f;
                importer.SaveAndReimport();
            }
        }
    }
}
