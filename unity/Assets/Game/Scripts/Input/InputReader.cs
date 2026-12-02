using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>키보드·마우스·게임패드 입력을 게임 동작 이름으로 읽는다. 자동 시연(Demo)이 대신 눌러 줄 수도 있다.</summary>
    public sealed class InputReader
    {
        static Keyboard Kb => Keyboard.current;
        static Mouse Ms => Mouse.current;
        static Gamepad Pad => Gamepad.current;

        // 자동 시연용 가짜 입력
        public Vector2? FakeMove;
        public bool FakeInteract, FakeAttack;

        static bool Down(Key k) => Kb != null && Kb[k].wasPressedThisFrame;
        static bool Held(Key k) => Kb != null && Kb[k].isPressed;
        static bool OverUi => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        public Vector2 ReadMove()
        {
            if (FakeMove.HasValue) return FakeMove.Value;
            float x = 0, y = 0;
            if (Held(Key.A) || Held(Key.LeftArrow)) x -= 1;
            if (Held(Key.D) || Held(Key.RightArrow)) x += 1;
            if (Held(Key.W) || Held(Key.UpArrow)) y += 1;
            if (Held(Key.S) || Held(Key.DownArrow)) y -= 1;
            if (Pad != null) { var v = Pad.leftStick.ReadValue(); x += v.x; y += v.y; }
            return new Vector2(x, y);
        }

        /// <summary>E: 캐기(누르고 있으면 계속)·상자 열기</summary>
        public bool InteractHeld => FakeInteract || Held(Key.E) || (Pad?.buttonWest.isPressed ?? false);
        public bool Interact => FakeInteract || Down(Key.E) || (Pad?.buttonWest.wasPressedThisFrame ?? false);

        /// <summary>Space·왼쪽 클릭: 공격 (건축 모드에서는 짓기)</summary>
        public bool Attack => FakeAttack || Held(Key.Space) || (Ms != null && Ms.leftButton.wasPressedThisFrame && !OverUi) || (Pad?.buttonSouth.isPressed ?? false);

        public bool Inventory => Down(Key.Tab) || Down(Key.I) || (Pad?.buttonNorth.wasPressedThisFrame ?? false);
        public bool Craft => Down(Key.C) || (Pad?.selectButton.wasPressedThisFrame ?? false);
        public bool Build => Down(Key.B) || (Pad?.rightShoulder.wasPressedThisFrame ?? false);
        public bool Cancel => Down(Key.Escape) || (Pad?.buttonEast.wasPressedThisFrame ?? false);
        public bool Save => Down(Key.F5);
        public bool NewGame => Down(Key.F9);

        // 건축 모드
        public int BuildNext => Down(Key.E) || (Ms != null && Ms.scroll.ReadValue().y < 0) ? 1 : 0;
        public int BuildPrev => Down(Key.Q) || (Ms != null && Ms.scroll.ReadValue().y > 0) ? 1 : 0;
        public bool Rotate => Down(Key.R);
        public bool Demolish => Down(Key.X);
    }
}
