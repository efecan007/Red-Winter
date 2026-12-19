using UnityEngine;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// Horizontally scrolling background layer. The sprite is drawn in Tiled mode several
    /// times wider than one image, and is re-centred by whole image widths as the camera
    /// moves, so it repeats forever without seams.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class ParallaxLayer : MonoBehaviour
    {
        [Tooltip("0 = fixed in the world (like the level), 1 = glued to the camera (infinitely far).")]
        [SerializeField, Range(0f, 1f)] private float parallaxFactor = 0.5f;
        [SerializeField] private Transform cameraTransform;
        [Tooltip("Re-centre by whole image widths so the layer repeats forever. Off for a single painting " +
                 "that is wide enough to cover the camera on its own.")]
        [SerializeField] private bool repeat = true;
        [Tooltip("How much the layer follows the camera vertically: 0 = fixed in the world, 1 = glued to the camera.")]
        [SerializeField, Range(0f, 1f)] private float verticalFactor = 0f;

        private float _startX;
        private float _startY;
        private float _startCameraY;
        private float _repeatWidth;

        private void Awake()
        {
            if (cameraTransform == null && UnityEngine.Camera.main != null)
            {
                cameraTransform = UnityEngine.Camera.main.transform;
            }

            _startX = transform.position.x;
            _startY = transform.position.y;
            _startCameraY = cameraTransform != null ? cameraTransform.position.y : 0f;

            SpriteRenderer spriteRenderer = GetComponent<SpriteRenderer>();
            _repeatWidth = spriteRenderer.sprite != null ? spriteRenderer.sprite.bounds.size.x * Mathf.Abs(transform.lossyScale.x) : 0f;
        }

        private void LateUpdate()
        {
            if (cameraTransform == null)
            {
                return;
            }

            float cameraX = cameraTransform.position.x;
            float x = _startX + cameraX * parallaxFactor;

            if (repeat && _repeatWidth > 0f)
            {
                // Jump by whole images so the layer always surrounds the camera.
                x += Mathf.Round((cameraX - x) / _repeatWidth) * _repeatWidth;
            }

            Vector3 position = transform.position;
            position.x = x;
            if (verticalFactor > 0f)
            {
                position.y = _startY + (cameraTransform.position.y - _startCameraY) * verticalFactor;
            }

            transform.position = position;
        }
    }
}
