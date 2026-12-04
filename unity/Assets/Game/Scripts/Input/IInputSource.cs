using UnityEngine;

namespace Horango.Input
{
    /// <summary>입력 장치 하나(키보드·마우스 / 게임패드 / 화면 터치 / 자동 시연).</summary>
    public interface IInputSource
    {
        /// <summary>이동 (x: 오른쪽 +, y: 앞 +). 없으면 0.</summary>
        Vector2 Move { get; }

        /// <summary>누르고 있는 동안 true. (마우스 왼쪽 클릭은 누른 순간 한 번만 — 공격이 UI 클릭과 겹치지 않게)</summary>
        bool Held(GameAction action);

        /// <summary>이번 프레임에 눌렀으면 true.</summary>
        bool Pressed(GameAction action);

        /// <summary>매 프레임 한 번 (GameApp → InputReader.Tick): 두 번 누름·뗌 같은 상태를 갱신. 게임이 묻지 않는 프레임에도 놓치지 않게.</summary>
        void Tick() { }
    }
}
