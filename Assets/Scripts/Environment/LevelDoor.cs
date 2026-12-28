using System.Collections;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// A painted door the hero can walk into once every wave of the level is beaten. Standing in
    /// front of it, E or ↑ opens it: the doors swing open on a dark inside, the hero walks in
    /// (getting smaller, as the door is further back in the painting) and the next scene loads.
    /// With no next scene yet he steps back out after a "coming soon" note.
    /// </summary>
    public class LevelDoor : MonoBehaviour
    {
        [Tooltip("The level's wave director; the door opens when all its waves are cleared.")]
        [SerializeField] private CombatDirector director = null;
        [Tooltip("The painted door in world units: x left, y bottom, width, height.")]
        [SerializeField] private Rect door = new Rect(19.36f, 4.48f, 1.83f, 1.86f);
        [Tooltip("How far (horizontally) from the door's middle the hero may stand to use it.")]
        [SerializeField, Min(0.2f)] private float useRange = 1.4f;
        [Tooltip("Scene behind the door. Empty: not made yet, so he comes back out.")]
        [SerializeField] private string nextScene = "";
        [SerializeField] private Font font = null;
        [SerializeField] private string openMessage = "KAPI AÇILDI!";
        [SerializeField] private string useHint = "E: KAPIYI AÇ";
        [SerializeField] private string lockedHint = "KAPI KAPALI";
        [SerializeField] private string comingSoon = "DEVAMI YAKINDA...";
        [SerializeField, Min(0.1f)] private float walkInTime = 1.1f;
        [Tooltip("Hero size when he reaches the door, against his size in front.")]
        [SerializeField, Range(0.2f, 1f)] private float sizeAtDoor = 0.62f;
        [Tooltip("Off: a door the hero only comes out of (no hint, cannot be opened).")]
        [SerializeField] private bool usable = true;
        [Tooltip("On: when the scene starts the hero comes out of this door to where he was placed.")]
        [SerializeField] private bool arriveOnStart = false;
        [Tooltip("On: the door opens once the hero owns the rifle (instead of when the waves are cleared).")]
        [SerializeField] private bool opensWithRifle = false;
        [Tooltip("On: open from the start (a way back out, no waves to beat first).")]
        [SerializeField] private bool startsOpen = false;
        [Tooltip("When set: the door opens once all these things were done during the visit (SceneVisitFlags), e.g. a talk and an ammo crate.")]
        [SerializeField] private string[] opensWithFlags = new string[0];
        [Tooltip("Above 0: the hero must stand no lower than this far under the door's foot (not on a floor below it).")]
        [SerializeField, Min(0f)] private float reachBelow = 0f;
        [Tooltip("Colour shown in the doorway while it swings open. Clear for a door painted already open.")]
        [SerializeField] private Color insideColor = new Color(0.03f, 0.025f, 0.03f, 1f);
        [Tooltip("Scene behind this door: coming back from it, the hero steps out of this door and the level's waves count as beaten.")]
        [SerializeField] private string returnFrom = "";
        [Tooltip("How far right of the door's middle he stops after coming back out.")]
        [SerializeField] private float returnStopOffset = 1.6f;
        [Tooltip("How much higher than his start he comes back out (a door on a raised deck).")]
        [SerializeField] private float returnRaise = 0f;

        private PlayerController _player;
        private Rigidbody2D _playerBody;
        private SpriteRenderer _inside;
        private SpriteRenderer _glow;
        private SpriteRenderer _arrow;
        private Text _hint;
        private Text _note;
        private bool _open;
        private bool _busy;
        private bool _returning;

        public bool IsOpen => _open;
        public bool IsBusy => _busy;
        public float DoorCentreX => door.center.x;
        /// <summary>The painted door in world units.</summary>
        public Rect DoorRect => door;
        /// <summary>Hero size at the door against his size in front (for others walking in).</summary>
        public float SizeAtDoor => sizeAtDoor;

        /// <summary>Swings the doors (0 shut, 1 open) for a cutscene walking someone through it.</summary>
        public IEnumerator SwingDoors(float from, float to, float time) => Swing(from, to, time);

        private void Awake()
        {
            // Back from the scene behind this door: he starts in front of it (before the camera
            // snaps to him) and comes out of it.
            if (!SceneEntry.TakeArrivalFrom(returnFrom)) return;
            _returning = true;
            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                Vector3 p = player.transform.position;
                player.transform.position = new Vector3(door.center.x + returnStopOffset, p.y + returnRaise, p.z);
            }
        }

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();
            if (_player != null) _playerBody = _player.GetComponent<Rigidbody2D>();
            if (director == null && !opensWithRifle) director = FindFirstObjectByType<CombatDirector>();

            // The dark inside, hidden behind the closed doors until they open.
            _inside = MakeSprite("Inside", WorldUi.White(), -95, insideColor);
            _inside.transform.position = new Vector3(door.center.x, door.center.y, 0f);
            _inside.transform.localScale = new Vector3(0f, door.height, 1f);

            _glow = MakeSprite("Glow", WorldUi.Soft(), -96, new Color(1f, 0.78f, 0.35f, 0f));
            _glow.transform.position = new Vector3(door.center.x, door.center.y, 0f);
            _glow.transform.localScale = new Vector3(door.width * 2.2f, door.height * 2f, 1f);

            _arrow = MakeSprite("Arrow", WorldUi.Triangle(), 20, new Color(1f, 0.85f, 0.3f, 1f));
            _arrow.transform.localScale = Vector3.one * 0.5f;
            _arrow.enabled = false;

            _hint = MakeText("Hint", 1f, new Color(1f, 0.95f, 0.8f));
            _note = MakeText("Note", 1.5f, new Color(1f, 0.85f, 0.3f));
            _hint.text = string.Empty;
            _note.text = string.Empty;

            if (_returning)
            {
                // The waves were beaten before he went in: no soldiers again, the door stays open.
                if (director != null) director.MarkCleared();
                _open = true;
            }

            if ((arriveOnStart || _returning) && _player != null)
            {
                StartCoroutine(Arrive());
            }
        }

        /// <summary>The hero steps out of the door (this scene was entered through it).</summary>
        private IEnumerator Arrive()
        {
            _busy = true;
            Transform hero = _player.transform;
            Vector3 to = hero.position;
            Vector3 scale = hero.localScale;
            Vector3 from = new Vector3(door.center.x, door.y + 0.02f, to.z);
            if (_playerBody != null)
            {
                _playerBody.linearVelocity = Vector2.zero;
                _playerBody.simulated = false;
            }

            SetHeroVisible(false);
            hero.position = from;
            // Let the game manager pick its start state first.
            yield return null;
            if (GameManager.Exists && GameManager.Instance.State == GameState.Playing)
            {
                GameManager.Instance.SetState(GameState.Cutscene);
            }

            yield return new WaitForSeconds(0.4f);
            yield return Swing(0f, 1f, 0.4f);
            SetHeroVisible(true);
            yield return Walk(hero, from, to, scale * sizeAtDoor, scale);
            yield return Swing(1f, 0f, 0.35f);

            hero.localScale = scale;
            if (_playerBody != null) _playerBody.simulated = true;
            if (GameManager.Exists && GameManager.Instance.State == GameState.Cutscene)
            {
                GameManager.Instance.SetState(GameState.Playing);
            }

            _busy = false;
        }

        private void Update()
        {
            if (!_open && startsOpen)
            {
                _open = true;
            }

            if (!_open && ReadyToOpen())
            {
                Unlock();
            }

            float t = Time.time;
            if (_open)
            {
                Color g = _glow.color;
                g.a = 0.28f + 0.14f * Mathf.Sin(t * 3f);
                _glow.color = g;
                _arrow.enabled = !_busy;
                _arrow.transform.position = new Vector3(door.center.x, door.yMax + 0.55f + Mathf.Sin(t * 4f) * 0.15f, 0f);
            }

            if (_busy || _player == null || !usable)
            {
                _hint.text = string.Empty;
                return;
            }

            bool playing = !GameManager.Exists || GameManager.Instance.State == GameState.Playing;
            bool near = playing && Mathf.Abs(_player.transform.position.x - door.center.x) <= useRange
                        && (reachBelow <= 0f || _player.transform.position.y >= door.y - reachBelow);
            _hint.text = near ? (_open ? useHint : lockedHint) : string.Empty;
            if (near && _open) UI.TouchControls.OfferUse();
            if (near)
            {
                Vector3 at = _player.transform.position + Vector3.up * 3.1f;
                // Keep the hint on screen when the door is at the edge of the map.
                Camera cam = Camera.main;
                if (cam != null && cam.orthographic)
                {
                    float halfWidth = cam.orthographicSize * cam.aspect;
                    at.x = Mathf.Clamp(at.x, cam.transform.position.x - halfWidth + 2.6f, cam.transform.position.x + halfWidth - 2.6f);
                }

                _hint.transform.position = at;
            }

            Keyboard keyboard = Keyboard.current;
            bool use = keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame);
            if (near && _open && use)
            {
                StartCoroutine(Enter());
            }
        }

        private bool ReadyToOpen()
        {
            if (opensWithFlags != null && opensWithFlags.Length > 0)
            {
                foreach (string flag in opensWithFlags)
                {
                    if (!SceneVisitFlags.Has(flag)) return false;
                }

                return true;
            }

            return opensWithRifle ? WeaponInventory.HasRifle : director != null && director.AllWavesCleared;
        }

        /// <summary>All waves beaten: the door lights up and can be used.</summary>
        public void Unlock()
        {
            if (_open) return;
            _open = true;
            UI.CombatHUD hud = FindFirstObjectByType<UI.CombatHUD>();
            if (hud != null && !string.IsNullOrEmpty(openMessage))
            {
                // After the "area secured" banner.
                StartCoroutine(ShowLater(hud, 2.8f));
            }
        }

        private IEnumerator ShowLater(UI.CombatHUD hud, float delay)
        {
            yield return new WaitForSeconds(delay);
            hud.ShowBanner(openMessage, 2f);
        }

        /// <summary>Opens the door and walks the hero in (used by E / ↑ in front of it).</summary>
        public IEnumerator Enter()
        {
            if (_busy || _player == null) yield break;
            _busy = true;
            if (GameManager.Exists) GameManager.Instance.SetState(GameState.Cutscene);

            Transform hero = _player.transform;
            Vector3 from = hero.position;
            Vector3 scale = hero.localScale;
            Vector3 to = new Vector3(door.center.x, door.y + 0.02f, from.z);
            if (_playerBody != null)
            {
                _playerBody.linearVelocity = Vector2.zero;
                _playerBody.simulated = false;
            }

            yield return Swing(0f, 1f, 0.45f);
            yield return Walk(hero, from, to, scale, scale * sizeAtDoor);
            SetHeroVisible(false);
            yield return Swing(1f, 0f, 0.35f);

            if (!string.IsNullOrEmpty(nextScene) && GameManager.Exists)
            {
                SceneEntry.Leaving(gameObject.scene.name);
                GameManager.Instance.LoadLevel(nextScene);
                yield break;
            }

            // Nothing behind the door yet: a note, then he comes back out.
            _note.text = comingSoon;
            _note.transform.position = new Vector3(door.center.x, door.yMax + 1.4f, 0f);
            yield return new WaitForSeconds(2.5f);
            _note.text = string.Empty;
            yield return Swing(0f, 1f, 0.35f);
            SetHeroVisible(true);
            yield return Walk(hero, to, from, scale * sizeAtDoor, scale);
            yield return Swing(1f, 0f, 0.35f);

            hero.localScale = scale;
            if (_playerBody != null) _playerBody.simulated = true;
            if (GameManager.Exists && GameManager.Instance.State == GameState.Cutscene)
            {
                GameManager.Instance.SetState(GameState.Playing);
            }

            _busy = false;
        }

        private IEnumerator Swing(float from, float to, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                SetOpenAmount(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time)));
                yield return null;
            }

            SetOpenAmount(to);
        }

        private void SetOpenAmount(float k)
        {
            _inside.transform.localScale = new Vector3(door.width * 0.92f * k, door.height * 0.95f, 1f);
        }

        private IEnumerator Walk(Transform hero, Vector3 from, Vector3 to, Vector3 fromScale, Vector3 toScale)
        {
            for (float t = 0f; t < walkInTime; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / walkInTime);
                hero.position = Vector3.Lerp(from, to, k);
                hero.localScale = Vector3.Lerp(fromScale, toScale, k);
                yield return null;
            }

            hero.position = to;
            hero.localScale = toScale;
        }

        private readonly System.Collections.Generic.List<GameObject> _hidden = new System.Collections.Generic.List<GameObject>();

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

        private Text MakeText(string name, float size, Color color) => WorldUi.MakeText(transform, name, size, color, font);
    }
}
