using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>키보드·마우스 → 게임 행동.</summary>
    public sealed class KeyboardMouseInput : IInputSource
    {
        static Keyboard Kb => Keyboard.current;
        static Mouse Ms => Mouse.current;

        static bool Down(Key k) => Kb != null && Kb[k].wasPressedThisFrame;
        static bool On(Key k) => Kb != null && Kb[k].isPressed;
        static bool OverUi => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        static bool Click => Ms != null && Ms.leftButton.wasPressedThisFrame && !OverUi;
        static float Scroll => Ms != null ? Ms.scroll.ReadValue().y : 0f;

        public Vector2 Move
        {
            get
            {
                float x = 0, y = 0;
                if (On(Key.A) || On(Key.LeftArrow)) x -= 1;
                if (On(Key.D) || On(Key.RightArrow)) x += 1;
                if (On(Key.W) || On(Key.UpArrow)) y += 1;
                if (On(Key.S) || On(Key.DownArrow)) y -= 1;
                return new Vector2(x, y);
            }
        }

        public bool Held(GameAction a) => a switch
        {
            GameAction.Interact => On(Key.E),
            GameAction.Attack => On(Key.Space) || Click,
            _ => false,
        };

        public bool Pressed(GameAction a) => a switch
        {
            GameAction.Interact => Down(Key.E),
            GameAction.Attack => Down(Key.Space) || Click,
            GameAction.Inventory => Down(Key.Tab) || Down(Key.I),
            GameAction.Craft => Down(Key.C),
            GameAction.Build => Down(Key.B),
            GameAction.Cancel => Down(Key.Escape),
            GameAction.Save => Down(Key.F5),
            GameAction.NewGame => Down(Key.F9),
            GameAction.BuildNext => Down(Key.E) || (Ms != null && Scroll < 0),
            GameAction.BuildPrev => Down(Key.Q) || (Ms != null && Scroll > 0),
            GameAction.BuildRotate => Down(Key.R),
            GameAction.Demolish => Down(Key.X),
            GameAction.DepositAll => Down(Key.Q),
            GameAction.TouchMode => Down(Key.F2),
            _ => false,
        };
    }
}
