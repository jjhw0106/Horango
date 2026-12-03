using System.Collections.Generic;
using UnityEngine;

namespace Horango.Input
{
    /// <summary>
    /// 코드가 대신 누르는 입력 (자동 시연 DemoDirector). Move 가 정해져 있으면 다른 장치의 이동은 무시한다.
    /// 누르고 있다고 정한 행동은 Held·Pressed 둘 다 true.
    /// </summary>
    public sealed class ScriptedInput : IInputSource
    {
        readonly HashSet<GameAction> held = new HashSet<GameAction>();

        /// <summary>null 이면 이동을 대신하지 않음.</summary>
        public Vector2? MoveOverride;

        public Vector2 Move => MoveOverride ?? Vector2.zero;

        public void Hold(GameAction a, bool on)
        {
            if (on) held.Add(a);
            else held.Remove(a);
        }

        public bool Held(GameAction a) => held.Contains(a);
        public bool Pressed(GameAction a) => held.Contains(a);
    }
}
