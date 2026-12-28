using System.Collections.Generic;
using DarkFantasy.Core;
using DarkFantasy.Environment;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TouchState = UnityEngine.InputSystem.Controls.TouchControl;

namespace DarkFantasy.UI
{
    /// <summary>
    /// On-screen controls for phones. They appear on a phone, or after the first touch anywhere else, so
    /// on a computer nothing changes. The buttons press the keys of a virtual keyboard, so every script
    /// that reads the keyboard (play, doors, talks, comics) works with them as it is.
    /// Left: a stick that comes to the thumb (pushed all the way he runs; up/down on ladders, down +
    /// jump drops through a platform). Right: jump, sword, roll, shield (held) and, once he has it,
    /// the rifle (held). E shows up only where there is something to use. A tap goes on in comics,
    /// talks, the pause and the game over screen.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        /// <summary>The game is being played by touch.</summary>
        public static bool Active { get; private set; }

        private static int _useOfferedAt = -10;

        /// <summary>Called each frame by whatever E would use now (a door, a crate, someone to talk to).</summary>
        public static void OfferUse() => _useOfferedAt = Time.frameCount;

        /// <summary>A left click, but not one the browser makes up from a touch.</summary>
        public static bool Clicked => !Active && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        /// <summary>A hint that names a key, reworded for touch.</summary>
        public static string Reword(string hint)
        {
            if (!Active || string.IsNullOrEmpty(hint)) return hint;
            if (hint.Contains("SOL TIK")) return ControlsHelp;
            if (hint == "E: DEVAM") return "DOKUN: DEVAM";
            return hint.Replace("   ATLA: ESC", string.Empty).Replace(": ENTER", ": DOKUN").Replace(": ESC", ": DOKUN");
        }

        private const string ControlsHelp =
            "SOL ÇUBUK  YÜRÜ, SONUNA KADAR: KOŞ\nSAĞ DÜĞMELER  SALDIR, ZIPLA,\nYUVARLAN, KALKAN, TÜFEK\nE  KAPI, SANDIK, KONUŞMA";

        // The HUD's own scale: the screen is always 272 units high.
        private const float ReferenceHeight = 272f;
        private const float StickRadius = 42f;
        private const float WalkFrom = 0.22f, RunFrom = 0.88f, RunUntil = 0.72f, ClimbFrom = 0.55f;
        private const float HitMargin = 5f;
        private const float DanceTapTime = 0.25f;

        private class Control
        {
            public RectTransform Rect;
            public Image Image;
            public Key Key;
            public Vector2 Corner;   // which corner of the safe area it hangs from (0/1)
            public Vector2 Offset;   // from that corner, in HUD units
            public Vector2 Size;
            public bool Round = true;
            public bool Down;
            public bool Shown;
        }

        private readonly List<Control> _controls = new List<Control>();
        private Control _use, _rifle, _pause, _skip, _back;
        private RectTransform _root, _stickBase, _knob;
        private Image _stickImage, _knobImage;

        private Keyboard _keys;
        private readonly HashSet<Key> _held = new HashSet<Key>(), _sent = new HashSet<Key>();
        private int _stickFinger = -1;
        private Vector2 _stickCentre, _stick;
        private float _stickTouchedAt;
        private bool _stickMoved, _running;
        private int _firstTouchAt = -1;
        // Fingers that went down on something else than a button (or before the state changed).
        private readonly Dictionary<int, Control> _fingers = new Dictionary<int, Control>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly List<int> _lifted = new List<int>();

