using System.IO;
using DarkFantasy.CameraSystem;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using DarkFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// The "winter city" look: the painted Soviet winter skyline as the far background, the
    /// star badge health bar, and every UI text in the Press Start 2P pixel font in cream with a
    /// dark outline. Called by the combat setup (which owns the HUD); can also be run on its own.
    /// </summary>
    public static class ThemeBuilder
    {
        private const string ThemeFolder = "Assets/Art/Theme";
        private const string BackgroundPath = ThemeFolder + "/SovietWinterBackground.png";
        private const string HudFramePath = ThemeFolder + "/HudFrame.png";
        private const string HudHealthFillPath = ThemeFolder + "/HudHealthFill.png";
        private const string HudWaveFillPath = ThemeFolder + "/HudWaveFill.png";
        private const string HudStarPath = ThemeFolder + "/HudStar.png";
        // The owner's title painting (its painted menu words cut out into separate sprites).
        private const string TitleArtPath = ThemeFolder + "/TitleBackground.png";
        private const string MenuStarPath = ThemeFolder + "/MenuStar.png";
        private static string MenuLabelPath(int index) => $"{ThemeFolder}/MenuLabel{index + 1}.png";
        private const float TitleArtWidth = 2720f;
        private const float TitleArtHeight = 1530f;
        // Where the words and the star sit on the painting, in its pixels (left, top, right, bottom).
        private static readonly Rect[] MenuLabelBoxes =
        {
            Rect.MinMaxRect(1825f, 1040f, 2128f, 1106f),
            Rect.MinMaxRect(1825f, 1106f, 2128f, 1166f),
            Rect.MinMaxRect(1825f, 1168f, 2128f, 1230f),
            Rect.MinMaxRect(1825f, 1232f, 2128f, 1304f),
        };
        private static readonly Rect MenuStarBox = Rect.MinMaxRect(1768f, 1040f, 1826f, 1102f);
        private const string FontPath = "Assets/Art/Fonts/PressStart2P-Regular.ttf";
        internal const string UnlitSpriteMaterialPath =
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        internal const string GameTitle = "KIZIL KIŞ";
        private const string SkyName = "Winter City";
        private const string TitleTextName = "Title Text";
        private const string TitleStarName = "Title Star";
        private const string PromptName = "Prompt Text";
        private const string TitleArtName = "Title Art";
        private const string MainMenuName = "Main Menu";
        private const string SettingsName = "Settings Panel";
        private static readonly Color ButtonHighlight = new Color(1f, 0.42f, 0.36f);

        internal static readonly Color TextColor = new Color(0.94f, 0.9f, 0.79f);
        private static readonly Color OutlineColor = new Color(0.09f, 0.08f, 0.08f, 1f);

        // The painting is shown 16 units tall: the camera sees 14, so it never shows an edge.
        private const float BackgroundHeight = 16f;
        private const float BackgroundParallax = 0.95f;
        private const float BackgroundAboveCamera = 0.6f;

        // HUD frame sprite layout, in its own pixels (origin top-left), measured from the art.
        private const float HudScale = 0.21f;
        private static readonly Rect HealthInterior = new Rect(123f, 20f, 354f, 37f);
        private static readonly Rect WaveInterior = new Rect(123f, 89f, 242f, 15f);

        [MenuItem("Dark Fantasy/Apply Winter City Theme", priority = 2)]
        public static void ApplyMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Dark Fantasy", "Stop Play mode first, then run this again.", "OK");
                return;
            }

            // The HUD belongs to the combat setup, so run that; it applies this theme too.
            CombatSetupBuilder.AddCombatMenuInternal();
        }

        // ---------------------------------------------------------------- assets

        internal static void ImportAssets()
        {
            ImportSprite(BackgroundPath, 1530f / BackgroundHeight, 4096);
            ImportSprite(HudFramePath, 100f, 1024);
            ImportSprite(HudHealthFillPath, 100f, 64);
            ImportSprite(HudWaveFillPath, 100f, 64);
            ImportSprite(HudStarPath, 100f, 128);
            ImportSprite(TitleArtPath, 100f, 4096);
            ImportSprite(MenuStarPath, 100f, 128);
            for (int i = 0; i < MenuLabelBoxes.Length; i++)
            {
                ImportSprite(MenuLabelPath(i), 100f, 512);
            }

            if (AssetImporter.GetAtPath(FontPath) is TrueTypeFontImporter font
                && font.fontRenderingMode != FontRenderingMode.HintedRaster)
            {
                // Hinted raster keeps the pixel font's square edges.
                font.fontRenderingMode = FontRenderingMode.HintedRaster;
                font.SaveAndReimport();
            }
        }

        internal static void ImportSprite(string path, float pixelsPerUnit, int maxSize,
            SpriteAlignment alignment = SpriteAlignment.Center)
        {
            if (AssetImporter.GetAtPath(path) == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogWarning($"[Theme] Missing image: {path}");
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = maxSize;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)alignment;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        internal static Font LoadFont()
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Pixel font, cream fill, dark outline and drop shadow, as in the reference art.</summary>
        internal static void Style(Text text, int size)
        {
            text.font = LoadFont();
            text.fontSize = size;
            text.fontStyle = FontStyle.Normal;
            text.lineSpacing = 1.4f;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = new Color(TextColor.r, TextColor.g, TextColor.b, text.color.a);

            foreach (Shadow old in text.GetComponents<Shadow>())
            {
                Object.DestroyImmediate(old);
            }

            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = OutlineColor;
            outline.effectDistance = new Vector2(1f, -1f);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(1.5f, -2f);
            EditorUtility.SetDirty(text);
        }

        internal static Text CreateText(Transform parent, string name, string content, int size, Vector2 position, Vector2 box)
        {
            Text text = TownLevelBuilder.CreateText(parent, name, LoadFont(), content, size, position, box);
            Style(text, size);
            return text;
        }

        // ------------------------------------------------------------------- HUD

        internal struct HudParts
        {
            public RectTransform HealthFill;
            public RectTransform DamageTrail;
            public RectTransform WaveFill;
            public Text Kills;
        }

        /// <summary>Star badge with the health bar and wave bar, plus the star kill counter under it.</summary>
        internal static HudParts CreateHealthBar(Transform hud)
        {
            Sprite frameSprite = EditorBuildUtility.LoadSprite(HudFramePath);
            Vector2 framePixels = frameSprite != null ? frameSprite.rect.size : new Vector2(493f, 126f);

            var frameObject = new GameObject("Health Frame", typeof(RectTransform));
            frameObject.transform.SetParent(hud, false);
            var frame = (RectTransform)frameObject.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 1f);
            frame.anchoredPosition = new Vector2(8f, -8f);
            frame.sizeDelta = framePixels * HudScale;

            // Trail under fill; both drawn over the frame art, whose bar interiors are empty.
            var parts = new HudParts
            {
                DamageTrail = CreateBar(frame, "Damage Trail", null, new Color(0.96f, 0.72f, 0.5f), HealthInterior),
                HealthFill = CreateBar(frame, "Health Fill", HudHealthFillPath, Color.white, HealthInterior),
                WaveFill = CreateBar(frame, "Wave Fill", HudWaveFillPath, Color.white, WaveInterior),
            };

            var frameImage = new GameObject("Frame Art", typeof(RectTransform));
            frameImage.transform.SetParent(frame, false);
            Stretch((RectTransform)frameImage.transform);
            var image = frameImage.AddComponent<Image>();
            image.sprite = frameSprite;
            image.raycastTarget = false;
            frameImage.transform.SetAsFirstSibling();

            // Star + kill count under the badge, like "★ x24" in the reference.
            var starObject = new GameObject("Kill Star", typeof(RectTransform));
            starObject.transform.SetParent(hud, false);
            var star = (RectTransform)starObject.transform;
            star.anchorMin = star.anchorMax = star.pivot = new Vector2(0f, 1f);
            star.anchoredPosition = new Vector2(9f, -8f - frame.sizeDelta.y - 3f);
            star.sizeDelta = new Vector2(14f, 14f);
            var starImage = starObject.AddComponent<Image>();
            starImage.sprite = EditorBuildUtility.LoadSprite(HudStarPath);
            starImage.preserveAspect = true;
            starImage.raycastTarget = false;

            parts.Kills = CreateText(hud, "Kills", "x0", 8, Vector2.zero, new Vector2(80f, 12f));
            var kills = (RectTransform)parts.Kills.transform;
            kills.anchorMin = kills.anchorMax = kills.pivot = new Vector2(0f, 1f);
            kills.anchoredPosition = new Vector2(26f, star.anchoredPosition.y - 3f);
            parts.Kills.alignment = TextAnchor.UpperLeft;
            return parts;
        }

        private static RectTransform CreateBar(RectTransform frame, string name, string spritePath, Color color, Rect pixels)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(frame, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            // Scale from the left edge as the bar empties.
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = pixels.size * HudScale;
            rect.anchoredPosition = new Vector2(pixels.x, -(pixels.y + pixels.height * 0.5f)) * HudScale;

            var image = go.AddComponent<Image>();
            image.sprite = spritePath != null ? EditorBuildUtility.LoadSprite(spritePath) : null;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------ background

        internal static void ApplyBackground()
        {
            Sprite sprite = EditorBuildUtility.LoadSprite(BackgroundPath);
            Camera camera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (sprite == null || camera == null)
            {
                Debug.LogWarning("[Theme] Background image or camera missing; background left unchanged.");
                return;
            }

            GameObject root = GameObject.Find("Background") ?? new GameObject("Background");
            Transform previous = root.transform.Find(SkyName);
            if (previous != null)
            {
                Object.DestroyImmediate(previous.gameObject);
            }

            // Keep the old GothicVania layers, just hidden, so they can be switched back on.
            foreach (Transform child in root.transform)
            {
                child.gameObject.SetActive(false);
            }

            // Centre the painting on the middle of the camera's travel, so with a high parallax
            // factor it drifts only slightly and its edges stay off screen.
            float middleX = 38f;
            if (camera.TryGetComponent(out CameraFollow2D follow))
            {
                Rect bounds = new SerializedObject(follow).FindProperty("bounds").rectValue;
                if (bounds.width > 0f)
                {
                    middleX = bounds.center.x;
                }
            }

            var go = new GameObject(SkyName);
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(middleX * (1f - BackgroundParallax),
                camera.transform.position.y + BackgroundAboveCamera, 0f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            // Neighbouring copies only show on very wide screens.
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.tileMode = SpriteTileMode.Continuous;
            renderer.size = new Vector2(sprite.bounds.size.x * 3f, sprite.bounds.size.y);
            renderer.sortingOrder = -100;
            // Unlit: the painting already has its own lighting; slightly dimmed so the level reads in front.
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterialPath);
            if (unlit != null)
            {
                renderer.sharedMaterial = unlit;
            }

            renderer.color = new Color(0.82f, 0.82f, 0.88f);

            var parallax = go.AddComponent<ParallaxLayer>();
            var so = new SerializedObject(parallax);
            so.FindProperty("parallaxFactor").floatValue = BackgroundParallax;
            so.FindProperty("cameraTransform").objectReferenceValue = camera.transform;
            so.FindProperty("repeat").boolValue = false;
            so.FindProperty("verticalFactor").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();

            camera.backgroundColor = new Color(0.2f, 0.22f, 0.3f);
            EditorUtility.SetDirty(camera);
        }

        // ----------------------------------------------------------------- music

        private const string MenuMusicPath = "Assets/Audio/Music/Winter_Beneath_The_Gears.mp3";
        internal const string GameMusicPath = "Assets/Audio/Music/The_Iron_Stillness.mp3";
        private const string PauseMusicPath = "Assets/Audio/Music/The_Empty_Terminal.mp3";

        /// <summary>Menu theme on the title screen, the game theme once play starts.</summary>
        internal static void ApplyMenuMusic()
        {
            AudioClip menuClip = ImportMusic(MenuMusicPath);
            AudioClip gameClip = ImportMusic(GameMusicPath);
            AudioClip pauseClip = ImportMusic(PauseMusicPath);

            AudioSource source = null;
            foreach (AudioSource candidate in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (candidate.name == "Music")
                {
                    source = candidate;
                    break;
                }
            }

            if (source == null)
            {
                source = new GameObject("Music").AddComponent<AudioSource>();
            }

            source.clip = menuClip;
            source.loop = true;
            source.playOnAwake = false;
            MusicPlayer player = source.GetComponent<MusicPlayer>();
            if (player == null)
            {
                player = source.gameObject.AddComponent<MusicPlayer>();
            }

            var so = new SerializedObject(player);
            so.FindProperty("menuClip").objectReferenceValue = menuClip;
            so.FindProperty("gameClip").objectReferenceValue = gameClip;
            so.FindProperty("pauseClip").objectReferenceValue = pauseClip;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(source);
        }

        internal static AudioClip ImportMusic(string path)
        {
            if (AssetImporter.GetAtPath(path) == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetImporter.GetAtPath(path) is AudioImporter importer)
            {
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                if (settings.loadType != AudioClipLoadType.Streaming)
                {
                    settings.loadType = AudioClipLoadType.Streaming;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
            }

            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
            {
                Debug.LogWarning($"[Theme] Missing music: {path}");
            }

            return clip;
        }

        // ----------------------------------------------------------------- menus

        internal static void ApplyMenus(GameScreensUI screens)
        {
            Transform canvas = screens.transform;
            EnsureEventSystem(canvas);
            ApplyMenuMusic();
            Transform title = canvas.Find("Title Screen");
            if (title != null)
            {
                RestyleTitle(title, screens);
            }

            // Every other text on the canvas: same font and look, sizes snapped to the font's 8 px grid.
            foreach (Text text in canvas.GetComponentsInChildren<Text>(true))
            {
                if (text.font != LoadFont())
                {
                    Style(text, text.fontSize >= 18 ? 16 : 8);
                }

                text.text = text.name switch
                {
                    "Paused" => "DURAKLATILDI",
                    "Hint" when text.transform.parent.name == "Pause Screen" => "DEVAM: ESC",
                    "Hint" => "TEKRAR OYNA: ENTER",
                    _ => text.text
                };
            }
        }

        private static void RestyleTitle(Transform title, GameScreensUI screens)
        {
            if (title.TryGetComponent(out Image dim))
            {
                // The painting covers the whole screen; black only shows if it ever fails to load.
                dim.color = Color.black;
            }

            // The GothicVania logo and "press enter" images are replaced by the owner's painting.
            foreach (string oldImage in new[] { "Logo", "Press Enter" })
            {
                Transform t = title.Find(oldImage);
                if (t != null)
                {
                    t.gameObject.SetActive(false);
                }
            }

            foreach (string generated in new[] { TitleStarName, TitleTextName, PromptName, TitleArtName })
            {
                Transform t = title.Find(generated);
                if (t != null)
                {
                    Object.DestroyImmediate(t.gameObject);
                }
            }

            // The painting (logo, heroes, Komutan, menu frame) fills the screen, cropped to fit if the
            // screen is not 16:9; everything of the menu is placed on it in its own pixels.
            var artObject = new GameObject(TitleArtName, typeof(RectTransform));
            artObject.transform.SetParent(title, false);
            artObject.transform.SetAsFirstSibling();
            var art = (RectTransform)artObject.transform;
            art.anchorMin = art.anchorMax = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(TitleArtWidth, TitleArtHeight);
            var artImage = artObject.AddComponent<Image>();
            artImage.sprite = EditorBuildUtility.LoadSprite(TitleArtPath);
            artImage.raycastTarget = false;
            var fitter = artObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = TitleArtWidth / TitleArtHeight;

            // The painting already says what the keys do; the blinking prompt stays, empty.
            Text prompt = CreateText(title, PromptName, string.Empty, 8, new Vector2(0f, 32f), new Vector2(420f, 12f));

            // Rebuilt every run: put the controls text back on the title before the old panel goes.
            Transform oldSettings = title.Find(SettingsName);
            Transform controls = title.Find("Controls") ?? (oldSettings != null ? oldSettings.Find("Controls") : null);
            if (controls != null)
            {
                controls.SetParent(title, false);
                controls.gameObject.SetActive(true);
            }

            foreach (string generated in new[] { MainMenuName, SettingsName })
            {
                Transform t = title.Find(generated);
                if (t != null)
                {
                    Object.DestroyImmediate(t.gameObject);
                }
            }

            // Main menu buttons: the painted words themselves (OYUNA BAŞLA, BÖLÜM SEÇİMİ, AYARLAR,
            // ÇIKIŞ) on the painted frame; the red star marks the selected one.
            RectTransform menu = CreateGroup(art, MainMenuName);
            Button play = CreateArtButton(menu, "Play Button", 0);
            Button levels = CreateArtButton(menu, "Level Select Button", 1);
            Button settings = CreateArtButton(menu, "Settings Button", 2);
            Button quit = CreateArtButton(menu, "Quit Button", 3);
            LinkVertically(play, levels, settings, quit);
            var starObject = new GameObject("Menu Star", typeof(RectTransform));
            starObject.transform.SetParent(menu, false);
            PlaceOnArt((RectTransform)starObject.transform, MenuStarBox);
            var starImage = starObject.AddComponent<Image>();
            starImage.sprite = EditorBuildUtility.LoadSprite(MenuStarPath);
            starImage.raycastTarget = false;
            var marker = menu.gameObject.AddComponent<MenuSelectionMarker>();
            var markerSo = new SerializedObject(marker);
            markerSo.FindProperty("marker").objectReferenceValue = starObject.transform;
            SerializedProperty markerButtons = markerSo.FindProperty("buttons");
            Button[] all = { play, levels, settings, quit };
            markerButtons.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++) markerButtons.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            markerSo.ApplyModifiedPropertiesWithoutUndo();
            LevelSelectScreen levelSelect = LevelSelectBuilder.Create(screens.transform);

            // Settings: volume and the controls list.
            RectTransform panel = CreateGroup(title, SettingsName);
            // Darkens the painting behind the settings so the small text stays readable.
            var shade = panel.gameObject.AddComponent<Image>();
            shade.color = new Color(0.03f, 0.04f, 0.07f, 0.9f);
            CreateText(panel, "Settings Title", "AYARLAR", 16, new Vector2(0f, 30f), new Vector2(420f, 20f));
            Button volumeDown = CreateButton(panel, "Volume Down", "◀", new Vector2(-72f, 6f), 24f);
            Text volumeLabel = CreateText(panel, "Volume Label", "SES: %100", 8, new Vector2(0f, 6f), new Vector2(110f, 14f));
            Button volumeUp = CreateButton(panel, "Volume Up", "▶", new Vector2(72f, 6f), 24f);
            if (controls != null)
            {
                controls.SetParent(panel, false);
            }

            SetText(panel, "Controls", ControlsHelp, new Vector2(0f, -28f));
            Button close = CreateButton(panel, "Close Button", "KAPAT", new Vector2(0f, -60f), 140f);
            volumeDown.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = volumeUp, selectOnDown = close };
            volumeUp.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = volumeDown, selectOnDown = close };
            close.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = volumeUp };
            panel.gameObject.SetActive(false);

            // No art credit line on the title screen (owner's wish); the credits are in CREDITS.md.
            Transform credits = title.Find("Credits");
            if (credits != null)
            {
                Object.DestroyImmediate(credits.gameObject);
            }

            var so = new SerializedObject(screens);
            so.FindProperty("blinkingPrompt").objectReferenceValue = prompt.gameObject;
            so.FindProperty("mainMenu").objectReferenceValue = menu.gameObject;
            so.FindProperty("settingsPanel").objectReferenceValue = panel.gameObject;
            so.FindProperty("playButton").objectReferenceValue = play;
            so.FindProperty("levelSelectButton").objectReferenceValue = levels;
            so.FindProperty("levelSelect").objectReferenceValue = levelSelect;
            so.FindProperty("settingsButton").objectReferenceValue = settings;
            so.FindProperty("quitButton").objectReferenceValue = quit;
            so.FindProperty("closeSettingsButton").objectReferenceValue = close;
            so.FindProperty("volumeDownButton").objectReferenceValue = volumeDown;
            so.FindProperty("volumeUpButton").objectReferenceValue = volumeUp;
            so.FindProperty("volumeLabel").objectReferenceValue = volumeLabel;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void PlaceOnArt(RectTransform rect, Rect pixels)
        {
            rect.anchorMin = new Vector2(pixels.xMin / TitleArtWidth, 1f - pixels.yMax / TitleArtHeight);
            rect.anchorMax = new Vector2(pixels.xMax / TitleArtWidth, 1f - pixels.yMin / TitleArtHeight);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>A menu word cut from the painting: dimmed normally, full brightness when selected.</summary>
        private static Button CreateArtButton(Transform parent, string name, int index)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            PlaceOnArt((RectTransform)go.transform, MenuLabelBoxes[index]);
            var image = go.AddComponent<Image>();
            image.sprite = EditorBuildUtility.LoadSprite(MenuLabelPath(index));
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.68f, 0.66f, 0.62f);
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(1f, 0.55f, 0.48f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        private static RectTransform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>A text-only button: the label turns red when hovered or selected.</summary>
        private static Button CreateButton(Transform parent, string name, string label, Vector2 position, float width)
        {
            Text text = CreateText(parent, name, label, 8, position, new Vector2(width, 16f));
            text.raycastTarget = true;
            var button = text.gameObject.AddComponent<Button>();
            button.targetGraphic = text;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = ButtonHighlight;
            colors.selectedColor = ButtonHighlight;
            colors.pressedColor = new Color(0.7f, 0.29f, 0.25f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            return button;
        }

        private static void LinkVertically(params Button[] buttons)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? buttons[i - 1] : buttons[buttons.Length - 1],
                    selectOnDown = i < buttons.Length - 1 ? buttons[i + 1] : buttons[0]
                };
            }
        }

        /// <summary>Buttons need a raycaster on the canvas and an event system using the new Input System.</summary>
        private static void EnsureEventSystem(Transform canvas)
        {
            if (!canvas.TryGetComponent(out GraphicRaycaster _))
            {
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            }

            if (Object.FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
            {
                var go = new GameObject("EventSystem");
                go.AddComponent<EventSystem>();
                go.AddComponent<InputSystemUIInputModule>();
            }
        }

        /// <summary>The controls list on the settings screen.</summary>
        private const string ControlsHelp =
            "A/D ← →  YÜRÜ     SHIFT (BASILI)  KOŞ\n" +
            "SPACE/W  ZIPLA     L  YUVARLAN\n" +
            "J/SOL TIK  SALDIR     K  KALKAN\n" +
            "W/S  TIRMAN     S+SPACE  AŞAĞI ATLA\n" +
            "U (BASILI)  TÜFEKLE ATEŞ     ESC  DURAKLAT";

        /// <summary>True when the saved Town scene's controls list mentions running (Shift).</summary>
        internal static bool IsControlsHelpUpToDate()
        {
            return !File.Exists(TownLevelBuilder.ScenePath)
                   || File.ReadAllText(TownLevelBuilder.ScenePath).Contains("SHIFT");
        }

        /// <summary>Only rewrites the controls list in the Town scene (no full setup, so the other
        /// levels are not rebuilt); the caller saves open scenes first.</summary>
        internal static void UpdateControlsHelp()
        {
            string previousScene = EditorSceneManager.GetActiveScene().path;
            if (previousScene != TownLevelBuilder.ScenePath)
            {
                EditorSceneManager.OpenScene(TownLevelBuilder.ScenePath);
            }

            GameScreensUI screens = Object.FindFirstObjectByType<GameScreensUI>(FindObjectsInactive.Include);
            foreach (Text text in screens != null ? screens.GetComponentsInChildren<Text>(true) : new Text[0])
            {
                if (text.name != "Controls") continue;
                text.text = ControlsHelp;
                EditorUtility.SetDirty(text);
                EditorSceneManager.MarkSceneDirty(text.gameObject.scene);
                EditorSceneManager.SaveScene(text.gameObject.scene);
                Debug.Log("[Setup] Controls list updated: Shift runs.");
                break;
            }

            if (!string.IsNullOrEmpty(previousScene) && previousScene != TownLevelBuilder.ScenePath)
            {
                EditorSceneManager.OpenScene(previousScene);
            }
        }

        private static void SetText(Transform parent, string name, string content, Vector2 position)
        {
            Transform t = parent.Find(name);
            if (t == null || !t.TryGetComponent(out Text text))
            {
                return;
            }

            text.text = content;
            Style(text, 8);
            var rect = (RectTransform)t;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(420f, 40f);
        }
    }
}
