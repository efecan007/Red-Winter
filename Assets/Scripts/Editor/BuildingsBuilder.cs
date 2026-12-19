using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Replaces the GothicVania houses on the street with the Soviet winter buildings
    /// (apartment block, factory, railway station, grocery). The two tile houses are cleared
    /// from the tilemap together with their balcony platforms, the three house sprites are
    /// hidden, and the new buildings are placed as decoration standing on the street.
    /// The street, the wooden scaffold platform and every other prop are left alone.
    /// </summary>
    internal static class BuildingsBuilder
    {
        private const string Folder = "Assets/Art/Buildings";
        private const string RootName = "Winter Buildings";
        private const string StreetTilePath = "Assets/Art/Generated/Tiles/tile_317.asset";

        // All four come from one sheet, so one scale keeps their relative sizes.
        private const float PixelsPerUnit = 80f;
        // The street surface is at y = 2; sink the snowy base slightly into it.
        private const float StreetY = 2f - 0.12f;

        // Scale on top of PixelsPerUnit. The station grows less so its star stays on screen
        // (the camera shows up to y = 14 while the player is on the street).
        private static readonly (string file, float x, float scale)[] Buildings =
        {
            ("Apartment", 7.5f, 1.2f),
            ("Factory", 28.5f, 1.2f),
            ("Station", 47.5f, 1.05f),
            ("Grocery", 66.5f, 1.2f),
        };

        // Map columns (Tiled coordinates, row 0 at the top) of the two tile houses.
        private static readonly (int from, int to)[] TileHouseColumns = { (2, 12), (60, 74) };
        private const int FirstHouseRow = 1;
        private const int StreetRow = 14;
        private const int MapRows = 17;

        internal static void ImportAssets()
        {
            foreach ((string file, float _, float _) in Buildings)
            {
                ThemeBuilder.ImportSprite($"{Folder}/{file}.png", PixelsPerUnit, 2048, SpriteAlignment.BottomCenter);
            }
        }

        internal const string SceneMarker = "m_Name: " + RootName;

        internal static void ApplyToOpenScene()
        {
            foreach ((string file, float _, float _) in Buildings)
            {
                if (EditorBuildUtility.LoadSprite($"{Folder}/{file}.png") == null)
                {
                    Debug.LogWarning($"[Buildings] {Folder}/{file}.png is missing; the old houses are kept for now.");
                    return;
                }
            }

            ClearTileHouses();
            HideSpriteHouses();
            PlaceBuildings();
            ScaleOldProps();
        }

        // The GothicVania props (wagon, lamps, barrels, crates, well, sign) were drawn for the old,
        // taller houses; next to the new buildings they look oversized.
        private const float PropScale = 0.6f;

        private static void ScaleOldProps()
        {
            GameObject props = GameObject.Find("Props");
            if (props == null)
            {
                return;
            }

            foreach (Transform prop in props.transform)
            {
                if (prop.name.StartsWith("house") || !prop.TryGetComponent(out SpriteRenderer renderer) || renderer.sprite == null)
                {
                    continue;
                }

                // Set an absolute scale (safe to run again) and keep the bottom centre where it was,
                // so everything still stands on the street.
                Bounds before = renderer.bounds;
                prop.localScale = new Vector3(PropScale, PropScale, 1f);
                Bounds after = renderer.bounds;
                prop.position += new Vector3(before.center.x - after.center.x, before.min.y - after.min.y, 0f);
                EditorUtility.SetDirty(prop);
            }

            // Lamp glows: move each to the head of the nearest lamp, shrunk with it.
            GameObject lights = GameObject.Find("Lamp Lights");
            if (lights == null)
            {
                return;
            }

            foreach (Transform lightTransform in lights.transform)
            {
                SpriteRenderer nearest = null;
                foreach (Transform prop in props.transform)
                {
                    if (prop.name == "street-lamp" && prop.TryGetComponent(out SpriteRenderer lamp)
                        && (nearest == null || Mathf.Abs(lamp.bounds.center.x - lightTransform.position.x)
                            < Mathf.Abs(nearest.bounds.center.x - lightTransform.position.x)))
                    {
                        nearest = lamp;
                    }
                }

                if (nearest == null)
                {
                    continue;
                }

                Bounds bounds = nearest.bounds;
                lightTransform.position = new Vector3(bounds.center.x, bounds.max.y - 0.8f * PropScale, 0f);
                if (lightTransform.TryGetComponent(out Light2D light))
                {
                    light.pointLightOuterRadius = 6f * 0.75f;
                    EditorUtility.SetDirty(light);
                }
            }
        }

        private static void ClearTileHouses()
        {
            Tilemap tiles = FindTilemap("Level/Tiles");
            Tilemap collision = FindTilemap("Level/Collision");
            if (tiles == null)
            {
                Debug.LogWarning("[Buildings] Level/Tiles tilemap not found; old houses were not removed.");
                return;
            }

            var street = AssetDatabase.LoadAssetAtPath<TileBase>(StreetTilePath);
            foreach ((int from, int to) in TileHouseColumns)
            {
                for (int col = from; col <= to; col++)
                {
                    for (int row = FirstHouseRow; row < StreetRow; row++)
                    {
                        var cell = new Vector3Int(col, MapRows - 1 - row, 0);
                        tiles.SetTile(cell, null);
                        // The houses' balconies were platforms; they would float in the air now.
                        if (collision != null)
                        {
                            collision.SetTile(cell, null);
                        }
                    }

                    // The house fronts reached down into the street's top row: plain pavement instead.
                    if (street != null)
                    {
                        tiles.SetTile(new Vector3Int(col, MapRows - 1 - StreetRow, 0), street);
                    }
                }
            }

            EditorUtility.SetDirty(tiles);
            if (collision != null)
            {
                EditorUtility.SetDirty(collision);
            }
        }

        private static Tilemap FindTilemap(string path)
        {
            GameObject go = GameObject.Find(path);
            return go != null ? go.GetComponent<Tilemap>() : null;
        }

        private static void HideSpriteHouses()
        {
            GameObject props = GameObject.Find("Props");
            if (props == null)
            {
                return;
            }

            foreach (Transform child in props.transform)
            {
                if (child.name.StartsWith("house"))
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private static void PlaceBuildings()
        {
            GameObject old = GameObject.Find(RootName);
            if (old != null)
            {
                Object.DestroyImmediate(old);
            }

            var root = new GameObject(RootName);
            foreach ((string file, float x, float scale) in Buildings)
            {
                Sprite sprite = EditorBuildUtility.LoadSprite($"{Folder}/{file}.png");
                if (sprite == null)
                {
                    Debug.LogWarning($"[Buildings] Missing {Folder}/{file}.png");
                    continue;
                }

                var go = new GameObject(file);
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(x, StreetY, 0f);
                go.transform.localScale = new Vector3(scale, scale, 1f);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                // Same slot the old houses used: in front of the tiles, behind props and characters.
                renderer.sortingOrder = -6;

                if (file == "Station")
                {
                    AddStarGlow(go.transform, sprite);
                }
            }
        }

        private static void AddStarGlow(Transform station, Sprite sprite)
        {
            // The red star sits on the spire, at the very top of the image.
            var go = new GameObject("Star Glow");
            go.transform.SetParent(station, false);
            go.transform.localPosition = new Vector3(0f, sprite.bounds.size.y - 0.4f, 0f);
            Light2D light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = new Color(1f, 0.25f, 0.2f);
            light.intensity = 1.4f;
            light.pointLightInnerRadius = 0.2f;
            light.pointLightOuterRadius = 2.2f;
        }
    }
}
