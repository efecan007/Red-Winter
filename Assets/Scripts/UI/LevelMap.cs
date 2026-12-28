using System.Collections.Generic;
using DarkFantasy.CameraSystem;
using DarkFantasy.Combat;
using DarkFantasy.Enemies;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// The live level map at the top of the HUD (the owner's picture): the level from its left end
    /// to its right end as one line. The hero's head slides along it as he moves, a red marker
    /// follows every living enemy, and the header shows the level and how many enemies are left.
    /// It sits between the health bar and the wave counter (or the boss bar) and shrinks to fit.
    /// Everything on it is placed in the picture's own pixels, from the panel's top-left corner.
    /// </summary>
    public class LevelMap : MonoBehaviour
    {
        /// <summary>The prefab in a Resources folder, so every level's HUD gets it without a scene change.</summary>
        public const string ResourceName = "LevelMap";

        private enum Kind { Soldier, Robot, Boss }

        [Header("Track (panel pixels)")]
        [SerializeField] private float trackLeft = 90f;
        [SerializeField] private float trackRight = 1245f;

        [Header("Hero")]
        [SerializeField] private RectTransform head = null;
        [Tooltip("The blue line from the start to the hero.")]
        [SerializeField] private RectTransform fill = null;
        [Tooltip("Next to the head, points at the nearest enemy.")]
        [SerializeField] private RectTransform arrow = null;
        [SerializeField, Min(0f)] private float arrowDistance = 62f;

        [Header("Enemies (inactive templates, copied for each one)")]
        [SerializeField] private RectTransform soldierMarker = null;
        [SerializeField] private RectTransform robotMarker = null;
        [SerializeField] private RectTransform bossMarker = null;
        [Tooltip("Icons above the line are pushed apart so a group can be counted, with this much between them.")]
        [SerializeField, Min(0f)] private float iconGap = 3f;

        [Header("Header")]
        [Tooltip("Digits 0-9 side by side.")]
        [SerializeField] private RawImage levelDigit = null;
        [SerializeField] private RawImage countTens = null;
        [SerializeField] private RawImage countOnes = null;
        [SerializeField] private RectTransform countLabel = null;
        [SerializeField, Min(0f)] private float digitAdvance = 18f;

        [Header("See-through")]
        [SerializeField] private CanvasGroup group = null;
        [Tooltip("How solid the map stays while the hero or an enemy is behind it (high walkways, flying robots).")]
        [SerializeField, Range(0f, 1f)] private float behindAlpha = 0.45f;
        [SerializeField, Min(0.01f)] private float fadeTime = 0.2f;

        [Header("Fit (HUD units)")]
        [SerializeField, Min(1f)] private float maxWidth = 232f;
        [Tooltip("With less room than this between the bars, the map moves under them.")]
        [SerializeField, Min(1f)] private float minWidth = 125f;
        [SerializeField] private float top = 6f;
        [SerializeField] private float secondRowTop = 50f;
        [SerializeField, Min(0f)] private float gap = 8f;
        [Tooltip("Room kept for the bars on the left and the wave counter on the right.")]
        [SerializeField, Min(0f)] private float leftReserved = 112f;
        [SerializeField, Min(0f)] private float rightReserved = 114f;

        private const float ScanInterval = 0.15f;
        private const float PopTime = 0.2f;

        private class Marker
        {
            public Kind Kind;
            public Transform Target;
            public Health Health;
            public RectTransform Rect;
            public RectTransform Icon;
            public Collider2D Body;
            public float IconWidth;
            public float X;
            public float IconShift;
            public float WantedShift;
            public float Size;
            public bool Gone;
        }

        private readonly List<Marker> _markers = new List<Marker>();
        private readonly List<Marker> _row = new List<Marker>();
        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _rect;
        private Canvas _canvas;
        private UnityEngine.Camera _camera;
        private PlayerController _player;
        private Collider2D _playerBody;
        private CombatDirector _director;
        private BossWaves _bossWaves;
        private RectTransform _bossBar;
        private float _worldLeft, _worldRight = 1f;
        private float _nextScanAt;
        private float _headScale = 1f;
        private float _countLabelX;
        private int _shownCount = -1;

        /// <summary>Puts the map on a HUD; does nothing when the prefab is missing.</summary>
        public static LevelMap AddTo(Transform hud)
        {
            LevelMap prefab = Resources.Load<LevelMap>(ResourceName);
            if (prefab == null)
            {
                return null;
            }

            LevelMap map = Instantiate(prefab, hud, false);
            map.name = "Level Map";
            // Under the banners and the bars.
            map.transform.SetAsFirstSibling();
            return map;
        }

        private void Awake()
        {
            _rect = (RectTransform)transform;
            if (head != null) _headScale = Mathf.Abs(head.localScale.x);
            if (countLabel != null) _countLabelX = countLabel.anchoredPosition.x;
            foreach (RectTransform template in new[] { soldierMarker, robotMarker, bossMarker })
            {
                if (template != null) template.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();
            if (_player != null) _playerBody = _player.GetComponent<Collider2D>();
            _canvas = GetComponentInParent<Canvas>();
            _camera = UnityEngine.Camera.main;
            _director = FindFirstObjectByType<CombatDirector>();
            _bossWaves = FindFirstObjectByType<BossWaves>();

            // Taken once: the dance room moves the camera's bounds away for a while.
            CameraFollow2D follow = FindFirstObjectByType<CameraFollow2D>();
            if (follow != null)
            {
                _worldLeft = follow.Bounds.xMin;
                _worldRight = follow.Bounds.xMax;
            }

            BossHealthBar bossBar = transform.parent.GetComponentInChildren<BossHealthBar>();
            if (bossBar != null) _bossBar = (RectTransform)bossBar.transform;

            ShowDigit(levelDigit, LevelNumber(SceneManager.GetActiveScene().name));
            Fit();
            Refresh();
        }

        private void LateUpdate()
        {
            Fit();
            Refresh();
        }

        /// <summary>"Level4Upper" is level 4; the first level's scene (Town) has no number.</summary>
        private static int LevelNumber(string sceneName)
        {
            const string prefix = "Level";
            return sceneName.StartsWith(prefix) && sceneName.Length > prefix.Length && char.IsDigit(sceneName[prefix.Length])
                ? sceneName[prefix.Length] - '0'
                : 1;
        }

        // ------------------------------------------------------------------- fit

        private void Fit()
        {
            float screen = ((RectTransform)transform.parent).rect.width;
            float rightUsed = rightReserved;
            if (_bossBar != null && _bossBar.gameObject.activeSelf)
            {
                rightUsed = Mathf.Max(rightUsed, _bossBar.sizeDelta.x * _bossBar.localScale.x - _bossBar.anchoredPosition.x);
            }

            float left = leftReserved + gap;
            float right = screen - rightUsed - gap;
            float y = top;
            if (right - left < minWidth)
            {
                right = screen - gap;
                y = secondRowTop;
            }

            float width = Mathf.Clamp(right - left, 1f, maxWidth);
            _rect.localScale = Vector3.one * (width / _rect.sizeDelta.x);
            _rect.anchoredPosition = new Vector2((left + right) * 0.5f, -y);
        }

        // --------------------------------------------------------------- contents

        private float TrackX(float worldX)
        {
            return Mathf.Lerp(trackLeft, trackRight, Mathf.InverseLerp(_worldLeft, _worldRight, worldX));
        }

        private void Refresh()
        {
            if (Time.unscaledTime >= _nextScanAt)
            {
                _nextScanAt = Time.unscaledTime + ScanInterval;
                Scan();
            }

            float headX = _player != null ? TrackX(_player.transform.position.x) : trackLeft;
            if (head != null)
            {
                SetX(head, headX);
                // The picture looks right; it turns with him.
                float side = _player != null && _player.Facing < 0 ? -1f : 1f;
                head.localScale = new Vector3(_headScale * side, _headScale, 1f);
            }

            if (fill != null) fill.sizeDelta = new Vector2(headX - trackLeft, fill.sizeDelta.y);

            UpdateMarkers();
            UpdateArrow(headX);
            UpdateCount();
            UpdateAlpha();
        }

        private void Scan()
        {
            foreach (EnemyController enemy in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            {
                Track(Kind.Soldier, enemy);
            }

            foreach (RobotBomber robot in FindObjectsByType<RobotBomber>(FindObjectsSortMode.None))
            {
                Track(Kind.Robot, robot);
            }

            if (BossController.Active != null) Track(Kind.Boss, BossController.Active);
        }

        private void Track(Kind kind, Component enemy)
        {
            foreach (Marker known in _markers)
            {
                if (known.Target == enemy.transform) return;
            }

            RectTransform template = kind == Kind.Boss ? bossMarker : kind == Kind.Robot ? robotMarker : soldierMarker;
            if (template == null || !enemy.TryGetComponent(out Health health) || !health.IsAlive)
            {
                return;
            }

            RectTransform rect = Instantiate(template, template.parent);
            rect.name = kind + " Marker";
            rect.localScale = Vector3.zero;
            rect.gameObject.SetActive(true);
            var icon = rect.Find("Icon") as RectTransform;
            _markers.Add(new Marker
            {
                Kind = kind, Target = enemy.transform, Health = health, Rect = rect, Icon = icon,
                Body = enemy.GetComponentInChildren<Collider2D>(),
                IconWidth = icon != null ? icon.sizeDelta.x * icon.localScale.x : 0f
            });
        }

        private void UpdateMarkers()
        {
            float step = Time.unscaledDeltaTime / PopTime;
            for (int i = _markers.Count - 1; i >= 0; i--)
            {
                Marker marker = _markers[i];
                marker.Gone = marker.Target == null || marker.Health == null || !marker.Health.IsAlive;
                marker.Size = Mathf.MoveTowards(marker.Size, marker.Gone ? 0f : 1f, step);
                if (marker.Gone && marker.Size <= 0f)
                {
                    Destroy(marker.Rect.gameObject);
                    _markers.RemoveAt(i);
                    continue;
                }

                if (!marker.Gone) marker.X = TrackX(marker.Target.position.x);
                SetX(marker.Rect, marker.X);
                marker.Rect.localScale = Vector3.one * marker.Size;
            }

            SpreadIcons();
        }

        /// <summary>The dots stay exact; the icons above them make room for each other.</summary>
        private void SpreadIcons()
        {
            _row.Clear();
            foreach (Marker marker in _markers)
            {
                if (marker.Icon == null || marker.Gone) continue;
                marker.WantedShift = 0f;
                _row.Add(marker);
            }

            _row.Sort((a, b) => a.X.CompareTo(b.X));
            for (int pass = 0; pass < 12; pass++)
            {
                bool moved = false;
                for (int i = 1; i < _row.Count; i++)
                {
                    float overlap = (_row[i].IconWidth + _row[i - 1].IconWidth) * 0.5f + iconGap
                                    - (_row[i].X + _row[i].WantedShift - _row[i - 1].X - _row[i - 1].WantedShift);
                    if (overlap <= 0.5f) continue;
                    _row[i - 1].WantedShift -= overlap * 0.5f;
                    _row[i].WantedShift += overlap * 0.5f;
                    moved = true;
                }

                if (!moved) break;
            }

            foreach (Marker marker in _row)
            {
                marker.IconShift = Mathf.MoveTowards(marker.IconShift, marker.WantedShift, 150f * Time.unscaledDeltaTime);
                SetX(marker.Icon, marker.IconShift);
            }
        }

        private void UpdateArrow(float headX)
        {
            if (arrow == null)
            {
                return;
            }

            float nearest = float.PositiveInfinity;
            foreach (Marker marker in _markers)
            {
                float offset = marker.X - headX;
                if (!marker.Gone && Mathf.Abs(offset) < Mathf.Abs(nearest)) nearest = offset;
            }

            // Hidden without enemies, and when the nearest marker is where the arrow would be.
            bool show = !float.IsInfinity(nearest) && Mathf.Abs(nearest) > arrowDistance + 24f;
            arrow.gameObject.SetActive(show);
            if (show)
            {
                float side = Mathf.Sign(nearest);
                SetX(arrow, headX + side * arrowDistance);
                Vector3 scale = arrow.localScale;
                arrow.localScale = new Vector3(Mathf.Abs(scale.x) * side, scale.y, 1f);
            }
        }

        /// <summary>Everyone still to beat: also the ones of this wave that have not come out yet.</summary>
        private void UpdateCount()
        {
            int count = _director != null ? _director.EnemiesLeftInWave : 0;
            if (_bossWaves != null) count += _bossWaves.NotYetOut;
            foreach (Marker marker in _markers)
            {
                // The director's own soldiers are already in its number.
                if (!marker.Gone && (marker.Kind != Kind.Soldier || _director == null)) count++;
            }

            count = Mathf.Min(count, 99);
            if (count == _shownCount)
            {
                return;
            }

            _shownCount = count;
            ShowDigit(countOnes, count % 10);
            bool two = count >= 10;
            if (countTens != null) countTens.gameObject.SetActive(two);
            if (two) ShowDigit(countTens, count / 10);
            if (countLabel != null) SetX(countLabel, _countLabelX - (two ? digitAdvance : 0f));
        }

        /// <summary>Fades the map while someone is behind it, so it never hides the fight.</summary>
        private void UpdateAlpha()
        {
            if (group == null || _camera == null || _canvas == null)
            {
                return;
            }

            UnityEngine.Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            _rect.GetWorldCorners(_corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(uiCamera, _corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(uiCamera, _corners[2]);

            bool behind = IsBehind(_playerBody, min, max);
            foreach (Marker marker in _markers)
            {
                if (behind) break;
                behind = !marker.Gone && IsBehind(marker.Body, min, max);
            }

            group.alpha = Mathf.MoveTowards(group.alpha, behind ? behindAlpha : 1f, Time.unscaledDeltaTime / fadeTime);
        }

        private bool IsBehind(Collider2D body, Vector2 min, Vector2 max)
        {
            if (body == null)
            {
                return false;
            }

            // The drawn head and hat reach a little above the body's collider.
            Bounds bounds = body.bounds;
            Vector2 low = _camera.WorldToScreenPoint(bounds.min);
            Vector2 high = _camera.WorldToScreenPoint(bounds.max + new Vector3(0f, bounds.size.y * 0.15f, 0f));
            return low.x < max.x && high.x > min.x && low.y < max.y && high.y > min.y;
        }

        private static void ShowDigit(RawImage image, int digit)
        {
            if (image != null) image.uvRect = new Rect(digit * 0.1f, 0f, 0.1f, 1f);
        }

        private static void SetX(RectTransform rect, float x)
        {
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
        }
    }
}
