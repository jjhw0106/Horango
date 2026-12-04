using Horango.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 동그란 터치 버튼 하나: 누르면 <see cref="TouchInput.Down"/>, 떼면 Up. 어떤 행동인지·글자는 상황에 따라 바뀐다
    /// (예: 건축 모드에서 공격 → 짓기).
    /// </summary>
    public sealed class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        static readonly Color Idle = new Color(0.16f, 0.12f, 0.08f, 0.62f), Press = new Color(0.78f, 0.55f, 0.24f, 0.9f);

        TouchInput input;
        Image bg;
        Text label;
        bool down;

        public GameAction Action { get; private set; }
        public string Label => label.text;

        public static TouchButton Create(Transform parent, TouchInput input, float size, int fontSize)
        {
            var img = UiKit.Panel("TouchButton", parent, null, null);
            img.sprite = UiKit.Circle;
            img.type = Image.Type.Simple;
            img.color = Idle;
            img.raycastTarget = true;
            img.rectTransform.sizeDelta = Vector2.one * size;
            var b = img.gameObject.AddComponent<TouchButton>();
            b.input = input;
            b.bg = img;
            b.label = UiKit.Label("Text", img.transform, "", fontSize, TextAnchor.MiddleCenter, true);
            b.label.rectTransform.Fill(4);
            return b;
        }

        /// <summary>행동·글자 바꾸기 (누르고 있던 중이면 먼저 뗀다).</summary>
        public void Set(GameAction action, string text)
        {
            if (action != Action && down) { input.Up(Action); down = false; bg.color = Idle; }
            Action = action;
            if (label.text != text) label.text = text;
        }

        public void OnPointerDown(PointerEventData e)
        {
            down = true;
            bg.color = Press;
            input.Down(Action);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!down) return;
            down = false;
            bg.color = Idle;
            input.Up(Action);
        }

        void OnDisable()
        {
            if (down) { down = false; input?.Up(Action); }
            if (bg != null) bg.color = Idle;
        }
    }
}
