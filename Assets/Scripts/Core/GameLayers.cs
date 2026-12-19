using UnityEngine;

namespace DarkFantasy.Core
{
    /// <summary>
    /// Single place where layer names live, so no script has to hardcode layer indices.
    /// </summary>
    public static class GameLayers
    {
        public const string GroundName = "Ground";
        public const string PlayerName = "Player";
        public const string EnemyName = "Enemy";

        public static LayerMask Ground => LayerMask.GetMask(GroundName);
        public static LayerMask Player => LayerMask.GetMask(PlayerName);
        public static LayerMask Enemy => LayerMask.GetMask(EnemyName);
    }
}
