using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// A character standing in the scene (his own sprite) the hero can talk to. He turns to face the
    /// hero; walking up to him shows "E: KONUŞ", and E (or ↑) starts the talk: his lines appear one
    /// by one in a speech bubble over his head, E / Enter / Space shows the next, and after the last
    /// one play goes on. He can be talked to again. Things can be held back until the first talk
    /// (a ladder, say): they are turned on after it, and stay on for the rest of the visit.
    /// </summary>
    public class NpcDialogue : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer figure = null;
        [Tooltip("The figure is drawn facing right.")]
        [SerializeField] private bool drawnFacingRight = true;
        [Tooltip("Height of the speech bubble and the marker above his feet (world units).")]
        [SerializeField] private float headHeight = 3.2f;
        [SerializeField, Min(0.2f)] private float talkRange = 2.4f;
        [SerializeField] private Font font = null;
        [SerializeField] private string talkHint = "E: KONUŞ";
        [SerializeField] private string continueHint = "E: DEVAM";
        [SerializeField, TextArea] private string[] lines = { "MERHABA." };
        [Tooltip("Turned on once he has been talked to (e.g. a ladder that is closed until then).")]
        [SerializeField] private Behaviour[] enableAfterTalk = new Behaviour[0];
        [Tooltip("Remembers the talk for the visit under this name (empty: only until the scene reloads).")]
        [SerializeField] private string rememberKey = "";
        [Tooltip("The scenes the visit covers (besides this one).")]
        [SerializeField] private string[] rememberIn = new string[0];

        private PlayerController _player;
        private SpriteRenderer _marker;
        private SpriteRenderer _bubble;
        private Text _hint;
        private Text _line;
        private Text _more;
        private int _index = -1;
        private int _startedFrame;

        public bool Talking => _index >= 0;
        /// <summary>He has been talked to (to the end) during this visit.</summary>
        public bool TalkedTo { get; private set; }
        public int LineIndex => _index;
        public float X => transform.position.x;

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();

            _marker = MakeSprite("Marker", WorldUi.Triangle(), 20, new Color(1f, 0.85f, 0.3f, 1f));
            _marker.transform.localScale = Vector3.one * 0.5f;

            _bubble = MakeSprite("Bubble", WorldUi.White(), 58, new Color(0.05f, 0.05f, 0.08f, 0.82f));
            _bubble.enabled = false;

            _hint = WorldUi.MakeText(transform, "Hint", 1f, new Color(1f, 0.95f, 0.8f), font);
            _line = WorldUi.MakeText(transform, "Line", 0.85f, Color.white, font);
            _more = WorldUi.MakeText(transform, "More", 0.6f, new Color(1f, 0.85f, 0.3f), font);
            _hint.text = _line.text = _more.text = string.Empty;

            if (SceneVisitFlags.Has(rememberKey)) Unlock();
        }

        private void Update()
        {
            Vector3 head = transform.position + Vector3.up * headHeight;
            FaceHero();

            if (Talking)
            {
                TickTalk(head);
                return;
            }

            bool playing = !GameManager.Exists || GameManager.Instance.State == GameState.Playing;
            bool near = playing && _player != null && Mathf.Abs(_player.transform.position.x - X) <= talkRange
                        && OnHisLevel(_player.transform.position.y - transform.position.y);
            _marker.enabled = !near;
            _marker.transform.position = head + Vector3.up * (0.2f + Mathf.Sin(Time.time * 4f) * 0.15f);
            _hint.text = near ? talkHint : string.Empty;
            if (!near) return;

            _hint.transform.position = _player.transform.position + Vector3.up * 3.1f;
            UI.TouchControls.OfferUse();
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame))
            {
                Talk();
            }
        }

        /// <summary>Starts the talk (E in front of him does this).</summary>
        public void Talk()
        {
            if (Talking || lines == null || lines.Length == 0) return;
            _hint.text = string.Empty;
            _marker.enabled = false;
            _startedFrame = Time.frameCount;
            if (_player != null)
            {
                _player.SetFacing(X >= _player.transform.position.x ? 1 : -1);
                Rigidbody2D body = _player.GetComponent<Rigidbody2D>();
                if (body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
            }

            if (GameManager.Exists && GameManager.Instance.State == GameState.Playing)
            {
                GameManager.Instance.SetState(GameState.Cutscene);
            }

            ShowLine(0);
        }

        /// <summary>Shows the next line, or ends the talk after the last one.</summary>
        public void Next()
        {
            if (!Talking) return;
            if (_index + 1 < lines.Length)
            {
                ShowLine(_index + 1);
                return;
            }

            _index = -1;
            _bubble.enabled = false;
            _line.text = _more.text = string.Empty;
            Unlock();
            SceneVisitFlags.Set(rememberKey, rememberIn);
            if (GameManager.Exists && GameManager.Instance.State == GameState.Cutscene)
            {
                GameManager.Instance.SetState(GameState.Playing);
            }
        }

        private void TickTalk(Vector3 head)
        {
            Keyboard keyboard = Keyboard.current;
            bool next = keyboard != null && Time.frameCount > _startedFrame
                        && (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame
                            || keyboard.spaceKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame);
            if (next)
            {
                _startedFrame = Time.frameCount;
                Next();
                if (!Talking) return;
            }

            // Bubble over his head, kept on screen.
            Vector3 at = head + Vector3.up * 0.7f;
            float width = _line.preferredWidth * _line.transform.parent.localScale.x + 0.8f;
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
            {
                float halfWidth = cam.orthographicSize * cam.aspect;
                float margin = width / 2f + 0.3f;
                at.x = Mathf.Clamp(at.x, cam.transform.position.x - halfWidth + margin, cam.transform.position.x + halfWidth - margin);
            }

            _bubble.transform.position = at;
            _bubble.transform.localScale = new Vector3(width, 1.25f, 1f);
            _line.transform.parent.position = at + Vector3.up * 0.15f;
            _more.transform.parent.position = at + new Vector3(width / 2f - 1.1f, -0.38f, 0f);
        }

        private void ShowLine(int index)
        {
            _index = index;
            _line.text = lines[index];
            _more.text = UI.TouchControls.Reword(continueHint);
            _bubble.enabled = true;
        }

        /// <summary>The hero (his middle, dy above these feet) stands on the same floor, not on the
        /// snow under the walkway he stands on.</summary>
        private static bool OnHisLevel(float dy) => dy > -0.5f && dy < 2.5f;

        private void Unlock()
        {
            TalkedTo = true;
            if (enableAfterTalk == null) return;
            foreach (Behaviour behaviour in enableAfterTalk)
            {
                if (behaviour != null) behaviour.enabled = true;
            }
        }

        private void FaceHero()
        {
            if (figure == null || _player == null) return;
            float dx = _player.transform.position.x - X;
            if (Mathf.Abs(dx) < 0.3f) return;
            bool heroOnRight = dx > 0f;
            figure.flipX = drawnFacingRight ? !heroOnRight : heroOnRight;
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
