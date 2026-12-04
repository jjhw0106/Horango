using System.Collections.Generic;
using UnityEngine;

namespace Horango.Input
{
    /// <summary>
    /// 화면 터치 조작 → 게임 행동. 화면의 가상 조이스틱·버튼(<c>UI/TouchControls</c>)이 여기를 채운다.
    /// 버튼을 누른 순간은 정확히 한 프레임만 Pressed — 화면 이벤트가 프레임 중간에 와도 한 번만 잡히게,
    /// 그 프레임에 처음 물어볼 때 "새로 눌린 것"을 한꺼번에 넘겨받는다(래치).
    /// </summary>
    public sealed class TouchInput : IInputSource
    {
        readonly HashSet<GameAction> held = new HashSet<GameAction>();
        readonly HashSet<GameAction> pending = new HashSet<GameAction>();
        readonly HashSet<GameAction> pressed = new HashSet<GameAction>();
        int latchedFrame = -1;

        /// <summary>가상 조이스틱 (x: 오른쪽 +, y: 위·앞 +, 길이 0~1).</summary>
        public Vector2 Stick;

        /// <summary>조이스틱을 두 번 톡 하고 끄는 중 = 달리기 (TouchStick 이 정함).</summary>
        public bool Running;

        public Vector2 Move => Stick;

        /// <summary>버튼을 누름 (뗄 때까지 Held, 다음으로 물어보는 프레임 한 번 Pressed).</summary>
        public void Down(GameAction a)
        {
            held.Add(a);
            pending.Add(a);
        }

        public void Up(GameAction a) => held.Remove(a);

        /// <summary>터치 모드를 끄거나 창이 바뀔 때: 누르고 있던 것 모두 놓기.</summary>
        public void ReleaseAll()
        {
            held.Clear();
            pending.Clear();
            pressed.Clear();
            Stick = Vector2.zero;
            Running = false;
        }

        void Latch()
        {
            if (latchedFrame == Time.frameCount) return;
            latchedFrame = Time.frameCount;
            pressed.Clear();
            pressed.UnionWith(pending);
            pending.Clear();
        }

        // 아주 짧게 톡 친 것(같은 프레임에 누르고 뗌)도 그 프레임에는 누르고 있는 것으로 본다
        public bool Held(GameAction a) { Latch(); return (a == GameAction.Run && Running) || held.Contains(a) || pressed.Contains(a); }

        public bool Pressed(GameAction a) { Latch(); return pressed.Contains(a); }
    }
}
