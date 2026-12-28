using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Reads WASD / arrows / Shift / space / J / K / L / mouse straight off the Input System devices.
    /// The project is set to the new Input System backend, so legacy UnityEngine.Input
    /// is unavailable; this stays dependency free by polling devices directly instead of
    /// binding to an .inputactions asset.
    /// </summary>
    public class KeyboardPlayerInput : MonoBehaviour, IPlayerInput
    {
        public float Move { get; private set; }
        public bool RunHeld { get; private set; }
        public float Climb { get; private set; }
        public bool JumpPressed { get; private set; }
        public bool JumpHeld { get; private set; }
        public bool AttackPressed { get; private set; }
        public bool BlockHeld { get; private set; }
        public bool RollPressed { get; private set; }
        public bool FireHeld { get; private set; }
        public Vector2 AimWorldPoint { get; private set; }

        private Camera _camera;

        private void Awake()
        {
            _camera = Camera.main;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                Move = 0f;
                RunHeld = false;
                Climb = 0f;
                JumpPressed = false;
                JumpHeld = false;
                AttackPressed = false;
                BlockHeld = false;
                RollPressed = false;
                FireHeld = false;
                return;
            }

            float left = keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f;
            float right = keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f;
            Move = right - left;
            RunHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

            float up = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f;
            float down = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f;
            Climb = up - down;

            JumpPressed = keyboard.spaceKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame;
            JumpHeld = keyboard.spaceKey.isPressed || keyboard.wKey.isPressed;

            // By touch, the browser also makes up mouse clicks: those are not attacks.
            Mouse mouse = DarkFantasy.UI.TouchControls.Active ? null : Mouse.current;
            AttackPressed = keyboard.jKey.wasPressedThisFrame || (mouse != null && mouse.leftButton.wasPressedThisFrame);
            RollPressed = keyboard.lKey.wasPressedThisFrame;
            FireHeld = keyboard.uKey.isPressed;
            BlockHeld = keyboard.kKey.isPressed || (mouse != null && mouse.rightButton.isPressed);

            if (mouse != null)
            {
                if (_camera == null)
                {
                    _camera = Camera.main;
                }

                if (_camera != null)
                {
                    AimWorldPoint = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
                }
            }
        }
    }
}
