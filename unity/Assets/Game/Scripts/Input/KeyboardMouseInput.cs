using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>
    /// 키보드·마우스 → 게임 행동. 방향키 = 걷기, Shift 를 짧게 눌렀다 떼면 = 구르기, 길게 누르고 있으면 = 달리기 (12-19 사용자).
    /// 한 번 누른 Shift 는 둘 중 하나만 된다 — 구르고 나서 달리는 일이 없게, 구르기는 "뗄 때" 나가고 달리기는 <see cref="ShiftTapTime"/> 를 넘겨야 시작한다.
    /// Ctrl 은 누르자마자 구르기(기다림 없음).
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

        /// <summary>
        /// Shift 를 이 시간(초, 실제 시간) 안에 떼면 구르기, 넘겨서 누르고 있으면 그때부터 달리기.
        /// 짧게 잡으면 느긋하게 톡 누른 것이 달리기로 넘어가 구르기가 안 나가고, 길게 잡으면 달리기가 늦게 붙는다.
        /// </summary>
        public const float ShiftTapTime = 0.22f;
        float shiftDownAt = -1f;   // Shift 를 누른 시각 (안 누르고 있으면 -1)
        bool shiftRun;             // 이번 누름이 달리기로 넘어갔다
        bool shiftTap;             // 이번 프레임에 짧게 눌렀다 뗐다

        public void Tick()
        {
            shiftTap = false;
            float now = Time.unscaledTime;   // 타격 멈칫(시간 느려짐) 중에도 손가락 박자는 실제 시간
            if (On(Key.LeftShift) || On(Key.RightShift))
            {
                if (shiftDownAt < 0f) { shiftDownAt = now; shiftRun = false; }
                else if (!shiftRun && now - shiftDownAt >= ShiftTapTime) shiftRun = true;
            }
            else if (shiftDownAt >= 0f)
            {
                shiftTap = !shiftRun;
                shiftDownAt = -1f;
                shiftRun = false;
            }
        }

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
            GameAction.Run => shiftRun,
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
            GameAction.Roll => shiftTap || Down(Key.LeftCtrl) || Down(Key.RightCtrl),
            GameAction.Skill1 => Down(Key.Q),
            GameAction.Skill2 => Down(Key.R),
            GameAction.Skill3 => Down(Key.G),
            _ => false,
        };
    }
}
