using System.Collections;
using System.Collections.Generic;
using DarkFantasy.Combat;
using DarkFantasy.Core;
using DarkFantasy.Enemies;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// The commander in the control room. While the flying robots are alive he only watches; once
    /// they are down, walking up to him shows "E: KONUŞ" and E starts a cutscene: black bars slide
    /// in, he and the hero trade lines on a comic page (or, without one, in speech bubbles), then he
    /// walks off along the path (floor, stairs down, deck) to the red door with the hero following,
    /// both go in, and the next scene loads. With no next scene yet a "coming soon" note shows and
    /// the hero steps back out alone.
    /// </summary>
    public class VillainCutscene : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer figure = null;
        [Tooltip("Stops him turning to the hero while he walks.")]
        [SerializeField] private FaceHero faceHero = null;
        [Tooltip("His drawn walk, one even cycle (two steps). Empty: the standing picture sways along instead.")]
        [SerializeField] private Sprite[] walkFrames = new Sprite[0];
        [Tooltip("Which walk frame has his feet together; he waits at the door in it.")]
        [SerializeField, Min(0)] private int standFrame = 2;
        [Tooltip("World units he covers per walk frame, so his boots do not slide.")]
        [SerializeField, Min(0.05f)] private float unitsPerFrame = 0.38f;
        [SerializeField] private LevelDoor door = null;
        [Tooltip("The talk as a comic page (like level 2). Empty: the lines below in speech bubbles instead.")]
        [SerializeField] private ComicCutscene comic = null;
        [Tooltip("The way to the door, his feet on the floor all along (world units). The last point is in front of the door.")]
        [SerializeField] private Vector2[] path = new Vector2[0];
        [SerializeField] private float headHeight = 3.2f;
        [SerializeField, Min(0.2f)] private float talkRange = 2.6f;
        [SerializeField] private Font font = null;
        [SerializeField] private string talkHint = "E: KONUŞ";
        [SerializeField] private string lockedHint = "ÖNCE ROBOTLARI YOK ET!";
        [SerializeField] private string continueHint = "E: DEVAM";
        [SerializeField] private string villainName = "KOMUTAN";
        [SerializeField] private string heroName = "KAHRAMAN";
        [Tooltip("Lines in order; those starting with '>' are the hero's (the '>' is not shown).")]
        [SerializeField, TextArea] private string[] lines =
        {
            "SONUNDA TEKRAR KARŞILAŞTIK.",
            ">EVET, SONUNDA...",
            "GEL, SANA BİR ŞEY GÖSTERECEĞİM.",
        };
        [SerializeField, Min(0.5f)] private float walkSpeed = 3.2f;
        [Tooltip("How far behind him the hero follows.")]
        [SerializeField, Min(0.5f)] private float followGap = 2f;
        [Tooltip("How far before the door's middle each of them stops before stepping in.")]
        [SerializeField, Min(0f)] private float stepInDistance = 0.9f;
        [Tooltip("Scene behind the red door. Empty: not made yet.")]
        [SerializeField] private string nextScene = "";
        [SerializeField] private string comingSoon = "DEVAMI YAKINDA...";
        [Tooltip("Level marked done (level select) when they go through the door into the next scene; 0: none.")]
        [SerializeField, Min(0)] private int completesLevel = 0;

        private PlayerController _player;
        private Rigidbody2D _playerBody;
        private readonly List<Health> _robots = new List<Health>();
        private SpriteRenderer _marker;
        private SpriteRenderer _bubble;
        private Text _hint;
        private Text _line;
        private Text _who;
        private Text _more;
        private Text _note;
        private RectTransform _barTop, _barBottom;
        private float _walked;
        private bool _busy;
        private bool _done;
        private readonly List<GameObject> _hidden = new List<GameObject>();

        public bool Busy => _busy;
        public bool Done => _done;
        public bool RobotsDown => RobotsAlive() == 0;
        /// <summary>The line on screen (-1: none).</summary>
        public int LineIndex { get; private set; } = -1;
        public float X => transform.position.x;

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();
            if (_player != null) _playerBody = _player.GetComponent<Rigidbody2D>();
            if (figure == null) figure = GetComponentInChildren<SpriteRenderer>();
            if (faceHero == null) faceHero = GetComponent<FaceHero>();
            foreach (RobotBomber robot in FindObjectsByType<RobotBomber>(FindObjectsSortMode.None))
            {
                Health health = robot.GetComponent<Health>();
                if (health != null) _robots.Add(health);
            }

            _marker = MakeSprite("Marker", WorldUi.Triangle(), 20, new Color(1f, 0.85f, 0.3f, 1f));
            _marker.transform.localScale = Vector3.one * 0.5f;
            _marker.enabled = false;
            _bubble = MakeSprite("Bubble", WorldUi.White(), 58, new Color(0.05f, 0.05f, 0.08f, 0.85f));
            _bubble.enabled = false;

            _hint = WorldUi.MakeText(transform, "Hint", 1f, new Color(1f, 0.95f, 0.8f), font);
            _line = WorldUi.MakeText(transform, "Line", 0.85f, Color.white, font);
            _who = WorldUi.MakeText(transform, "Who", 0.6f, new Color(1f, 0.45f, 0.4f), font);
            _more = WorldUi.MakeText(transform, "More", 0.6f, new Color(1f, 0.85f, 0.3f), font);
            _note = WorldUi.MakeText(transform, "Note", 1.5f, new Color(1f, 0.85f, 0.3f), font);
            _hint.text = _line.text = _who.text = _more.text = _note.text = string.Empty;
            MakeBars();
        }

        private int RobotsAlive()
        {
            int alive = 0;
            foreach (Health robot in _robots)
            {
                if (robot != null && robot.IsAlive) alive++;
            }

            return alive;
        }

        private void Update()
        {
            if (_busy || _done || _player == null)
            {
                if (!_busy) _hint.text = string.Empty;
                _marker.enabled = false;
                return;
            }

            bool ready = RobotsAlive() == 0;
            Vector3 head = transform.position + Vector3.up * headHeight;
            _marker.enabled = ready;
            _marker.transform.position = head + Vector3.up * (0.2f + Mathf.Sin(Time.time * 4f) * 0.15f);

            bool playing = !GameManager.Exists || GameManager.Instance.State == GameState.Playing;
            Vector3 hero = _player.transform.position;
            float dy = hero.y - transform.position.y;
            bool near = playing && Mathf.Abs(hero.x - X) <= talkRange && dy > -0.5f && dy < 2.5f;
            _hint.text = near ? (ready ? talkHint : lockedHint) : string.Empty;
            if (!near) return;

            _hint.transform.position = hero + Vector3.up * 3.1f;
            if (ready) UI.TouchControls.OfferUse();
            Keyboard keyboard = Keyboard.current;
            if (ready && _player.IsGrounded && keyboard != null
                && (keyboard.eKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame))
            {
                Play();
            }
        }

        /// <summary>Starts the cutscene (E in front of him does this once the robots are down).</summary>
        public void Play()
        {
            if (_busy || _done || _player == null) return;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _busy = true;
            _hint.text = string.Empty;
            _marker.enabled = false;
            if (GameManager.Exists && GameManager.Instance.State != GameState.GameOver)
            {
                GameManager.Instance.SetState(GameState.Cutscene);
            }

            // Hold the hero still, his feet where they are, and let the cutscene move him.
            Transform hero = _player.transform;
            float feet = FeetOffset(hero.position);
            if (_playerBody != null)
            {
                _playerBody.linearVelocity = Vector2.zero;
                _playerBody.simulated = false;
            }

            _player.SetFacing(X >= hero.position.x ? 1 : -1);
            if (comic != null)
            {
                // The talk as a comic page; after it fades the walk to the door plays in the scene.
                bool closed = false;
                comic.Play(() => closed = true);
                while (!closed) yield return null;
                if (GameManager.Exists && GameManager.Instance.State == GameState.Playing)
                {
                    GameManager.Instance.SetState(GameState.Cutscene);
                }

                yield return Bars(0f, 1f, 0.4f);
            }
            else
            {
                yield return Bars(0f, 1f, 0.5f);

                // The talk in speech bubbles.
                for (int i = 0; i < lines.Length; i++)
                {
                    LineIndex = i;
                    bool heroSpeaks = lines[i].StartsWith(">");
                    yield return Say(heroSpeaks ? lines[i].Substring(1) : lines[i], heroSpeaks, feet);
                }

                LineIndex = -1;
                HideBubble();
            }

            // Off to the door: he leads, the hero follows a few steps behind.
            if (faceHero != null) faceHero.enabled = false;
            if (figure != null)
            {
                figure.flipX = false;
                // The breathing (FaceHero) may have stopped halfway.
                figure.transform.localScale = Vector3.one;
            }

            _walked = 0f;
            _player.SetFacing(1);
            float end = PathLength();
            float doorX = door != null ? door.DoorRect.center.x : path[path.Length - 1].x;
            float stop = end - stepInDistance;
            float sv = Project(transform.position.x);
            float sh = Project(hero.position.x);
            Vector3 heroScale = hero.localScale;
            Vector3 villainScale = transform.localScale;
            float clock = 0f;
            float heroEnd = stop - followGap;
            while (sv < stop - 0.001f || sh < heroEnd - 0.001f)
            {
                float dt = Time.deltaTime;
                clock += dt;
                float villainBefore = sv;
                sv = Mathf.MoveTowards(sv, stop, walkSpeed * dt);
                _walked += sv - villainBefore;
                PlaceVillain(sv, clock, sv < stop);

                // He waits until the commander is ahead, then keeps the gap.
                float heroTarget = sv - followGap;
                float before = sh;
                if (heroTarget > sh) sh = Mathf.MoveTowards(sh, heroTarget, walkSpeed * 1.15f * dt);
                Vector2 at = PointAt(sh);
                hero.position = new Vector3(at.x, at.y + feet, hero.position.z);
                _player.ScriptedVelocity = new Vector2(dt > 0f ? (sh - before) / dt : 0f, 0f);
                yield return null;
            }

            PlaceVillain(sv, clock, false);
            _player.ScriptedVelocity = Vector2.zero;
            yield return new WaitForSeconds(0.25f);

            // The door opens; he goes in first, the hero after him.
            float size = door != null ? door.SizeAtDoor : 0.85f;
            float doorFloor = door != null ? door.DoorRect.y + 0.02f : PointAt(end).y;
            if (door != null) yield return door.SwingDoors(0f, 1f, 0.45f);
            Vector3 vFrom = transform.position;
            yield return Move(transform, vFrom, new Vector3(doorX, doorFloor, vFrom.z), villainScale, villainScale * size, 0.9f, true);
            if (figure != null) figure.enabled = false;

            Vector3 hFrom = hero.position;
            Vector3 vStop = new Vector3(PointAt(stop).x, PointAt(stop).y + feet, hFrom.z);
            yield return Move(hero, hFrom, vStop, heroScale, heroScale, Mathf.Max(0.05f, Vector3.Distance(hFrom, vStop) / walkSpeed), false);
            hFrom = hero.position;
            Vector3 inside = new Vector3(doorX, doorFloor + feet * size, hFrom.z);
            yield return Move(hero, hFrom, inside, heroScale, heroScale * size, 0.9f, false);
            SetHeroVisible(false);
            _player.ScriptedVelocity = null;
            if (door != null) yield return door.SwingDoors(1f, 0f, 0.35f);

            if (!string.IsNullOrEmpty(nextScene) && GameManager.Exists)
            {
                if (completesLevel > 0) LevelProgress.MarkCompleted(completesLevel);
                SceneEntry.Leaving(gameObject.scene.name);
                GameManager.Instance.LoadLevel(nextScene);
                yield break;
            }

            // Nothing behind the door yet: a note, then the hero comes back out alone.
            Rect r = door != null ? door.DoorRect : new Rect(doorX, doorFloor, 1f, 2f);
            Vector3 noteAt = new Vector3(r.center.x, r.yMax + 1.4f, 0f);
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                // Keep it on screen: the door is at the right edge of the map.
                float halfWidth = cam.orthographicSize * cam.aspect;
                float half = _note.preferredWidth * _note.transform.parent.lossyScale.x / 2f + 0.5f;
                noteAt.x = Mathf.Min(noteAt.x, cam.transform.position.x + halfWidth - Mathf.Max(half, 4.5f));
            }

            _note.transform.parent.position = noteAt;
            _note.text = comingSoon;
            yield return new WaitForSeconds(2.5f);
            _note.text = string.Empty;
            if (door != null) yield return door.SwingDoors(0f, 1f, 0.35f);
            SetHeroVisible(true);
            _player.SetFacing(-1);
            yield return Move(hero, inside, vStop, heroScale * size, heroScale, 0.9f, false);
            _player.ScriptedVelocity = null;
            if (door != null) yield return door.SwingDoors(1f, 0f, 0.35f);
            yield return Bars(1f, 0f, 0.4f);

            hero.localScale = heroScale;
            if (_playerBody != null)
            {
                _playerBody.linearVelocity = Vector2.zero;
                _playerBody.simulated = true;
            }

            if (GameManager.Exists && GameManager.Instance.State == GameState.Cutscene)
            {
                GameManager.Instance.SetState(GameState.Playing);
            }

            _done = true;
            _busy = false;
        }

        // ---- Talk ---------------------------------------------------------------------------

        private IEnumerator Say(string text, bool heroSpeaks, float feet)
        {
            _line.text = text;
            _who.text = heroSpeaks ? heroName : villainName;
            _who.color = heroSpeaks ? new Color(0.55f, 0.85f, 1f) : new Color(1f, 0.45f, 0.4f);
            _more.text = UI.TouchControls.Reword(continueHint);
            _bubble.enabled = true;
            int shownAt = Time.frameCount;
            _skip = false;
            while (true)
            {
                Vector3 head = heroSpeaks
                    ? _player.transform.position + Vector3.up * (headHeight - feet)
                    : transform.position + Vector3.up * headHeight;
                PlaceBubble(head);
                Keyboard keyboard = Keyboard.current;
                if (_skip || Time.frameCount > shownAt + 1 && keyboard != null
                    && (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame
                        || keyboard.spaceKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame))
                {
                    yield break;
                }

                yield return null;
            }
        }

        /// <summary>Moves on to the next line (what E does; for tests).</summary>
        public void SkipLine() => _skip = true;
        private bool _skip;

        private void PlaceBubble(Vector3 head)
        {
            Vector3 at = head + Vector3.up * 0.7f;
            float width = Mathf.Max(_line.preferredWidth * _line.transform.parent.localScale.x, 3f) + 0.8f;
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                float halfWidth = cam.orthographicSize * cam.aspect;
                float margin = width / 2f + 0.3f;
                at.x = Mathf.Clamp(at.x, cam.transform.position.x - halfWidth + margin, cam.transform.position.x + halfWidth - margin);
            }

            _bubble.transform.position = at;
            _bubble.transform.localScale = new Vector3(width, 1.45f, 1f);
            _who.transform.parent.position = at + new Vector3(-width / 2f + 0.25f + _who.preferredWidth * _who.transform.parent.localScale.x / 2f, 0.47f, 0f);
            _line.transform.parent.position = at + Vector3.up * 0.02f;
            _more.transform.parent.position = at + new Vector3(width / 2f - 1.1f, -0.5f, 0f);
        }

        private void HideBubble()
        {
            _bubble.enabled = false;
            _line.text = _who.text = _more.text = string.Empty;
        }

        // ---- Walking ------------------------------------------------------------------------

        private void PlaceVillain(float s, float clock, bool stepping)
        {
            Vector2 at = PointAt(s);
            if (HasWalk)
            {
                transform.position = new Vector3(at.x, at.y - 0.05f, transform.position.z);
                ShowWalk(stepping);
                return;
            }

            float bob = stepping ? Mathf.Abs(Mathf.Sin(clock * 9f)) * 0.08f : 0f;
            transform.position = new Vector3(at.x, at.y - 0.05f + bob, transform.position.z);
            if (figure != null)
            {
                figure.transform.localRotation = Quaternion.Euler(0f, 0f, stepping ? -3f + Mathf.Sin(clock * 9f) * 1.5f : 0f);
            }
        }

        private bool HasWalk => figure != null && walkFrames != null && walkFrames.Length > 0;

        /// <summary>The walk frame for the distance covered so far, or feet together when he stands.</summary>
        private void ShowWalk(bool stepping)
        {
            int frame = stepping ? Mathf.FloorToInt(_walked / unitsPerFrame) : standFrame;
            Sprite sprite = walkFrames[frame % walkFrames.Length];
            if (sprite != null) figure.sprite = sprite;
        }

        private IEnumerator Move(Transform who, Vector3 from, Vector3 to, Vector3 fromScale, Vector3 toScale, float time, bool villain)
        {
            Vector3 last = from;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                who.position = Vector3.Lerp(from, to, k);
                who.localScale = Vector3.Lerp(fromScale, toScale, k);
                if (villain && HasWalk)
                {
                    // At least a slow step while he shrinks into the doorway.
                    _walked += Mathf.Max(Vector3.Distance(who.position, last), walkSpeed * 0.5f * Time.deltaTime);
                    ShowWalk(true);
                }
                else if (villain)
                {
                    if (figure != null) figure.transform.localRotation = Quaternion.Euler(0f, 0f, -3f + Mathf.Sin(t * 9f) * 1.5f);
                    who.position += Vector3.up * Mathf.Abs(Mathf.Sin(t * 9f)) * 0.06f * (1f - k);
                }
                else if (Time.deltaTime > 0f)
                {
                    // Feed the rig a walking speed (at least a slow step while he shrinks into the door).
                    float vx = (who.position.x - last.x) / Time.deltaTime;
                    _player.ScriptedVelocity = new Vector2(Mathf.Sign(vx == 0f ? 1f : vx) * Mathf.Max(Mathf.Abs(vx), walkSpeed * 0.5f), 0f);
                }

                last = who.position;
                yield return null;
            }

            who.position = to;
            who.localScale = toScale;
            if (!villain) _player.ScriptedVelocity = Vector2.zero;
        }

        private float FeetOffset(Vector3 hero)
        {
            RaycastHit2D hit = Physics2D.Raycast(hero + Vector3.up * 0.2f, Vector2.down, 4f, GameLayers.Ground);
            return hit.collider != null ? hero.y - hit.point.y : 0f;
        }

        private float PathLength()
        {
            float length = 0f;
            for (int i = 1; i < path.Length; i++) length += Vector2.Distance(path[i - 1], path[i]);
            return length;
        }

        /// <summary>Distance along the path of the point on the first stretch (the room floor) at x.</summary>
        private float Project(float x)
        {
            if (path.Length < 2) return 0f;
            return Mathf.Clamp(x - path[0].x, 0f, Vector2.Distance(path[0], path[1]));
        }

        private Vector2 PointAt(float s)
        {
            if (path.Length == 0) return transform.position;
            if (s <= 0f) return path[0];
            for (int i = 1; i < path.Length; i++)
            {
                float seg = Vector2.Distance(path[i - 1], path[i]);
                if (s <= seg) return Vector2.Lerp(path[i - 1], path[i], seg > 0f ? s / seg : 1f);
                s -= seg;
            }

            return path[path.Length - 1];
        }

        /// <summary>Switches the hero's drawn parts (body, sword, shield) off and back on.</summary>
        private void SetHeroVisible(bool visible)
        {
            if (!visible)
            {
                _hidden.Clear();
                foreach (Transform child in _player.transform)
                {
                    if (child.gameObject.activeSelf && child.GetComponentInChildren<SpriteRenderer>(true) != null)
                    {
                        _hidden.Add(child.gameObject);
                        child.gameObject.SetActive(false);
                    }
                }

                return;
            }

            foreach (GameObject go in _hidden)
            {
                if (go != null) go.SetActive(true);
            }

            _hidden.Clear();
        }

        // ---- Black bars ---------------------------------------------------------------------

        private void MakeBars()
        {
            // On its own (not under him): he shrinks as he walks into the door.
            var go = new GameObject("Cinema Bars", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            _barTop = MakeBar(go.transform, "Top");
            _barBottom = MakeBar(go.transform, "Bottom");
            SetBars(0f);
        }

        private static RectTransform MakeBar(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void SetBars(float k)
        {
            const float height = 0.11f;
            _barTop.anchorMin = new Vector2(0f, 1f - height * k);
            _barTop.anchorMax = new Vector2(1f, 1f);
            _barBottom.anchorMin = new Vector2(0f, 0f);
            _barBottom.anchorMax = new Vector2(1f, height * k);
            _barTop.offsetMin = _barTop.offsetMax = _barBottom.offsetMin = _barBottom.offsetMax = Vector2.zero;
        }

        private IEnumerator Bars(float from, float to, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                SetBars(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time)));
                yield return null;
            }

            SetBars(to);
        }

        private SpriteRenderer MakeSprite(string name, Sprite sprite, int order, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            r.color = color;
            return r;
        }
    }
}
