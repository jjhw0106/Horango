using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>키보드·마우스 → 게임 행동. 달리기 = 같은 방향키를 빨리 두 번(누르고 있는 동안, 방향키를 다 떼면 풀림).</summary>
    public sealed class KeyboardMouseInput : IInputSource
    {
        static readonly Key[] MoveKeys = { Key.W, Key.A, Key.S, Key.D, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow };
        const float DoubleTap = 0.3f;
        Key lastKey = Key.None;
        float lastTap = -1;
        bool running;
        int polled = -1;

        /// <summary>프레임마다 한 번: 방향키 두 번 누름 보기.</summary>
        void Poll()
        {
            if (polled == Time.frameCount) return;
            polled = Time.frameCount;
            if (Kb == null) { running = false; return; }
            bool any = false;
            foreach (var k in MoveKeys)
            {
                if (Kb[k].isPressed) any = true;
                if (!Kb[k].wasPressedThisFrame) continue;
                if (k == lastKey && Time.unscaledTime - lastTap < DoubleTap) running = true;
                lastKey = k;
                lastTap = Time.unscaledTime;
            }
            if (!any) running = false;
        }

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
            GameAction.Run => RunHeld(),
            _ => false,
        };

        bool RunHeld() { Poll(); return running; }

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
            GameAction.Roll => Down(Key.LeftShift) || Down(Key.RightShift),
            _ => false,
        };
    }
}
