using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Environment
{
    /// <summary>Small things drawn in the world by code: hint texts over the hero, marker arrows, glows.</summary>
    public static class WorldUi
    {
        private static Sprite _white, _soft, _triangle;

        public static Text MakeText(Transform parent, string name, float size, Color color, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 60;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(1200f, 120f);
            rect.localScale = Vector3.one * 0.006f * size;

            var textObject = new GameObject("Text", typeof(RectTransform));
            textObject.transform.SetParent(go.transform, false);
            var textRect = (RectTransform)textObject.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var text = textObject.AddComponent<Text>();
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 48;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.color = color;
            var outline = textObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(4f, -4f);
            return text;
        }

        public static Sprite White()
        {
            if (_white != null) return _white;
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply();
            return _white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }

        public static Sprite Soft()
        {
            if (_soft != null) return _soft;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }

            tex.SetPixels32(px);
            tex.Apply();
            return _soft = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public static Sprite Triangle()
        {
            if (_triangle != null) return _triangle;
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Pointing down: wide at the top row, a point at the bottom.
                float half = (y + 1) * 0.5f;
                bool inside = Mathf.Abs(x + 0.5f - size / 2f) <= half && y >= 2;
                bool edge = inside && (Mathf.Abs(x + 0.5f - size / 2f) > half - 1.5f || y < 4);
                px[y * size + x] = inside ? (edge ? new Color32(60, 30, 10, 255) : new Color32(255, 255, 255, 255)) : new Color32(0, 0, 0, 0);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return _triangle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0f), size);
        }
    }
}
