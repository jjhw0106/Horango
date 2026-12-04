using UnityEngine;
using UnityEngine.InputSystem;

namespace Horango.Input
{
    /// <summary>게임패드 → 게임 행동 (패드가 없으면 아무것도 안 들어옴).</summary>
    public sealed class GamepadInput : IInputSource
    {
        static Gamepad Pad => Gamepad.current;

        public Vector2 Move => Pad != null ? Pad.leftStick.ReadValue() : Vector2.zero;

        public bool Held(GameAction a) => Pad != null && a switch
        {
            GameAction.Interact => Pad.buttonWest.isPressed,
            GameAction.Attack => Pad.buttonSouth.isPressed,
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
            GameAction.DepositAll => Pad.leftShoulder.wasPressedThisFrame,
            _ => false,
        };
    }
}
