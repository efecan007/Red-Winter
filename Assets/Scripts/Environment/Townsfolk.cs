using DarkFantasy.Core;
using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// Ambient villager: wanders back and forth around its spawn point, pausing now and then.
    /// Uses a tiny frame-flipping animator instead of an Animator, since it only has two loops.
    /// Villagers never block the player.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer))]
    public class Townsfolk : MonoBehaviour
    {
        public const string LayerName = "NPC";

        [Header("Animation")]
        [SerializeField] private Sprite[] idleFrames = new Sprite[0];
        [SerializeField] private Sprite[] walkFrames = new Sprite[0];
        [SerializeField, Min(1f)] private float framesPerSecond = 10f;

        [Header("Wandering")]
        [SerializeField, Min(0f)] private float walkSpeed = 1.2f;
        [Tooltip("How far left and right of the spawn point the villager may roam.")]
        [SerializeField, Min(0f)] private float wanderRadius = 3f;
        [SerializeField] private Vector2 walkDurationRange = new Vector2(1.5f, 4f);
        [SerializeField] private Vector2 idleDurationRange = new Vector2(2f, 5f);

        private Rigidbody2D _body;
        private SpriteRenderer _renderer;
        private float _homeX;
        private int _direction;
        private float _stateEndsAt;
        private float _frameClock;
        private Sprite[] _currentFrames;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _renderer = GetComponent<SpriteRenderer>();
            _body.freezeRotation = true;
            _homeX = transform.position.x;

            IgnorePlayerCollisions();
            StartIdle();
        }

        private static void IgnorePlayerCollisions()
        {
            int npcLayer = LayerMask.NameToLayer(LayerName);
            int playerLayer = LayerMask.NameToLayer(GameLayers.PlayerName);
            if (npcLayer < 0)
            {
                return;
            }

            int enemyLayer = LayerMask.NameToLayer(GameLayers.EnemyName);

            Physics2D.IgnoreLayerCollision(npcLayer, npcLayer, true);
            if (playerLayer >= 0)
            {
                Physics2D.IgnoreLayerCollision(npcLayer, playerLayer, true);
            }

            if (enemyLayer >= 0)
            {
                Physics2D.IgnoreLayerCollision(npcLayer, enemyLayer, true);
            }
        }

        private void Update()
        {
            if (Time.time >= _stateEndsAt)
            {
                if (_direction == 0) StartWalking();
                else StartIdle();
            }

            // Turn back at the edge of the roaming area.
            float fromHome = transform.position.x - _homeX;
            if (_direction != 0 && Mathf.Abs(fromHome) >= wanderRadius && Mathf.Sign(fromHome) == _direction)
            {
                StartIdle();
            }

            Animate();
        }

        private void FixedUpdate()
        {
            Vector2 velocity = _body.linearVelocity;
            velocity.x = _direction * walkSpeed;
            _body.linearVelocity = velocity;
        }

        private void StartIdle()
        {
            _direction = 0;
            _stateEndsAt = Time.time + Random.Range(idleDurationRange.x, idleDurationRange.y);
            SetFrames(idleFrames);
        }

        private void StartWalking()
        {
            float fromHome = transform.position.x - _homeX;
            // Prefer heading back towards home when near the edge.
            _direction = Mathf.Abs(fromHome) > wanderRadius * 0.5f ? -(int)Mathf.Sign(fromHome) : (Random.value < 0.5f ? -1 : 1);
            _stateEndsAt = Time.time + Random.Range(walkDurationRange.x, walkDurationRange.y);
            _renderer.flipX = _direction < 0;
            SetFrames(walkFrames.Length > 0 ? walkFrames : idleFrames);
        }

        private void SetFrames(Sprite[] frames)
        {
            if (_currentFrames == frames)
            {
                return;
            }

            _currentFrames = frames;
            _frameClock = Random.value; // desync villagers from each other
        }

        private void Animate()
        {
            if (_currentFrames == null || _currentFrames.Length == 0)
            {
                return;
            }

            _frameClock += Time.deltaTime * framesPerSecond;
            int index = (int)_frameClock % _currentFrames.Length;
            _renderer.sprite = _currentFrames[index];
        }

        private void OnDrawGizmosSelected()
        {
            float homeX = Application.isPlaying ? _homeX : transform.position.x;
            Gizmos.color = Color.yellow;
            Vector3 y = Vector3.up * transform.position.y;
            Gizmos.DrawLine(new Vector3(homeX - wanderRadius, 0f) + y, new Vector3(homeX + wanderRadius, 0f) + y);
        }
    }
}
