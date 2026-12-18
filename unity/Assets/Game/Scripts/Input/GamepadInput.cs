using UnityEngine;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>게임패드 → 게임 행동 (패드가 없으면 아무것도 안 들어옴). 달리기 = 왼쪽 스틱 누르기(스틱을 놓을 때까지).</summary>
    public sealed class GamepadInput : IInputSource
    {
        static Gamepad Pad => Gamepad.current;
        bool running;
        int polled = -1;

        bool RunHeld()
        {
            if (polled != Time.frameCount)
            {
                polled = Time.frameCount;
                if (Pad == null) running = false;
                else
                {
                    if (Pad.leftStickButton.wasPressedThisFrame) running = true;
                    if (Pad.leftStick.ReadValue().magnitude < 0.2f) running = false;
                }
            }
            return running;
        }

        public void Tick() => RunHeld();

        // 이동을 읽을 때도 달리기 상태 갱신 — 스틱을 놓은 프레임을 놓치지 않게
        public Vector2 Move { get { RunHeld(); return Pad != null ? Pad.leftStick.ReadValue() : Vector2.zero; } }

        public bool Held(GameAction a) => Pad != null && a switch
        {
            GameAction.Interact => Pad.buttonWest.isPressed,
            GameAction.Attack => Pad.buttonSouth.isPressed,
            GameAction.Run => RunHeld(),
            GameAction.Block => Pad.leftTrigger.isPressed,
            _ => false,
        };

        public bool Pressed(GameAction a) => Pad != null && a switch
        {
            GameAction.Interact => Pad.buttonWest.wasPressedThisFrame,
            GameAction.Attack => Pad.buttonSouth.wasPressedThisFrame,
            GameAction.Inventory => Pad.buttonNorth.wasPressedThisFrame,
            GameAction.Craft => Pad.selectButton.wasPressedThisFrame,
            GameAction.Build => Pad.rightShoulder.wasPressedThisFrame,
            GameAction.Cancel => Pad.buttonEast.wasPressedThisFrame,
            GameAction.Pause => Pad.startButton.wasPressedThisFrame,
            GameAction.DepositAll => Pad.leftShoulder.wasPressedThisFrame,
            GameAction.Roll => Pad.rightTrigger.wasPressedThisFrame,
            GameAction.Target => Pad.rightStickButton.wasPressedThisFrame,
            GameAction.Quick1 => Pad.dpad.up.wasPressedThisFrame,
            GameAction.Quick2 => Pad.dpad.right.wasPressedThisFrame,
            GameAction.Quick3 => Pad.dpad.down.wasPressedThisFrame,
            GameAction.Quick4 => Pad.dpad.left.wasPressedThisFrame,
            _ => false,
        };
    }
}
