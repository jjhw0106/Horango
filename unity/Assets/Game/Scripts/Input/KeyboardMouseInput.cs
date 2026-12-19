using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>
    /// 키보드·마우스 → 게임 행동. 방향키 = 걷기, Shift 를 누르고 있는 동안 = 달리기, Ctrl = 구르기 (보드 w16 —
    /// 12-19 전까지는 같은 방향키 두 번 = 달리기·Shift = 구르기였음).
    /// </summary>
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
            GameAction.Run => On(Key.LeftShift) || On(Key.RightShift),
            GameAction.Block => On(Key.F) || (Ms != null && Ms.rightButton.isPressed && !OverUi),
            _ => false,
        };

        public bool Pressed(GameAction a) => a switch
        {
            GameAction.Interact => Down(Key.E),
            GameAction.Attack => Down(Key.Space) || Click,
            GameAction.Inventory => Down(Key.I),
            GameAction.Target => Down(Key.Tab),
            >= GameAction.Quick1 and <= GameAction.Quick8 => Down(Key.Digit1 + (a - GameAction.Quick1)),
            GameAction.Craft => Down(Key.C),
            GameAction.Mercs => Down(Key.M),
            GameAction.Pause => Down(Key.Escape),
            GameAction.Build => Down(Key.B),
            GameAction.Cancel => Down(Key.Escape),
            GameAction.Save => Down(Key.F5),
            GameAction.Discard => Down(Key.Delete),
            GameAction.NewGame => Down(Key.F9),
            GameAction.BuildNext => Down(Key.E) || (Ms != null && Scroll < 0),
            GameAction.BuildPrev => Down(Key.Q) || (Ms != null && Scroll > 0),
            GameAction.BuildRotate => Down(Key.R),
            GameAction.Demolish => Down(Key.X),
            GameAction.DepositAll => Down(Key.Q),
            GameAction.TouchMode => Down(Key.F2),
            GameAction.ToonLook => Down(Key.F3),
            GameAction.CameraView => Down(Key.F4),
            GameAction.LookStyle => Down(Key.F6),
            GameAction.Roll => Down(Key.LeftCtrl) || Down(Key.RightCtrl),
            GameAction.Skill1 => Down(Key.Q),
            GameAction.Skill2 => Down(Key.R),
            GameAction.Skill3 => Down(Key.G),
            _ => false,
        };
    }
}