        private GameState _state;
        private float _stateSince;
        private bool _canSkip;
        private float _nextLook;
        private GameScreensUI _screens;
        private PlayerController _player;
        private DanceRoom _dance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            _useOfferedAt = -10;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject("Touch Controls");
            DontDestroyOnLoad(go);
            go.AddComponent<TouchControls>();
        }

        private void Awake()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            if (Application.isMobilePlatform) Activate();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (_keys != null && _keys.added) InputSystem.RemoveDevice(_keys);
        }

        /// <summary>Leaving the game (a call, another app): let go of everything, pause and save.</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!Active || focused) return;
            LetGo();
            PlayerPrefs.Save();
            if (GameManager.Exists && GameManager.Instance.State == GameState.Playing)
            {
                GameManager.Instance.SetState(GameState.Paused);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            LetGo();
            _screens = null;
            _player = null;
            _dance = null;
            if (Active) RewordTexts();
        }

        private void Activate()
        {
            Active = true;
            _keys = InputSystem.AddDevice<Keyboard>("Touch Keys");
            _state = CurrentState;
            _stateSince = Time.unscaledTime;
            Build();
            RewordTexts();
        }

        private static GameState CurrentState => GameManager.Exists ? GameManager.Instance.State : GameState.Playing;

        private void Update()
        {
            Touchscreen screen = Touchscreen.current;
            if (!Active)
            {
                // Not until that first touch has lifted: a new device in mid-tap would cancel the tap.
                if (screen == null) return;
                if (screen.primaryTouch.press.isPressed) _firstTouchAt = Time.frameCount;
                if (_firstTouchAt < 0 || Time.frameCount - _firstTouchAt < 3) return;
                Activate();
            }

            GameState state = CurrentState;
            if (state != _state)
            {
                _state = state;
                _stateSince = Time.unscaledTime;
                _nextLook = 0f;
                LetGo();
            }

            LookAround();
            Layout();
            _held.Clear();
            ReadFingers(screen);
            if (state == GameState.Playing) PressStick();
            foreach (Control c in _controls)
            {
                if (c.Down && c.Shown) _held.Add(c.Key);
            }

            Draw();
            Send();
        }

        // ---- What is on screen --------------------------------------------------------------

        private void LookAround()
        {
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + 0.2f;
            if (_screens == null) _screens = FindFirstObjectByType<GameScreensUI>();
            if (_player == null) _player = FindFirstObjectByType<PlayerController>();
            if (_dance == null) _dance = FindFirstObjectByType<DanceRoom>();
            _canSkip = _state == GameState.Cutscene
                       && (FindFirstObjectByType<StoryIntro>() != null
                           || FindFirstObjectByType<ComicCutscene>() != null
                           || FindFirstObjectByType<EndCredits>() != null);
        }

        private void Layout()
        {
            bool playing = _state == GameState.Playing;
            foreach (Control c in _controls) c.Shown = playing;
            _use.Shown = playing && Time.frameCount - _useOfferedAt <= 1;
            _rifle.Shown = playing && WeaponInventory.HasRifle;
            // The victory screen keeps the credits' picture up; there is nothing to skip there.
            _skip.Shown = _canSkip && Time.unscaledTime - _stateSince > 0.4f;
            _back.Shown = _state == GameState.Booting && _screens != null && _screens.LevelSelectOpen;

            foreach (Control c in _controls)
            {
                if (c.Rect.gameObject.activeSelf != c.Shown) c.Rect.gameObject.SetActive(c.Shown);
                if (!c.Shown) c.Down = false;
                c.Rect.anchoredPosition = Anchor(c.Corner) + c.Offset;
            }

            if (_stickBase.gameObject.activeSelf != playing) _stickBase.gameObject.SetActive(playing);
        }

        /// <summary>HUD units per screen pixel.</summary>
        private static float Unit => ReferenceHeight / Mathf.Max(1, Screen.height);

        private static Vector2 ToHud(Vector2 screen) => screen * Unit;

        /// <summary>A corner of the safe area (clear of the notch), in HUD units from the bottom left.</summary>
        private static Vector2 Anchor(Vector2 corner)
        {
            Rect safe = Screen.safeArea;
            if (safe.width < 1f || safe.height < 1f) safe = new Rect(0f, 0f, Screen.width, Screen.height);
            return ToHud(safe.min + Vector2.Scale(safe.size, corner));
        }

        private static Vector2 StickRest => Anchor(Vector2.zero) + new Vector2(66f, 58f);

        // ---- Fingers ------------------------------------------------------------------------

        private void ReadFingers(Touchscreen screen)
        {
            foreach (Control c in _controls) c.Down = false;
            _seen.Clear();
            if (screen != null)
            {
                foreach (TouchState touch in screen.touches)
                {
                    bool began = touch.press.wasPressedThisFrame;
                    if (!began && !touch.press.isPressed) continue;
                    int id = touch.touchId.ReadValue();
                    Vector2 at = ToHud(touch.position.ReadValue());
                    _seen.Add(id);
                    if (!_fingers.ContainsKey(id))
                    {
                        // A finger that was down before (over a state change) does nothing until it lifts.
                        _fingers[id] = null;
                        // Where it went down, not where it is by now: a quick flick can be a whole frame long.
                        if (began) Began(id, ToHud(touch.startPosition.ReadValue()));
                    }

                    if (id == _stickFinger) MoveStick(at);
                    else if (_fingers[id] != null) Slide(id, at);
                }
            }

            _lifted.Clear();
            foreach (int id in _fingers.Keys)
            {
                if (!_seen.Contains(id)) _lifted.Add(id);
            }

            foreach (int id in _lifted)
            {
                _fingers.Remove(id);
                if (id != _stickFinger) continue;
                _stickFinger = -1;
                _stick = Vector2.zero;
                // Tapping the stick is the Shift tap (twice, standing still: the dance room).
                if (!_stickMoved && Time.unscaledTime - _stickTouchedAt < DanceTapTime) _held.Add(Key.LeftShift);
            }
        }

        private void Began(int id, Vector2 at)
        {
            Control hit = ControlAt(at);
            if (hit != null)
            {
                _fingers[id] = hit;
                return;
            }

            float since = Time.unscaledTime - _stateSince;
            switch (_state)
            {
                case GameState.Playing:
                    float width = Screen.width * Unit;
                    if (_stickFinger < 0 && at.x < width * 0.42f && at.y < ReferenceHeight * 0.72f)
                    {
                        _stickFinger = id;
                        _stickTouchedAt = Time.unscaledTime;
                        _stickMoved = false;
                        // It comes to the thumb, but stays whole on the screen.
                        Vector2 low = Anchor(Vector2.zero);
                        _stickCentre = new Vector2(Mathf.Max(at.x, low.x + StickRadius + 4f), Mathf.Max(at.y, low.y + StickRadius + 4f));
                    }

                    break;

                case GameState.Cutscene:
                    // The delay keeps a thumb still hammering the sword from turning the page.
                    if (since > 0.6f) _held.Add(_dance != null && _dance.IsInside ? Key.LeftShift : Key.Space);
                    break;

                case GameState.Paused:
                    bool onButton = _screens != null && _screens.OnPauseButton(at / Unit);
                    if (since > 0.3f && !onButton) _held.Add(Key.Escape);
                    break;

                case GameState.GameOver:
                    if (since > 1.2f) _held.Add(Key.Enter);
                    break;
            }
        }

        /// <summary>A thumb rolling from one button to the next presses the next one.</summary>
        private void Slide(int id, Vector2 at)
        {
            Control on = ControlAt(at);
            bool fixedOne = _fingers[id] == _pause || _fingers[id] == _skip || _fingers[id] == _back || _fingers[id] == _use;
            if (on != null && on != _fingers[id] && !fixedOne && on != _pause && on != _use) _fingers[id] = on;
            _fingers[id].Down = true;
        }

        private Control ControlAt(Vector2 at)
        {
            Control best = null;
            float bestDistance = float.MaxValue;
            foreach (Control c in _controls)
            {
                if (!c.Shown) continue;
                Vector2 d = at - c.Rect.anchoredPosition;
                bool inside = c.Round
                    ? d.magnitude <= c.Size.x * 0.5f + HitMargin
                    : Mathf.Abs(d.x) <= c.Size.x * 0.5f + HitMargin && Mathf.Abs(d.y) <= c.Size.y * 0.5f + HitMargin;
                float distance = d.magnitude - c.Size.x * 0.5f;
                if (inside && distance < bestDistance)
                {
                    best = c;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private void MoveStick(Vector2 at)
        {
            Vector2 pull = at - _stickCentre;
            // Dragged past its rim, the base follows, so turning back answers at once.
            if (pull.magnitude > StickRadius * 1.25f)
            {
                _stickCentre = at - pull.normalized * StickRadius * 1.25f;
                pull = at - _stickCentre;
            }

            _stick = Vector2.ClampMagnitude(pull / StickRadius, 1f);
            if (_stick.magnitude > WalkFrom) _stickMoved = true;
        }

        private void PressStick()
        {
            float x = _stick.x, y = _stick.y;
            if (Mathf.Abs(x) > WalkFrom && Mathf.Abs(x) > Mathf.Abs(y) * 0.45f) _held.Add(x > 0f ? Key.D : Key.A);

            // Down also when he only wants to drop through a platform; up only at a ladder, because
            // the up arrow opens doors too (that is what E is for here).
            if (y < -ClimbFrom && -y > Mathf.Abs(x)) _held.Add(Key.DownArrow);
            if (y > ClimbFrom && y > Mathf.Abs(x) && _useOfferedAt < Time.frameCount - 1) _held.Add(Key.UpArrow);

            // He runs once he is moving that way: Shift pressed while he stands (or turns round) is
            // the dance room's signal.
            float push = Mathf.Abs(x);
            bool moving = _player != null && _player.Velocity.x * Mathf.Sign(x) > 1.5f;
            _running = _running ? push > RunUntil : push > RunFrom && moving;
            if (_running) _held.Add(Key.LeftShift);
        }

        // ---- Keys ---------------------------------------------------------------------------

        private void Send()
        {
            if (_keys == null || !_keys.added || _held.SetEquals(_sent)) return;
            var state = new KeyboardState();
            _sent.Clear();
            foreach (Key key in _held)
            {
                state.Set(key, true);
                _sent.Add(key);
            }

            InputSystem.QueueStateEvent(_keys, state);
            _keys.MakeCurrent();
        }

        private void LetGo()
        {
            _held.Clear();
            _stickFinger = -1;
            _stick = Vector2.zero;
            _running = false;
            foreach (Control c in _controls) c.Down = false;
            // Fingers still down stay known, so they do nothing more until they lift.
            _lifted.Clear();
            _lifted.AddRange(_fingers.Keys);
            foreach (int id in _lifted) _fingers[id] = null;
            if (_keys != null && _keys.added)
            {
                _sent.Clear();
                InputSystem.QueueStateEvent(_keys, new KeyboardState());
            }
        }

        // ---- Drawing ------------------------------------------------------------------------

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Over the comics, under the black fade between scenes (1000).
            canvas.sortingOrder = 900;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(430f, ReferenceHeight);
            scaler.matchWidthOrHeight = 1f;
            _root = (RectTransform)transform;

            _stickImage = Picture("Stick", "StickBase", Vector2.one * StickRadius * 2f);
            _stickBase = _stickImage.rectTransform;
            _knobImage = Picture("Knob", "StickKnob", Vector2.one * 38f);
            _knob = _knobImage.rectTransform;
            _knob.SetParent(_stickBase, false);
            _knob.anchorMin = _knob.anchorMax = Vector2.one * 0.5f;

            var bottomRight = new Vector2(1f, 0f);
            Add("Jump", Key.Space, bottomRight, new Vector2(-42f, 42f), 56f);
            Add("Attack", Key.J, bottomRight, new Vector2(-99f, 32f), 46f);
            Add("Roll", Key.L, bottomRight, new Vector2(-91f, 84f), 40f);
            Add("Shield", Key.K, bottomRight, new Vector2(-38f, 99f), 42f);
            _rifle = Add("Rifle", Key.U, bottomRight, new Vector2(-38f, 147f), 42f);
            _use = Add("Use", Key.E, bottomRight, new Vector2(-142f, 74f), 44f);
            _pause = Add("Pause", Key.Escape, Vector2.up, new Vector2(22f, -80f), 28f);
            _skip = Add("Skip", Key.Escape, Vector2.one, new Vector2(-40f, -20f), 0f, new Vector2(56f, 24f));
            _back = Add("Back", Key.Escape, Vector2.up, new Vector2(44f, -20f), 0f, new Vector2(64f, 24f));
        }

        private Control Add(string icon, Key key, Vector2 corner, Vector2 offset, float size, Vector2 pill = default)
        {
            var c = new Control { Key = key, Corner = corner, Offset = offset, Round = size > 0f, Size = size > 0f ? Vector2.one * size : pill };
            c.Image = Picture(icon, icon, c.Size);
            c.Rect = c.Image.rectTransform;
            _controls.Add(c);
            return c;
        }

        private Image Picture(string objectName, string icon, Vector2 size)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var image = go.AddComponent<Image>();
            image.sprite = Resources.Load<Sprite>("Touch/" + icon);
            image.raycastTarget = false;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        private void Draw()
        {
            foreach (Control c in _controls)
            {
                if (!c.Shown) continue;
                bool solid = c == _use || !c.Round;
                c.Image.color = new Color(1f, 1f, 1f, c.Down || solid ? 1f : 0.72f);
                float scale = c.Down ? 0.9f : c == _use ? 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
                c.Rect.localScale = new Vector3(scale, scale, 1f);
            }

            bool held = _stickFinger >= 0;
            _stickBase.anchoredPosition = held ? _stickCentre : StickRest;
            _knob.anchoredPosition = _stick * (StickRadius - 12f);
            _stickImage.color = new Color(1f, 1f, 1f, held ? 0.9f : 0.4f);
            _knobImage.color = _running ? new Color(1f, 0.82f, 0.6f, 1f) : new Color(1f, 1f, 1f, held ? 1f : 0.7f);
        }

        private static void RewordTexts()
        {
            foreach (Text text in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string touch = Reword(text.text);
                if (touch != text.text) text.text = touch;
            }
        }
    }
}
