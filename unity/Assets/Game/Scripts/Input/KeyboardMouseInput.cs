using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>
    /// 키보드·마우스 → 게임 행동. 방향키를 한 번 누르면 걷기, 같은 방향키를 빨리 두 번 누르면 달리기(방향키를 다 떼면 풀림).
    /// 두 번 누름·뗌은 <b>매 프레임</b> 본다 — 이동을 읽을 때(<see cref="Move"/>, 매 프레임 불림)마다 확인해서,
    /// 걷지 않는 프레임에 뗀 것도 놓치지 않게 (12-04 버그: 움직일 때만 봐서 뗀 걸 놓치고 달리기가 계속 켜져 있었음).
    /// </summary>
    public sealed class KeyboardMouseInput : IInputSource
    {
        static readonly Key[] MoveKeys = { Key.W, Key.A, Key.S, Key.D, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow };
        /// <summary>두 번 누름으로 보는 간격(초).</summary>
        public static float DoubleTapWindow = 0.3f;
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
                if (k == lastKey && Time.unscaledTime - lastTap < DoubleTapWindow) running = true;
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
                Poll();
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
            GameAction.Block => On(Key.F) || (Ms != null && Ms.rightButton.isPressed && !OverUi),
            _ => false,
        };

        bool RunHeld() { Poll(); return running; }

        public void Tick() => Poll();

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
            GameAction.NewGame => Down(Key.F9),
            GameAction.BuildNext => Down(Key.E) || (Ms != null && Scroll < 0),
            GameAction.BuildPrev => Down(Key.Q) || (Ms != null && Scroll > 0),
            GameAction.BuildRotate => Down(Key.R),
            GameAction.Demolish => Down(Key.X),
            GameAction.DepositAll => Down(Key.Q),
            GameAction.TouchMode => Down(Key.F2),
            GameAction.ToonLook => Down(Key.F3),
            GameAction.CameraView => Down(Key.F4),
            GameAction.Roll => Down(Key.LeftShift) || Down(Key.RightShift),
            GameAction.Skill1 => Down(Key.Q),
            GameAction.Skill2 => Down(Key.R),
            GameAction.Skill3 => Down(Key.G),
            _ => false,
        };
    }
}
