using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.CameraSystem;
using DarkFantasy.Core;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Inside the Level 4 bunker (the owner's painting): the hero comes in through the big open
    /// blast door on the left, walks the concrete floor and the grated walkway, and up the ramp onto
    /// the raised deck on the right. The door takes him back out to the bunker gate. Artun stands on
    /// the walkway and talks to him (E). After that talk the little ladder off the walkway takes him
    /// down onto the snow under it, where an ammo crate (E) gives the rifle 20 rounds. No soldiers yet.
    /// </summary>
    internal static class Level4InteriorBuilder
    {
        internal const string SceneName = "Level4Interior";
        internal const string ScenePath = "Assets/Scenes/" + SceneName + ".unity";

        private const string MapPath = "Assets/Art/Level4/InteriorBackground.png";
        private const string RampMaterialPath = "Assets/Art/Level4/RampGrip.physicsMaterial2D";

        // 1: the bunker hall: floor, walkway, ramp and raised deck; in and out by the blast door.
        // 2: Artun (the owner's character art) stands on the walkway; E talks to him.
        // 3: his new lines (owner's wish), in the pixel font copy with a proper capital İ.
        // 4: the snow under the walkway: the ladder down (open after talking to Artun), the ammo crate.
        // 5: the door up on the right of the deck: E: YUKARI ÇIK, open after the talk and the crate.
        // 6: that door goes up to the upper floor (Level4Upper) and he comes back out of it; the
        //    blast door only brings him in when he comes from the yard.
        private const int BuildVersion = 6;
        private static string VersionKey => "DarkFantasy.Level4InteriorVersion." + Application.dataPath;
        private static string Stamp => CombatSetupBuilder.SetupVersion + "." + BuildVersion;

        // The painting is 2720x1530; its top 225 rows (ceiling, where a HUD was painted) are cut off,
        // leaving 2720x1305. The hero (2.9 units) should be about 210 px tall in it (a barrel is ~95 px),
        // so the map is drawn 1305 / 210 * 2.9 = 18 units tall and the camera shows its full height.
        private const float MapPixelHeight = 1305f;
        private const float MapPixelWidth = 2720f;
        private const float CropTop = 225f;
        private const float HeroPixelHeight = 210f;
        private const float HeroUnits = 2.9f;
        private const float MapHeight = MapPixelHeight / HeroPixelHeight * HeroUnits;

        // Map pixels below are in the uncropped painting (as measured); PY converts them.
        // Feet on the concrete floor and the grated walkway.
        private const float FloorPixelY = 1250f;
        // The ramp runs from (RampStartX, floor) up to (RampEndX, DeckPixelY), then the raised deck.
        private const float RampStartPixelX = 1700f;
        private const float RampEndPixelX = 2040f;
        private const float DeckPixelY = 1170f;
        // The walls: left of the blast door's frame and the right edge.
        private const float LeftWallPixelX = 150f;
        private const float RightWallPixelX = 2700f;
        // The open blast door on the left: left, top, right, bottom.
        private static readonly Rect DoorPixels = Rect.MinMaxRect(190f, 575f, 455f, 1167f);
        private const float PlayerStartPixelX = 600f;

        // Under the walkway, ramp and deck: the snow, from the concrete floor's edge to the right wall.
        // The walkway, ramp and deck are one-way platforms over it (he passes them from below).
        private const float LowerPixelY = 1440f;
        private const float ConcreteEdgePixelX = 860f;
        private const float PlatformThickness = 0.3f;
        // The little ladder off the front of the walkway (centre x), from the snow to the walkway.
        private const float LadderPixelX = 1592f;
        // The ammo crate on the snow under the ramp: centre x, foot y, lid y.
        private const float ChestPixelX = 1856f;
        private const float ChestFootPixelY = 1450f;
        private const float ChestLidPixelY = 1335f;
        private const int ChestRounds = 20;
        internal const string AmmoPackPath = "Assets/Art/Level4/AmmoPack.png";
        // Opening the ladder and the crate counts for the visit of the bunker and its yard.
        // The door at the back of the deck, on the right (its open doorway): left, top, right, bottom.
        // It leads upstairs, where Artun says the soldiers gather; that floor is not made yet.
        private static readonly Rect UpperDoorPixels = Rect.MinMaxRect(2517f, 882f, 2635f, 1090f);
        private const string TalkedKey = "Level4.TalkedToArtun";
        private const string CrateKey = "Level4.AmmoCrate";
        private static readonly string[] VisitScenes = { Level4Builder.SceneName, SceneName, Level4UpperBuilder.SceneName };

        // Artun: his picture (cut from the owner's art, 520 px body like the hero's frames, drawn at
        // the hero's pixels per unit so they are the same height), standing on the walkway.
        private const string ArtunPath = "Assets/Art/Level4/Artun.png";
        private const float ArtunPixelX = 1200f;
        private const float ArtunPixelsPerUnit = 181f;
        // What he says, one bubble each. Drawn in KizilKisPixel (Press Start 2P with a full-height
        // capital İ; the original draws İ like a small i), so these lines may use İ.
        private static readonly string[] ArtunLines =
        {
            "BU SIĞINAKTA HAPSOLDUM.",
            "ASKERLER YUKARIDA TOPLANIYOR.",
            "ŞURADAKİ SANDIKTA MERMİ BULABİLİRSİN.",
            "ARKANI KOLLA, DOSTUM.",
        };
        internal const string DialogueFontPath = "Assets/Art/Fonts/KizilKisPixel-Regular.ttf";

        internal static readonly string[] TownOnlyRoots =
        {
            "Background", "Lamp Lights", "Level", "Winter Buildings", "Townsfolk", "Props",
            "World Bounds", CombatSetupBuilder.SpawnRootName,
        };

        [MenuItem("Dark Fantasy/Build Level 4 Interior (Bunker Hall)", priority = 7)]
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

        private static float WorldX(float px) => px * MapHeight / MapPixelHeight;
        private static float WorldY(float paintingPy) => MapHeight * (1f - (paintingPy - CropTop) / MapPixelHeight);

        internal static void Build()
        {
            if (!File.Exists(TownLevelBuilder.ScenePath))
            {
                Debug.LogWarning("[Level 4 Interior] The Town scene is missing; build it first.");
                return;
            }

            string previousScene = EditorSceneManager.GetActiveScene().path;
            ThemeBuilder.ImportSprite(MapPath, MapPixelHeight / MapHeight, 4096, SpriteAlignment.BottomLeft);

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

            // No soldiers in the hall (yet).
            foreach (CombatDirector director in Object.FindObjectsByType<CombatDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(director);
            }

            float width = MapHeight * MapPixelWidth / MapPixelHeight;
            float floorY = WorldY(FloorPixelY);

            CreateMap();
            CreateGround(floorY);
            PlacePlayerAndCamera(width, floorY);
            SetStartState();
            CreateDoor();
            Ladder ladder = CreateLadder(floorY);
            CreateArtun(floorY, ladder);
            CreateChest();
            CreateUpperDoor();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettingsAfterLevel4();
            AssetDatabase.SaveAssets();
            EditorPrefs.SetString(VersionKey, Stamp);
            Debug.Log("[Level 4 Interior] Bunker hall built: in through the blast door, floor, ramp and deck.");

            string reopen = !string.IsNullOrEmpty(previousScene) && File.Exists(previousScene) ? previousScene : TownLevelBuilder.ScenePath;
            if (reopen != ScenePath)
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
        }

        private static void CreateMap()
        {
            var go = new GameObject("Bunker Hall");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(MapPath);
            renderer.sortingOrder = -100;
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>(ThemeBuilder.UnlitSpriteMaterialPath);
            if (unlit != null)
            {
                renderer.sharedMaterial = unlit;
            }

            renderer.color = new Color(0.92f, 0.92f, 0.95f);
        }

        private static void CreateGround(float floorY)
        {
            int groundLayer = LayerMask.NameToLayer(GameLayers.GroundName);
            var root = new GameObject("World Bounds");
            float rampStart = WorldX(RampStartPixelX), rampEnd = WorldX(RampEndPixelX);
            float deckY = WorldY(DeckPixelY);
            float left = WorldX(LeftWallPixelX), right = WorldX(RightWallPixelX);
            float edge = WorldX(ConcreteEdgePixelX);
            float lowerY = WorldY(LowerPixelY);
            float bottom = lowerY - 4f;

            // The concrete floor by the blast door: solid down to the snow (a wall for the snow below).
            AddBox(root.transform, "Concrete Floor", new Vector2((left - 1f + edge) / 2f, (floorY + bottom) / 2f), new Vector2(edge - left + 1f, floorY - bottom), groundLayer);
            // The snow under the walkway, the ramp and the deck.
            AddBox(root.transform, "Snow Below", new Vector2((edge + right + 1f) / 2f, lowerY - 2f), new Vector2(right + 1f - edge, 4f), groundLayer);

            // The grated walkway up to the foot of the ramp: a one-way platform.
            GameObject walkway = AddBox(root.transform, "Walkway", new Vector2((edge + rampStart + 0.05f) / 2f, floorY - PlatformThickness / 2f), new Vector2(rampStart + 0.05f - edge, PlatformThickness), groundLayer);
            MakeOneWay(walkway);

            // The ramp and the raised deck: one thin shape, one-way as well. It grips (friction on,
            // winning over the hero's slippery collider) so he does not slide down the ramp.
            var ramp = new GameObject("Ramp And Deck");
            ramp.transform.SetParent(root.transform, false);
            if (groundLayer >= 0) ramp.layer = groundLayer;
            var polygon = ramp.AddComponent<PolygonCollider2D>();
            polygon.points = new[]
            {
                new Vector2(rampStart - 0.05f, floorY),
                new Vector2(rampEnd, deckY),
                new Vector2(right + 1f, deckY),
                new Vector2(right + 1f, deckY - PlatformThickness),
                new Vector2(rampEnd, deckY - PlatformThickness),
                new Vector2(rampStart - 0.05f, floorY - PlatformThickness),
            };
            polygon.sharedMaterial = LoadOrCreateGrip();
            MakeOneWay(ramp);

            AddBox(root.transform, "Left", new Vector2(left - 0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);
            AddBox(root.transform, "Right", new Vector2(right + 0.5f, MapHeight), new Vector2(1f, MapHeight * 3f), groundLayer);
        }

        /// <summary>One-way (stood on from above, passed from below). Unless allowed, down + jump
        /// does not drop through it (downstairs the way down is the ladder).</summary>
        internal static void MakeOneWay(GameObject go, bool canDropThrough = false)
        {
            go.GetComponent<Collider2D>().usedByEffector = true;
            var effector = go.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.surfaceArc = 170f;
            effector.useSideFriction = false;
            effector.useSideBounce = false;
            if (!canDropThrough) go.AddComponent<NoDropThrough>();
        }

        internal static PhysicsMaterial2D LoadOrCreateGrip()
        {
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(RampMaterialPath);
            if (material == null)
            {
                material = new PhysicsMaterial2D("RampGrip");
                AssetDatabase.CreateAsset(material, RampMaterialPath);
            }

            material.friction = 1f;
            material.bounciness = 0f;
            material.frictionCombine = PhysicsMaterialCombine2D.Maximum;
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static GameObject AddBox(Transform parent, string name, Vector2 position, Vector2 size, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            if (layer >= 0) go.layer = layer;
            go.AddComponent<BoxCollider2D>().size = size;
            return go;
        }

        private static void PlacePlayerAndCamera(float width, float floorY)
        {
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            float startX = WorldX(PlayerStartPixelX);
            if (player != null)
            {
                Transform root = player.transform.root;
                root.position = new Vector3(startX, floorY + 0.05f, 0f);
                if (player.GetComponent<PlayerLadder>() == null)
                {
                    player.gameObject.AddComponent<PlayerLadder>();
                }
                EditorUtility.SetDirty(root);
            }

            Camera camera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (camera == null) return;

            if (camera.TryGetComponent(out CameraFollow2D follow))
            {
                var so = new SerializedObject(follow);
                so.FindProperty("bounds").rectValue = new Rect(0f, 0f, width, MapHeight);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // The full height in view (it scrolls a little sideways): a fixed size, no pixel-perfect camera.
            camera.orthographicSize = MapHeight / 2f;
            if (camera.TryGetComponent(out UnityEngine.Rendering.Universal.PixelPerfectCamera pixelPerfect))
            {
                Object.DestroyImmediate(pixelPerfect);
            }

            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * 16f / 9f;
            camera.transform.position = new Vector3(Mathf.Max(startX, halfWidth), halfHeight, -10f);
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.15f);
            EditorUtility.SetDirty(camera);
        }

        private static void SetStartState()
        {
            GameManager manager = Object.FindFirstObjectByType<GameManager>();
            if (manager == null) return;
            var so = new SerializedObject(manager);
            so.FindProperty("initialState").enumValueIndex = (int)GameState.Playing;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The open blast door: he comes in by it, and E in front of it takes him back out
        /// to the bunker gate in Level 4.</summary>
        private static void CreateDoor()
        {
            float left = WorldX(DoorPixels.xMin), right = WorldX(DoorPixels.xMax);
            float top = WorldY(DoorPixels.yMin), bottom = WorldY(DoorPixels.yMax);
            var go = new GameObject("Blast Door");
            LevelDoor door = go.AddComponent<LevelDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("door").rectValue = new Rect(left, bottom, right - left, top - bottom);
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.FindProperty("usable").boolValue = true;
            so.FindProperty("startsOpen").boolValue = true;
            so.FindProperty("nextScene").stringValue = Level4Builder.SceneName;
            so.FindProperty("openMessage").stringValue = string.Empty;
            so.FindProperty("useHint").stringValue = "E: DIŞARI ÇIK";
            so.FindProperty("useRange").floatValue = 1.8f;
            // Coming in from the yard he steps out of it to where he was placed.
            so.FindProperty("returnFrom").stringValue = Level4Builder.SceneName;
            so.FindProperty("returnStopOffset").floatValue = WorldX(PlayerStartPixelX) - WorldX(DoorPixels.center.x);
            so.FindProperty("sizeAtDoor").floatValue = 0.9f;
            so.FindProperty("walkInTime").floatValue = 0.9f;
            // The door is painted standing open on the snow outside: no dark doorway over it.
            so.FindProperty("insideColor").colorValue = new Color(0f, 0f, 0f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The painted ladder off the walkway: closed (the component off) until Artun has been
        /// talked to.</summary>
        private static Ladder CreateLadder(float floorY)
        {
            var go = new GameObject("Walkway Ladder");
            float bottom = WorldY(LowerPixelY);
            go.transform.position = new Vector3(WorldX(LadderPixelX), bottom, 0f);
            Ladder ladder = go.AddComponent<Ladder>();
            var so = new SerializedObject(ladder);
            // A little over the snow: he lets go of it as his feet come down onto the snow.
            so.FindProperty("bottomY").floatValue = bottom + 0.08f;
            so.FindProperty("topY").floatValue = floorY;
            so.FindProperty("grabRange").floatValue = 0.7f;
            so.ApplyModifiedPropertiesWithoutUndo();
            ladder.enabled = false;
            return ladder;
        }

        private static void CreateChest()
        {
            float foot = WorldY(ChestFootPixelY);
            // The pack about 1.8 units wide (the crate is about 2.6).
            ThemeBuilder.ImportSprite(AmmoPackPath, 256f / 1.8f, 512, SpriteAlignment.Center);
            var go = new GameObject("Ammo Crate");
            go.transform.position = new Vector3(WorldX(ChestPixelX), foot, 0f);
            AmmoChest chest = go.AddComponent<AmmoChest>();
            var so = new SerializedObject(chest);
            so.FindProperty("rounds").intValue = ChestRounds;
            so.FindProperty("pack").objectReferenceValue = EditorBuildUtility.LoadSprite(AmmoPackPath);
            so.FindProperty("lidHeight").floatValue = WorldY(ChestLidPixelY) - foot;
            so.FindProperty("useRange").floatValue = 1.7f;
            Font font = AssetDatabase.LoadAssetAtPath<Font>(DialogueFontPath);
            so.FindProperty("font").objectReferenceValue = font != null ? font : ThemeBuilder.LoadFont();
            so.FindProperty("rememberKey").stringValue = CrateKey;
            SetStrings(so.FindProperty("rememberIn"), VisitScenes);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The door up: once Artun has been talked to and the ammo crate opened, standing in
        /// front of it shows "E: YUKARI ÇIK" and E takes him through it.</summary>
        private static void CreateUpperDoor()
        {
            float left = WorldX(UpperDoorPixels.xMin), right = WorldX(UpperDoorPixels.xMax);
            float top = WorldY(UpperDoorPixels.yMin), bottom = WorldY(UpperDoorPixels.yMax);
            var go = new GameObject("Upper Door");
            LevelDoor door = go.AddComponent<LevelDoor>();
            var so = new SerializedObject(door);
            so.FindProperty("door").rectValue = new Rect(left, bottom, right - left, top - bottom);
            so.FindProperty("font").objectReferenceValue = ThemeBuilder.LoadFont();
            so.FindProperty("usable").boolValue = true;
            so.FindProperty("nextScene").stringValue = Level4UpperBuilder.SceneName;
            // Back down from the upper floor he comes out of it, onto the deck left of it.
            so.FindProperty("returnFrom").stringValue = Level4UpperBuilder.SceneName;
            so.FindProperty("returnStopOffset").floatValue = -1.3f;
            so.FindProperty("returnRaise").floatValue = WorldY(DeckPixelY) - WorldY(FloorPixelY);
            so.FindProperty("openMessage").stringValue = string.Empty;
            so.FindProperty("useHint").stringValue = "E: YUKARI ÇIK";
            so.FindProperty("lockedHint").stringValue = string.Empty;
            so.FindProperty("useRange").floatValue = 1.3f;
            so.FindProperty("reachBelow").floatValue = 1.5f;
            so.FindProperty("sizeAtDoor").floatValue = 0.8f;
            so.FindProperty("walkInTime").floatValue = 0.9f;
            // Painted with its doorway already open and dark.
            so.FindProperty("insideColor").colorValue = new Color(0f, 0f, 0f, 0f);
            SetStrings(so.FindProperty("opensWithFlags"), new[] { TalkedKey, CrateKey });
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetStrings(SerializedProperty list, string[] values)
        {
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                list.GetArrayElementAtIndex(i).stringValue = values[i];
            }
        }

        private static void CreateArtun(float floorY, Ladder ladder)
        {
            ThemeBuilder.ImportSprite(ArtunPath, ArtunPixelsPerUnit, 1024, SpriteAlignment.BottomCenter);
            var go = new GameObject("Artun");
            go.transform.position = new Vector3(WorldX(ArtunPixelX), floorY, 0f);

            var picture = new GameObject("Figure");
            picture.transform.SetParent(go.transform, false);
            var renderer = picture.AddComponent<SpriteRenderer>();
            renderer.sprite = EditorBuildUtility.LoadSprite(ArtunPath);
            // Behind the hero (10) and the rifle on his back (7), in front of the hall.
            renderer.sortingOrder = 5;

            NpcDialogue talk = go.AddComponent<NpcDialogue>();
            var so = new SerializedObject(talk);
            so.FindProperty("figure").objectReferenceValue = renderer;
            Font dialogueFont = AssetDatabase.LoadAssetAtPath<Font>(DialogueFontPath);
            so.FindProperty("font").objectReferenceValue = dialogueFont != null ? dialogueFont : ThemeBuilder.LoadFont();
            so.FindProperty("headHeight").floatValue = 3.1f;
            SetStrings(so.FindProperty("lines"), ArtunLines);
            // Talking to him opens the ladder down (for the rest of the visit).
            SerializedProperty unlock = so.FindProperty("enableAfterTalk");
            unlock.arraySize = 1;
            unlock.GetArrayElementAtIndex(0).objectReferenceValue = ladder;
            so.FindProperty("rememberKey").stringValue = TalkedKey;
            SetStrings(so.FindProperty("rememberIn"), VisitScenes);

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToBuildSettingsAfterLevel4()
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            int previous = scenes.FindIndex(s => s.path == Level4Builder.ScenePath);
            scenes.Insert(previous >= 0 ? previous + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
