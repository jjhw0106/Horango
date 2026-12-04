using Horango.Core;
using Horango.Fx;
using Horango.Input;
using Horango.UI;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>
    /// 이동: 입력 → 칸 지도 위 걷기·달리기, 몸 돌리기, 구르기. 기력 판단(구를 수 있나·달리기 기력)은 Core <see cref="StaminaSystem"/>.
    /// 구르기 = 누른 방향(없으면 앞)으로 RollDistance 만큼 빠르게 미끄러지며 Dodge 동작, 그동안 다른 행동 없음.
    /// </summary>
    public sealed class PlayerMotor
    {
        readonly PlayerController p;
        readonly WindLines wind;
        float rollLeft, rollSpeed;
        Vec2 rollDir;

        public bool Moving { get; private set; }
        public bool Running { get; private set; }
        public bool Rolling => rollLeft > 0;

        public PlayerMotor(PlayerController controller)
        {
            p = controller;
            wind = p.gameObject.AddComponent<WindLines>();
        }

        Vec2 InputDir()
        {
            var raw = p.Input.ReadMove();
            return Movement.NormalizeInput(raw.x, raw.y);
        }

        /// <summary>구르기 시작 (기력·쿨타임이 되면). 휘두르던 중이면 그 휘두르기는 취소.</summary>
        public bool TryRoll()
        {
            var s = p.State;
            if (Rolling || s.Dead) return false;
            if (!s.Stamina.TryRoll())
            {
                if (s.Stamina.Value < s.Data.Player.RollCost) p.Hud.Toast("기력이 모자라요", UiKit.Bad);
                return false;
            }
            var d = InputDir();
            float len = Mathf.Sqrt(d.X * d.X + d.Z * d.Z);
            rollDir = len > 0.01f ? new Vec2(d.X / len, d.Z / len) : p.Facing;
            p.Yaw = Mathf.Atan2(rollDir.X, rollDir.Z) * Mathf.Rad2Deg;
            p.CancelHit();
            float dur = p.View.OneShot("Dodge_Forward", 1.5f);
            rollLeft = Mathf.Clamp(dur * 0.8f, 0.3f, 0.6f);
            rollSpeed = s.Data.Player.RollDistance / rollLeft;
            Running = false;
            wind.On = false;
            return true;
        }

        public void Tick(float dt)
        {
            var s = p.State;
            if (Rolling)
            {
                float step = Mathf.Min(dt, rollLeft);
                rollLeft -= dt;
                p.Pos = Movement.Move(s.Map, p.Pos, rollDir.X * rollSpeed * step, rollDir.Z * rollSpeed * step);
                Moving = false;
                p.Apply();
                return;
            }

            // 휘두르는 중에는 멈춤
            var d = InputDir();
            Moving = (d.X != 0 || d.Z != 0) && !p.View.Busy;
            Running = s.Stamina.UpdateRun(Moving && p.Input.Held(GameAction.Run), dt);
            if (Moving)
            {
                float speed = Movement.PlayerSpeed * (Running ? s.Data.Player.RunSpeed : 1f);
                p.Pos = Movement.Move(s.Map, p.Pos, d.X * speed * dt, d.Z * speed * dt);
                p.Yaw = Mathf.MoveTowardsAngle(p.Yaw, Mathf.Atan2(d.X, d.Z) * Mathf.Rad2Deg, 900f * dt);
            }
            wind.On = Running;
            if (Running) wind.Dir = new Vector3(d.X, 0, d.Z);
            p.View.Loop(Moving ? (Running ? "Running_B" : "Running_A") : "Idle");
            p.Apply();
        }
    }
}
