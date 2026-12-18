using UnityEngine;

namespace Horango.Input
{
    /// <summary>
    /// 입력 창구. 장치(키보드·마우스 / 게임패드 / 화면 터치 / 자동 시연)를 모아 게임 행동(<see cref="GameAction"/>)으로 읽는다.
    /// 게임 코드는 여기서 행동만 묻는다: <c>Held(GameAction.Attack)</c>, <c>Pressed(GameAction.Craft)</c>.
    /// </summary>
    public sealed class InputReader
    {
        /// <summary>자동 시연이 대신 누르는 입력.</summary>
        public readonly ScriptedInput Scripted = new ScriptedInput();

        /// <summary>화면 조이스틱·버튼 (UI/TouchControls 가 채움).</summary>
        public readonly TouchInput Touch = new TouchInput();

        /// <summary>일시정지 메뉴·타이틀이 떠 있는 동안 true — 게임 쪽에는 아무 입력도 넘기지 않는다 (메뉴는 장치를 직접 읽는다, UI/MenuScreen 의 MenuNav).</summary>
        public bool Blocked;

        readonly IInputSource[] devices;

        public InputReader() => devices = new IInputSource[] { new KeyboardMouseInput(), new GamepadInput(), Touch };

        /// <summary>매 프레임 맨 먼저 (GameApp): 장치마다 상태 갱신 (키를 뗀 프레임 등을 놓치지 않게).</summary>
        public void Tick()
        {
            foreach (var d in devices) d.Tick();
        }

        /// <summary>이동 (x: 오른쪽 +, y: 앞 +). 대신 누르는 이동이 있으면 그것만.</summary>
        public Vector2 ReadMove()
        {
            if (Blocked) return Vector2.zero;
            if (Scripted.MoveOverride.HasValue) return Scripted.MoveOverride.Value;
            var v = devices[0].Move;
            for (int i = 1; i < devices.Length; i++) v += devices[i].Move;
            return v;
        }

        /// <summary>누르고 있는 동안 true (어느 장치든).</summary>
        public bool Held(GameAction a)
        {
            if (Blocked) return false;
            if (Scripted.Held(a)) return true;
            foreach (var d in devices) if (d.Held(a)) return true;
            return false;
        }

        /// <summary>이번 프레임에 눌렀으면 true (어느 장치든).</summary>
        public bool Pressed(GameAction a)
        {
            if (Blocked) return false;
            if (Scripted.Pressed(a)) return true;
            foreach (var d in devices) if (d.Pressed(a)) return true;
            return false;
        }
    }
}
