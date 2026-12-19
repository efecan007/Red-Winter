using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// The red star of the title menu: it sits to the left of whichever menu button is selected
    /// (or under the mouse) and pulses gently. Hidden when no menu button is selected.
    /// </summary>
    public class MenuSelectionMarker : MonoBehaviour
    {
        [SerializeField] private RectTransform marker = null;
        [SerializeField] private Button[] buttons = new Button[0];
        [SerializeField, Min(0f)] private float pulse = 0.08f;
        [SerializeField, Min(0.1f)] private float pulseSpeed = 4f;

        private int _hovered = -1;

        private void Awake()
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                int index = i;
                var trigger = buttons[i].gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                // Hovering moves the selection too, so the keyboard and the mouse never disagree.
                enter.callback.AddListener(_ => { _hovered = index; EventSystem.current?.SetSelectedGameObject(buttons[index].gameObject); });
                trigger.triggers.Add(enter);
            }
        }

        private void Update()
        {
            if (marker == null) return;

            int index = -1;
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && buttons[i].gameObject == selected) index = i;
            }

            if (index < 0 && _hovered >= 0 && _hovered < buttons.Length) index = _hovered;
            bool show = index >= 0 && buttons[index].gameObject.activeInHierarchy;
            marker.gameObject.SetActive(show);
            if (!show) return;

            var target = (RectTransform)buttons[index].transform;
            float middle = (target.anchorMin.y + target.anchorMax.y) / 2f;
            float half = (marker.anchorMax.y - marker.anchorMin.y) / 2f;
            marker.anchorMin = new Vector2(marker.anchorMin.x, middle - half);
            marker.anchorMax = new Vector2(marker.anchorMax.x, middle + half);
            marker.localScale = Vector3.one * (1f + pulse * Mathf.Sin(Time.unscaledTime * pulseSpeed));
        }
    }
}
