using DarkFantasy.Player;
using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// A standing character that keeps turning to face the hero (its art faces right) and
    /// breathes a little. Nothing else: no collider, no talk.
    /// </summary>
    public class FaceHero : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer sprite;
        [SerializeField] private float breathe = 0.012f;

        private Transform _hero;

        private void Start()
        {
            if (sprite == null) sprite = GetComponentInChildren<SpriteRenderer>();
            PlayerController hero = FindFirstObjectByType<PlayerController>();
            if (hero != null) _hero = hero.transform;
        }

        private void Update()
        {
            if (sprite == null) return;
            if (_hero != null && Mathf.Abs(_hero.position.x - transform.position.x) > 0.3f)
            {
                sprite.flipX = _hero.position.x < transform.position.x;
            }

            float s = 1f + Mathf.Sin(Time.time * 1.7f) * breathe;
            sprite.transform.localScale = new Vector3(1f, s, 1f);
        }
    }
}
