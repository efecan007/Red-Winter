using DarkFantasy.Core;
using UnityEngine;

namespace DarkFantasy.Player
{
    /// <summary>
    /// The rifle slung across the hero's back, behind the carried shield. It follows the back the
    /// way the shield does (walking, attack frames); while the shield is in his hands it stays where
    /// the shield hangs at rest. Shown only once the hero owns it (<see cref="WeaponInventory"/>).
    /// Runs after the rig and the shield have placed things this frame.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class BackRifle : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer rifle = null;
        [SerializeField] private SpriteRenderer shield = null;
        [Tooltip("Shield sorting order while it hangs on the back.")]
        [SerializeField] private int carriedShieldOrder = 8;
        [Tooltip("Where the shield's bottom-centre hangs at rest (units, in the hero's frame).")]
        [SerializeField] private Vector2 restShieldPosition = new Vector2(-0.201f, 0.579f);
        [Tooltip("The rifle's centre from the shield's bottom-centre, in the shield's frame.")]
        [SerializeField] private Vector2 offset = new Vector2(-0.25f, 0.95f);
        [Tooltip("Rifle angle against the shield's: barrel up over the shoulder.")]
        [SerializeField] private float angle = 115f;
        [SerializeField] private int sortingOrder = 7;

        private PlayerRifle _inHands;

        private void Awake()
        {
            _inHands = GetComponentInParent<PlayerRifle>();
        }

        private void OnEnable()
        {
            WeaponInventory.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            WeaponInventory.Changed -= Refresh;
        }

        private void Refresh()
        {
            if (rifle != null) rifle.enabled = WeaponInventory.HasRifle;
        }

        private void LateUpdate()
        {
            if (rifle == null || !WeaponInventory.HasRifle)
            {
                if (rifle != null) rifle.enabled = false;
                return;
            }

            Vector2 basePosition = restShieldPosition;
            float baseAngle = 0f;
            bool shown = true;
            if (shield != null)
            {
                // The shield is hidden in the roll frames: so is the rifle.
                shown = shield.enabled;
                if (shield.sortingOrder == carriedShieldOrder)
                {
                    basePosition = shield.transform.localPosition;
                    baseAngle = shield.transform.localEulerAngles.z;
                }
            }

            // Off the back while it is in his hands (the drawn frames show it there).
            rifle.enabled = shown && (_inHands == null || !_inHands.IsOut);
            Quaternion turn = Quaternion.Euler(0f, 0f, baseAngle);
            Vector3 position = (Vector3)basePosition + turn * (Vector3)offset;
            rifle.transform.localPosition = position;
            rifle.transform.localRotation = Quaternion.Euler(0f, 0f, baseAngle + angle);
            rifle.sortingOrder = sortingOrder;
        }
    }
}
