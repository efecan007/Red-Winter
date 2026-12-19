using DarkFantasy.Combat;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// Extra drawn sword moves for the hero (first made for the Level 5 castle hall). With
    /// afterUsualSwings they follow the usual three swings (1, 2, 3, then these, then 1 again);
    /// without it they replace them. One move per attack press, in order and round again. The
    /// frames carry their own sword; the game's cyan slash effects run along it.
    /// </summary>
    public class HeroMoveSet : MonoBehaviour
    {
        [Tooltip("On: these moves come after the usual three swings. Off: they replace them.")]
        [SerializeField] private bool afterUsualSwings = true;
        [SerializeField] private Sprite[] frames = new Sprite[0];
        [Tooltip("One per move: which frames play before, during and after the hit.")]
        [SerializeField] private HeroRig.AttackSequence[] sequences = new HeroRig.AttackSequence[0];
        [Tooltip("One per move, same order as the sequences.")]
        [SerializeField] private MeleeAttack[] moves = new MeleeAttack[0];

        [Header("Cyan slash effects (the game's own, as in the other levels)")]
        [SerializeField] private Sprite[] move1Effect = new Sprite[0];
        [SerializeField] private Sprite[] move2Effect = new Sprite[0];
        [Tooltip("Per move: x, y (units from the feet), angle, scale of the slash, along the sword's path.")]
        [SerializeField] private Vector4[] effectPlacements = new Vector4[0];

        private void Start()
        {
            if (moves.Length == 0 || moves.Length != sequences.Length) return;

            PlayerCombat combat = GetComponent<PlayerCombat>();
            HeroRig rig = GetComponentInChildren<HeroRig>(true);
            if (combat == null || rig == null) return;

            if (afterUsualSwings)
            {
                int first = combat.AppendMoves(moves);
                rig.AppendAttackFrames(first, frames, sequences, new[] { move1Effect, move2Effect }, effectPlacements);
            }
            else
            {
                combat.UseMoves(moves, true);
                rig.UseAttackFrames(frames, sequences, true, move1Effect, move2Effect, effectPlacements);
            }
        }
    }
}
