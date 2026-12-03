using UnityEngine;

namespace Horango.Input
{
    /// <summary>
    /// 입력 창구. 장치(키보드·마우스 / 게임패드 / 자동 시연 / 나중에 터치)를 모아 게임 행동(<see cref="GameAction"/>)으로 읽는다.
    /// 게임 코드는 여기서 행동만 묻는다: <c>Held(GameAction.Attack)</c>, <c>Pressed(GameAction.Craft)</c>.
    /// </summary>
    public sealed class InputReader
    {
        /// <summary>자동 시연이 대신 누르는 입력.</summary>
        public readonly ScriptedInput Scripted = new ScriptedInput();

        readonly IInputSource[] devices = { new KeyboardMouseInput(), new GamepadInput() };

        /// <summary>이동 (x: 오른쪽 +, y: 앞 +). 대신 누르는 이동이 있으면 그것만.</summary>
        public Vector2 ReadMove()
        {
            if (Scripted.MoveOverride.HasValue) return Scripted.MoveOverride.Value;
            var v = devices[0].Move;
            for (int i = 1; i < devices.Length; i++) v += devices[i].Move;
            return v;
        }

        /// <summary>누르고 있는 동안 true (어느 장치든).</summary>
        public bool Held(GameAction a)
        {
            if (Scripted.Held(a)) return true;
            foreach (var d in devices) if (d.Held(a)) return true;
            return false;
        }

        /// <summary>이번 프레임에 눌렀으면 true (어느 장치든).</summary>
        public bool Pressed(GameAction a)
        {
            if (Scripted.Pressed(a)) return true;
            foreach (var d in devices) if (d.Pressed(a)) return true;
            return false;
        }
    }
}
