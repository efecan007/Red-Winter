using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Picks the frame of an 8-frame jump sheet from the controller's state: take-off, rising,
    /// the top and falling while in the air, then landing, squatting, getting up and standing
    /// once back on the ground. Used by <see cref="HeroRig"/> (plain jump) and
    /// <see cref="PlayerShield"/> (jump behind the raised shield); both sheets share the order.
    /// </summary>
    public class JumpPhase
    {
        public const int FrameCount = 8;
        private const int Crouch = 0, TakeOff = 1, Rise = 2, Top = 3, Fall = 4, Land = 5, Squat = 6, Stand = 7;
        private static readonly int[] LandSequence = { Land, Squat, Crouch, Stand };

        private const float TakeOffTime = 0.1f;   // s the take-off frame shows after leaving the ground
        private const float ApexFraction = 0.25f; // |vy| below this share of the jump speed is the top
        private const float MinAirTime = 0.08f;   // shorter drops (steps, slopes) show no jump frames
        private const float MinLandAirTime = 0.2f; // only a real fall ends in the landing frames
        private const float LandFps = 16f;
        private const float MoveThreshold = 0.5f;  // running on after landing cuts the landing short

        private float _airTime;
        private bool _wasAirborne;
        private bool _jumped;
        private float _landClock = -1f;

        /// <summary>Advances the phase; returns the frame to show, or -1 for none.</summary>
        public int Update(PlayerController controller, float deltaTime)
        {
            if (controller == null)
            {
                return -1;
            }

            Vector2 velocity = controller.Velocity;
            float apex = Mathf.Max(3f, controller.JumpForce * ApexFraction);
            bool airborne = !controller.IsGrounded && !controller.IsClimbing;
            if (airborne)
            {
                if (!_wasAirborne)
                {
                    _airTime = 0f;
                    _jumped = velocity.y > apex;
                }

                _wasAirborne = true;
                _airTime += deltaTime;
                _landClock = -1f;
                if (!_jumped && _airTime < MinAirTime)
                {
                    return -1;
                }

                if (_jumped && _airTime < TakeOffTime && velocity.y > 0f) return TakeOff;
                if (velocity.y > apex) return Rise;
                if (velocity.y > -apex) return Top;
                return Fall;
            }

            if (_wasAirborne)
            {
                _wasAirborne = false;
                _landClock = !controller.IsClimbing && _airTime >= MinLandAirTime ? 0f : -1f;
            }

            if (_landClock < 0f)
            {
                return -1;
            }

            int step = Mathf.FloorToInt(_landClock * LandFps);
            _landClock += deltaTime;
            bool moving = Mathf.Abs(velocity.x) > MoveThreshold;
            if (step >= LandSequence.Length || (moving && step >= 1))
            {
                _landClock = -1f;
                return -1;
            }

            return LandSequence[step];
        }

        /// <summary>Forgets the landing in progress (e.g. an attack or roll took over).</summary>
        public void Cancel()
        {
            _landClock = -1f;
        }
    }
}
