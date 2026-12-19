using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// A climbable ladder: a vertical strip at this object's x, from <see cref="BottomY"/> (the
    /// floor it stands on) to <see cref="TopY"/> (the platform it reaches). Read by PlayerLadder.
    /// </summary>
    public class Ladder : MonoBehaviour
    {
        private static readonly List<Ladder> All = new List<Ladder>();

        [Tooltip("World y of the floor at the foot of the ladder.")]
        [SerializeField] private float bottomY = 0f;
        [Tooltip("World y of the platform surface at the top.")]
        [SerializeField] private float topY = 4f;
        [Tooltip("How far from the ladder's centre (x) the player can still grab it.")]
        [SerializeField, Min(0.1f)] private float grabRange = 0.6f;

        public static IReadOnlyList<Ladder> Active => All;
        public float X => transform.position.x;
        public float BottomY => bottomY;
        public float TopY => topY;
        public float GrabRange => grabRange;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 0.4f);
            Gizmos.DrawWireCube(new Vector3(X, (bottomY + topY) / 2f), new Vector3(grabRange * 2f, topY - bottomY));
        }
    }
}
