using Horango.Core;
using Horango.Fx;
using Horango.Input;
using Horango.UI;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>
    /// 이동: 입력 → 칸 지도 위 걷기·달리기, 몸 돌리기, 구르기. 구를 수 있나(기력·쿨타임)는 Core <see cref="StaminaSystem"/>.
    /// 걷기 = 방향 입력만, 달리기 = 달리기 입력(Shift 누르고 있기 등)까지 — 기력은 안 씀.
    /// 구르기 = 누른 방향(없으면 앞)으로 RollDistance 를 RollTime 동안, 몸을 말아 앞으로 한 바퀴(코드로 돌림 — 모델에 구르기 동작이 없음).
    /// </summary>
    public sealed class PlayerMotor
    {
        readonly PlayerController p;
        readonly WindLines wind;
        const float RollTime = 0.5f;
        float rollLeft, rollSpeed;
        Vec2 rollDir;

        public bool Moving { get; private set; }
        float stepDist;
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
            p.View.PlayRoll(RollTime);
            Sfx.Play("roll");
            rollLeft = RollTime;
            rollSpeed = s.Data.Player.RollDistance / RollTime;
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

            // 휘두르는 중에는 멈춤. 달리기 입력은 움직이지 않을 때도 매 프레임 읽는다
            var d = InputDir();
            bool runHeld = p.Input.Held(GameAction.Run);
            Moving = (d.X != 0 || d.Z != 0) && !p.View.Busy;
            bool blocking = s.Blocking;
            Running = Moving && runHeld && !blocking;
            if (Moving)
            {
                float speed = Movement.PlayerSpeed * (1 + s.Rune.Sum(RuneEffect.Haste)) * (Running ? s.Data.Player.RunSpeed : 1f) * (blocking ? s.Data.Combat.BlockSpeed : 1f);
                var before = p.Pos;
                p.Pos = Movement.Move(s.Map, p.Pos, d.X * speed * dt, d.Z * speed * dt);
                // 발소리: 걸은 거리 1.5m(달리면 2m)마다
                stepDist += Vec2.Distance(before, p.Pos);
                if (stepDist >= (Running ? 2f : 1.5f)) { stepDist = 0; Sfx.Play("step", Running ? 1.2f : 1f, 0.12f); }
                if (!blocking) p.Yaw = Mathf.MoveTowardsAngle(p.Yaw, Mathf.Atan2(d.X, d.Z) * Mathf.Rad2Deg, 900f * dt);   // 막는 동안은 방패 쪽을 봄
            }
            wind.On = Running;
            if (Running) wind.Dir = new Vector3(d.X, 0, d.Z);
            p.View.Loop(blocking ? "Blocking" : Moving ? (Running ? "Running_B" : "Running_A") : "Idle", blocking && Moving ? 0.6f : 1f);
            p.Apply();
        }
    }
}
