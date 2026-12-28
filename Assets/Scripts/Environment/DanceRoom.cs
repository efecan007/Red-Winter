using DarkFantasy.CameraSystem;
using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// The hidden dance room (owner's wish): pressing Shift twice in the factory hall sends the hero
    /// to the disco room, where he breakdances without a stop to the room's own song and cannot be
    /// moved. Shift twice again brings him back to the spot he left, and everything goes on from
    /// there (the hall's music too, from where it stopped). The room sits far off in the same scene,
    /// so nothing of the hall is lost.
    /// </summary>
    public class DanceRoom : MonoBehaviour
    {
        [Header("Room (world space)")]
        [SerializeField] private Rect roomBounds = new Rect(500f, 0f, 38.86f, 21.86f);
        [Tooltip("Where his feet are while he dances.")]
        [SerializeField] private Vector2 danceSpot = new Vector2(519.3f, 2f);
        [SerializeField, Min(1f)] private float cameraSize = 9f;

        [Header("Dance")]
        [SerializeField] private Sprite[] frames = new Sprite[0];
        [Tooltip("Frame index per step; the steps loop.")]
        [SerializeField] private int[] sequence = new int[0];
        [Tooltip("Seconds per step.")]
        [SerializeField] private float[] durations = new float[0];
        [SerializeField] private AudioClip music = null;

        [Header("Keys")]
        [Tooltip("Two Shift presses within this many seconds (standing still) switch rooms.")]
        [SerializeField, Min(0.05f)] private float doublePressTime = 0.4f;

        private PlayerController _player;
        private Rigidbody2D _body;
        private HeroRig _rig;
        private PlayerCombat _combat;
        private PlayerRoll _roll;
        private PlayerRifle _rifle;
        private Camera _camera;
        private CameraFollow2D _follow;
        private MusicPlayer _music;

        private float _lastShiftAt = float.NegativeInfinity;
        private bool _inside;
        private Vector3 _returnPosition;
        private int _returnFacing;
        private Rect _returnBounds;
        private float _returnCameraSize;

        public bool IsInside => _inside;

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();
            if (_player != null)
            {
                _body = _player.GetComponent<Rigidbody2D>();
                // The door walk-in hides his drawn parts at the start, so look among the inactive ones too.
                _rig = _player.GetComponentInChildren<HeroRig>(true);
                _combat = _player.GetComponent<PlayerCombat>();
                _roll = _player.GetComponent<PlayerRoll>();
                _rifle = _player.GetComponent<PlayerRifle>();
            }

            _camera = UnityEngine.Camera.main;
            if (_camera != null) _follow = _camera.GetComponent<CameraFollow2D>();
            _music = FindFirstObjectByType<MusicPlayer>();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || _player == null)
            {
                return;
            }

            if (!keyboard.leftShiftKey.wasPressedThisFrame && !keyboard.rightShiftKey.wasPressedThisFrame)
            {
                return;
            }

            // Shift is also the run key: only pressing it twice while standing still counts.
            if (!_inside && Mathf.Abs(_player.Velocity.x) > 0.5f)
            {
                _lastShiftAt = float.NegativeInfinity;
                return;
            }

            float now = Time.unscaledTime;
            if (now - _lastShiftAt > doublePressTime)
            {
                _lastShiftAt = now;
                return;
            }

            _lastShiftAt = float.NegativeInfinity;
            if (_inside) Leave();
            else if (CanEnter()) Enter();
        }

        private bool CanEnter()
        {
            // Only in free play: not in the comic, the door walk, the pause or after death.
            if (GameManager.Exists && GameManager.Instance.State != GameState.Playing) return false;
            if (_combat != null && (_combat.IsDead || _combat.IsAttacking || _combat.IsHurt)) return false;
            if (_roll != null && _roll.IsRolling) return false;
            if (_rifle != null && _rifle.IsOut) return false;
            return !_player.IsClimbing;
        }

        private void Enter()
        {
            _inside = true;
            _returnPosition = _player.transform.position;
            _returnFacing = _player.Facing;

            // Hold all input: the game is in a cutscene while he dances.
            if (GameManager.Exists) GameManager.Instance.SetState(GameState.Cutscene);
            MoveTo(new Vector3(danceSpot.x, danceSpot.y + 0.05f, _returnPosition.z));
            _player.SetFacing(1);

            if (_camera != null)
            {
                _returnCameraSize = _camera.orthographicSize;
                _camera.orthographicSize = cameraSize;
            }

            if (_follow != null)
            {
                _returnBounds = _follow.Bounds;
                _follow.Bounds = roomBounds;
                _follow.Target = _follow.Target;   // snaps the view over
            }

            if (_rig == null) _rig = _player.GetComponentInChildren<HeroRig>(true);
            if (_rig != null) _rig.StartDance(frames, sequence, durations);
            if (_music != null && music != null) _music.PlayOverride(music, true);
        }

        private void Leave()
        {
            _inside = false;
            if (_rig != null) _rig.StopDance();
            MoveTo(_returnPosition);
            _player.SetFacing(_returnFacing);

            if (_camera != null) _camera.orthographicSize = _returnCameraSize;
            if (_follow != null)
            {
                _follow.Bounds = _returnBounds;
                _follow.Target = _follow.Target;
            }

            if (GameManager.Exists && GameManager.Instance.State == GameState.Cutscene)
            {
                GameManager.Instance.SetState(GameState.Playing);
            }

            if (_music != null) _music.ClearOverride(true);
        }

        private void MoveTo(Vector3 position)
        {
            if (_body != null)
            {
                _body.linearVelocity = Vector2.zero;
                _body.position = position;
            }

            _player.transform.position = position;
            Physics2D.SyncTransforms();
        }
    }
}
