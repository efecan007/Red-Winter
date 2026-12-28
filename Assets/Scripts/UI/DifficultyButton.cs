using DarkFantasy.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// "◀ ZORLUK: KOLAY ▶": a click, a tap, Enter or the left / right arrow switches between easy and
    /// hard. Made at run time by <see cref="GameScreensUI"/> for the settings and the pause screen.
    /// </summary>
    public class DifficultyButton : Button
    {
        // Large enough for a thumb.
        public static readonly Vector2 Size = new Vector2(230f, 24f);

        private Text _text;
        private Color _lit;
        private bool _on;

        /// <summary>A new one that looks like the text button given.</summary>
        public static DifficultyButton Create(Transform parent, Text like, ColorBlock look, Vector2 position)
        {
            var go = new GameObject("Difficulty", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = Size;

            Text text = go.AddComponent<Text>();
            text.font = like.font;
            text.fontSize = like.fontSize;
            text.color = like.color;
            text.material = like.material;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = true;
            if (like.TryGetComponent(out Outline outline))
            {
                Outline mine = go.AddComponent<Outline>();
                mine.effectColor = outline.effectColor;
                mine.effectDistance = outline.effectDistance;
            }

            var button = go.AddComponent<DifficultyButton>();
            button._text = text;
            // Drawn here, not tinted by the button: a tint would muddy the colour of the word.
            button.transition = Transition.None;
            button._lit = look.highlightedColor;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(Switch);
            button.Write();
            return button;
        }

        private static void Switch() => Difficulty.IsHard = !Difficulty.IsHard;

        protected override void OnEnable()
        {
            base.OnEnable();
            Difficulty.Changed += Write;
            Write();
        }

        protected override void OnDisable()
        {
            Difficulty.Changed -= Write;
            base.OnDisable();
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir == MoveDirection.Left || eventData.moveDir == MoveDirection.Right) Switch();
            else base.OnMove(eventData);
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            _on = state == SelectionState.Highlighted || state == SelectionState.Selected || state == SelectionState.Pressed;
            Write();
        }

        private void Write()
        {
            if (_text == null) return;
            string word = Difficulty.IsHard ? "#FF5A48" : "#8FD07A";
            string arrow = "#" + ColorUtility.ToHtmlStringRGB(_on ? _lit : _text.color);
            _text.text = $"<color={arrow}>◀</color>  ZORLUK: <color={word}>{Difficulty.Name}</color>  <color={arrow}>▶</color>";
        }
    }
}
