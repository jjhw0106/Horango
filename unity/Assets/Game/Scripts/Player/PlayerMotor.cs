using Horango.Core;
using Horango.Input;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>이동: 입력 → 칸 지도 위 걷기, 몸 돌리기, 달리기/서기 동작. (나중에 구르기·달리기도 여기)</summary>
    public sealed class PlayerMotor
    {
        readonly PlayerController p;
        public bool Moving { get; private set; }

        public PlayerMotor(PlayerController controller) => p = controller;

        public void Tick(float dt)
        {
            // 휘두르는 중에는 멈춤
            var raw = p.Input.ReadMove();
            var d = Movement.NormalizeInput(raw.x, raw.y);
            Moving = (d.X != 0 || d.Z != 0) && !p.View.Busy;
            if (Moving)
            {
                p.Pos = Movement.Move(p.State.Map, p.Pos, d.X * Movement.PlayerSpeed * dt, d.Z * Movement.PlayerSpeed * dt);
                p.Yaw = Mathf.MoveTowardsAngle(p.Yaw, Mathf.Atan2(d.X, d.Z) * Mathf.Rad2Deg, 900f * dt);
            }
            p.View.Loop(Moving ? "Running_A" : "Idle");
            p.Apply();
        }
    }
}
