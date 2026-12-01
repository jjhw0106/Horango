using UnityEngine;
using UnityEngine.InputSystem;

namespace Primal.Input
{
    /// <summary>키보드(WASD·방향키) + 게임패드를 하나로 읽는다. 이동은 x 동쪽 +, y 북쪽(화면 위) +.</summary>
    public sealed class InputReader
    {
        public Vector2 ReadMove()
        {
            float x = 0, y = 0;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) x -= 1;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) x += 1;
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) y += 1;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) y -= 1;
            }
            var pad = Gamepad.current;
            if (pad != null) { var v = pad.leftStick.ReadValue(); x += v.x; y += v.y; }
            return new Vector2(x, y);
        }

        /// <summary>상호작용(캐기·줍기): E 또는 스페이스, 게임패드 A</summary>
        public bool Interact => (Keyboard.current?.eKey.wasPressedThisFrame ?? false) || (Keyboard.current?.spaceKey.wasPressedThisFrame ?? false)
            || (Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false);
    }
}
