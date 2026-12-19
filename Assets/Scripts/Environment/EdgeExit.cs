using DarkFantasy.Core;
using DarkFantasy.Managers;
using DarkFantasy.Player;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Environment
{
    /// <summary>
    /// The way on at the right end of a level: once it is open (here: the hero has the rifle) an
    /// arrow points to it, and walking into it marks the level done and loads the next one.
    /// </summary>
    public class EdgeExit : MonoBehaviour
    {
        [Tooltip("Walking past this x (world) leaves the level.")]
        [SerializeField] private float exitX = 34f;
        [Tooltip("Ground height, for the arrow.")]
        [SerializeField] private float groundY = 1f;
        [SerializeField] private string nextScene = "";
        [Tooltip("Level marked completed on leaving (0: none).")]
        [SerializeField] private int completesLevel = 0;
        [Tooltip("On: open only once the hero has the rifle.")]
        [SerializeField] private bool needsRifle = true;
        [SerializeField] private Font font = null;
        [SerializeField] private string label = "DEVAM";

        private PlayerController _player;
        private SpriteRenderer _arrow;
        private Text _label;
        private bool _leaving;

        public bool IsOpen => !needsRifle || WeaponInventory.HasRifle;

        private void Start()
        {
            _player = FindFirstObjectByType<PlayerController>();
            var go = new GameObject("Arrow");
            go.transform.SetParent(transform, false);
            _arrow = go.AddComponent<SpriteRenderer>();
            _arrow.sprite = WorldUi.Triangle();
            _arrow.color = new Color(1f, 0.85f, 0.3f, 1f);
            _arrow.sortingOrder = 20;
            go.transform.localScale = Vector3.one * 0.6f;
            // The triangle points down; turn it to point right.
            go.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            _label = WorldUi.MakeText(transform, "Label", 1f, new Color(1f, 0.95f, 0.8f), font);
            _label.text = string.Empty;
        }

        private void Update()
        {
            bool open = IsOpen && !_leaving;
            _arrow.enabled = open;
            _label.text = open ? label : string.Empty;
            if (!open) return;

            float bob = Mathf.Sin(Time.time * 5f) * 0.2f;
            _arrow.transform.position = new Vector3(exitX - 1.2f + bob, groundY + 2.2f, 0f);
            _label.transform.position = new Vector3(exitX - 1.6f, groundY + 3.4f, 0f);

            bool playing = !GameManager.Exists || GameManager.Instance.State == GameState.Playing;
            if (playing && _player != null && _player.transform.position.x >= exitX)
            {
                Leave();
            }
        }

        private void Leave()
        {
            _leaving = true;
            if (completesLevel > 0) LevelProgress.MarkCompleted(completesLevel);
            if (GameManager.Exists && !string.IsNullOrEmpty(nextScene))
            {
                GameManager.Instance.SetState(GameState.Cutscene);
                GameManager.Instance.LoadLevel(nextScene);
            }
        }
    }
}
