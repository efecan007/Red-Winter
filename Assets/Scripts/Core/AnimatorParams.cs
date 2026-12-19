using UnityEngine;

namespace DarkFantasy.Core
{
    /// <summary>
    /// Animator parameter names shared by every character controller (player and enemies use
    /// the same controller layout). Locomotion runs from "State"; while "Action" is true the
    /// locomotion transitions are blocked so attacks, hurt and death clips can play out.
    /// </summary>
    public static class AnimatorParams
    {
        public const string StateName = "State";
        public const string SpeedName = "Speed";
        public const string VerticalSpeedName = "VerticalSpeed";
        public const string GroundedName = "Grounded";
        public const string WalkSpeedMultiplierName = "WalkSpeedMultiplier";
        public const string ActionName = "Action";

        public const string Attack1Name = "Attack1";
        public const string Attack2Name = "Attack2";
        public const string Attack3Name = "Attack3";
        public const string HurtName = "Hurt";
        public const string DeathName = "Death";
        public const string RollName = "Roll";

        public static readonly int State = Animator.StringToHash(StateName);
        public static readonly int Speed = Animator.StringToHash(SpeedName);
        public static readonly int VerticalSpeed = Animator.StringToHash(VerticalSpeedName);
        public static readonly int Grounded = Animator.StringToHash(GroundedName);
        public static readonly int WalkSpeedMultiplier = Animator.StringToHash(WalkSpeedMultiplierName);
        public static readonly int Action = Animator.StringToHash(ActionName);

        public static readonly int Hurt = Animator.StringToHash(HurtName);
        public static readonly int Death = Animator.StringToHash(DeathName);
        public static readonly int Roll = Animator.StringToHash(RollName);

        private static readonly System.Collections.Generic.HashSet<int> Reported = new System.Collections.Generic.HashSet<int>();

        /// <summary>
        /// True when the animator can take parameters. Logs one clear error per animator when its
        /// controller is missing, instead of Unity's warning on every call.
        /// </summary>
        public static bool IsReady(Animator animator)
        {
            if (animator == null || !animator.isActiveAndEnabled)
            {
                return false;
            }

            if (animator.runtimeAnimatorController != null)
            {
                return true;
            }

            if (Reported.Add(animator.GetInstanceID()))
            {
                Debug.LogError($"Animator on '{animator.name}' has no Animator Controller, so attack, hurt and death " +
                               "animations cannot play. Run 'Dark Fantasy > Add Combat To Town Scene' (not in Play mode).", animator);
            }

            return false;
        }

        public static void SetTrigger(Animator animator, string trigger)
        {
            if (!string.IsNullOrEmpty(trigger) && IsReady(animator)) animator.SetTrigger(trigger);
        }

        public static void SetTrigger(Animator animator, int hash)
        {
            if (IsReady(animator)) animator.SetTrigger(hash);
        }

        public static void ResetTrigger(Animator animator, int hash)
        {
            if (IsReady(animator)) animator.ResetTrigger(hash);
        }

        public static void SetBool(Animator animator, int hash, bool value)
        {
            if (IsReady(animator)) animator.SetBool(hash, value);
        }

        public static bool HasParameter(Animator animator, int hash)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return false;
            }

            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == hash)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
