using DarkFantasy.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the level select screen from the owner's LevelSelect.jpeg, cut into parts
    /// (Assets/Art/LevelSelect): the cleaned background, card frames (open, locked, gold for the
    /// selected card, the boss card), thumbnails, title and status images and icons. Everything
    /// is placed in the painting's 2720x1530 pixel space on a 16:9 page.
    /// </summary>
    internal static class LevelSelectBuilder
    {
        internal const string ScreenName = "Level Select";
        private const string Folder = "Assets/Art/LevelSelect/";
        private const float PageW = 2720f, PageH = 1530f;

        // Card centres in the painting, and the card layout around them (pixels, from the top).
        private static readonly float[] CardX = { 322.5f, 841f, 1360f, 1877.5f, 2396f };
        private const float CardHalfW = 213f, CardTop = 489f, CardBottom = 1121f;
        // Gold frame (with its star and arrows) relative to the card centre.
        private const float GoldLeft = -256f, GoldRight = 265f, GoldTop = 400f, GoldBottom = 1151f;

        private static readonly string[] Scenes = { System.IO.Path.GetFileNameWithoutExtension(TownLevelBuilder.ScenePath), Level2Builder.SceneName, Level3Builder.SceneName, Level4Builder.SceneName, Level5Builder.SceneName };

        internal static LevelSelectScreen Create(Transform canvas)
        {
            ImportArt();

            Transform old = canvas.Find(ScreenName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            GameObject root = TownLevelBuilder.CreatePanel(canvas, ScreenName, new Color(0.02f, 0.02f, 0.03f, 1f));
            root.transform.SetAsLastSibling();

            var pageObject = new GameObject("Page", typeof(RectTransform));
            pageObject.transform.SetParent(root.transform, false);
            var page = (RectTransform)pageObject.transform;
            page.anchorMin = page.anchorMax = new Vector2(0.5f, 0.5f);
            page.sizeDelta = new Vector2(PageW, PageH);
            var fitter = pageObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = PageW / PageH;
            var background = pageObject.AddComponent<Image>();
            background.sprite = Sprite("Background");
            background.raycastTarget = false;

            var pageRect = new Rect(0f, 0f, PageW, PageH);
            var cards = new LevelSelectScreen.Card[CardX.Length];
            var normalAnchors = new Rect[CardX.Length];
            var goldAnchors = new Rect[CardX.Length];

            for (int i = 0; i < CardX.Length; i++)
            {
                float cx = CardX[i];
                bool boss = i == CardX.Length - 1;
                Rect cardRect = Px(cx - CardHalfW, CardTop, cx + CardHalfW, CardBottom);

                var cardObject = new GameObject($"Card {i + 1}", typeof(RectTransform));
                RectTransform card = Place(cardObject, page, pageRect, cardRect);
                card.pivot = new Vector2(0.5f, 0.5f);
                var hit = cardObject.AddComponent<Image>();
                hit.color = new Color(1f, 1f, 1f, 0f);
                var button = cardObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };

                normalAnchors[i] = Anchors(cardRect, cardRect);
                goldAnchors[i] = Anchors(cardRect, Px(cx + GoldLeft, GoldTop, cx + GoldRight, GoldBottom));

                var entry = new LevelSelectScreen.Card
                {
                    scene = Scenes[i],
                    playIntro = i > 0,
                    boss = boss,
                    root = card,
                    button = button,
                };

                if (boss)
                {
                    entry.frame = ImageAt(card, cardRect, "Frame", "FrameBoss", cardRect);
                    ImageAt(card, cardRect, "Warning", "Warning", Px(2272f, 407f, 2523f, 503f));
                    cards[i] = entry;
                    continue;
                }

                entry.frame = ImageAt(card, cardRect, "Frame", "FrameOpen", cardRect);
                entry.thumb = ImageAt(card, cardRect, "Thumbnail", $"Thumb{i + 1}", Px(cx - 172f, 628f, cx + 172f, 933f));
                entry.title = ImageAt(card, cardRect, "Title", $"Title{i + 1}", Px(cx - 182f, 515f, cx + 182f, 612f));
                entry.done = ImageAt(card, cardRect, "Done", "Done", Px(cx - 160f, 990f, cx + 160f, 1045f));
                entry.active = ImageAt(card, cardRect, "Active", "Active", Px(cx - 129f, 947f, cx + 130f, 1004f)).gameObject;
                entry.lockIcon = ImageAt(card, cardRect, "Lock", "Lock", Px(cx - 48f, 418f, cx + 48f, 498f)).gameObject;
                cards[i] = entry;
            }

            // Info panel: thumbnail, title and status of the selected card.
            Image infoThumb = ImageAt(page, pageRect, "Info Thumbnail", "Thumb1", Px(60f, 1348f, 218f, 1488f));
            Image infoTitle = ImageAt(page, pageRect, "Info Title", "Title1", Px(240f, 1352f, 503f, 1422f));
            Text infoStatus = TextAt(page, pageRect, "Info Status", "DURUM: AÇIK", 6, Px(240f, 1436f, 905f, 1488f), TextAnchor.MiddleLeft);

            // Header records, next to the painted "REKOR:" and "DÜŞMAN:".
            Text best = TextAt(page, pageRect, "Best", "00000", 6, Px(2484f, 48f, 2672f, 104f), TextAnchor.MiddleRight);
            Text kills = TextAt(page, pageRect, "Kills", "00000", 6, Px(2484f, 116f, 2672f, 172f), TextAnchor.MiddleRight);

            LevelSelectScreen screen = root.AddComponent<LevelSelectScreen>();
            var so = new SerializedObject(screen);
            SerializedProperty list = so.FindProperty("cards");
            list.arraySize = cards.Length;
            for (int i = 0; i < cards.Length; i++)
            {
                SerializedProperty c = list.GetArrayElementAtIndex(i);
                LevelSelectScreen.Card e = cards[i];
                c.FindPropertyRelative("scene").stringValue = e.scene;
                c.FindPropertyRelative("playIntro").boolValue = e.playIntro;
                c.FindPropertyRelative("boss").boolValue = e.boss;
                c.FindPropertyRelative("root").objectReferenceValue = e.root;
                c.FindPropertyRelative("button").objectReferenceValue = e.button;
                c.FindPropertyRelative("frame").objectReferenceValue = e.frame;
                c.FindPropertyRelative("thumb").objectReferenceValue = e.thumb;
                c.FindPropertyRelative("title").objectReferenceValue = e.title;
                c.FindPropertyRelative("done").objectReferenceValue = e.done;
                c.FindPropertyRelative("active").objectReferenceValue = e.active;
                c.FindPropertyRelative("lockIcon").objectReferenceValue = e.lockIcon;
            }

            so.FindProperty("frameOpen").objectReferenceValue = Sprite("FrameOpen");
            so.FindProperty("frameLocked").objectReferenceValue = Sprite("FrameLocked");
            so.FindProperty("frameGold").objectReferenceValue = Sprite("FrameGold");
            SetRects(so.FindProperty("normalAnchors"), normalAnchors);
            SetRects(so.FindProperty("goldAnchors"), goldAnchors);
            so.FindProperty("infoThumb").objectReferenceValue = infoThumb;
            so.FindProperty("infoTitle").objectReferenceValue = infoTitle;
            so.FindProperty("infoStatus").objectReferenceValue = infoStatus;
            so.FindProperty("bestLabel").objectReferenceValue = best;
            so.FindProperty("killsLabel").objectReferenceValue = kills;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            return screen;
        }

        private static void ImportArt()
        {
            ThemeBuilder.ImportSprite(Folder + "Background.png", 100f, 4096);
            foreach (string name in new[] { "FrameOpen", "FrameLocked", "FrameGold", "FrameBoss", "Done", "Active", "Lock", "Warning" })
            {
                ThemeBuilder.ImportSprite(Folder + name + ".png", 100f, 1024);
            }

            for (int i = 1; i <= 4; i++)
            {
                ThemeBuilder.ImportSprite(Folder + $"Thumb{i}.png", 100f, 512);
                ThemeBuilder.ImportSprite(Folder + $"Title{i}.png", 100f, 512);
            }
        }

        private static Sprite Sprite(string name) => EditorBuildUtility.LoadSprite(Folder + name + ".png");

        /// <summary>A rect in painting pixels: left, top, right, bottom (y down).</summary>
        private static Rect Px(float x0, float y0, float x1, float y1) => Rect.MinMaxRect(x0, y0, x1, y1);

        /// <summary>Normalised anchors of <paramref name="child"/> inside <paramref name="parent"/> (both y down).</summary>
        private static Rect Anchors(Rect parent, Rect child)
        {
            return Rect.MinMaxRect(
                (child.xMin - parent.xMin) / parent.width, 1f - (child.yMax - parent.yMin) / parent.height,
                (child.xMax - parent.xMin) / parent.width, 1f - (child.yMin - parent.yMin) / parent.height);
        }

        private static RectTransform Place(GameObject go, RectTransform parent, Rect parentPx, Rect childPx)
        {
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            Rect a = Anchors(parentPx, childPx);
            rect.anchorMin = a.min;
            rect.anchorMax = a.max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image ImageAt(RectTransform parent, Rect parentPx, string name, string sprite, Rect px)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Place(go, parent, parentPx, px);
            var image = go.AddComponent<Image>();
            image.sprite = Sprite(sprite);
            image.raycastTarget = false;
            return image;
        }

        private static Text TextAt(RectTransform parent, Rect parentPx, string name, string content, int size, Rect px, TextAnchor alignment)
        {
            Text text = ThemeBuilder.CreateText(parent, name, content, size, Vector2.zero, Vector2.zero);
            Place(text.gameObject, parent, parentPx, px);
            text.alignment = alignment;
            return text;
        }

        private static void SetRects(SerializedProperty list, Rect[] rects)
        {
            list.arraySize = rects.Length;
            for (int i = 0; i < rects.Length; i++)
            {
                list.GetArrayElementAtIndex(i).rectValue = rects[i];
            }
        }
    }
}
