using System;

namespace Horango.Core
{
    /// <summary>
    /// 기력: 구르기(한 번에 RollCost, 쿨타임, 잠깐 무적)와 달리기(초당 RunCost)에 쓰고, 안 쓰면 StaminaDelay 초 뒤부터 다시 찬다.
    /// 달리다 기력이 바닥나면 달리기가 풀리고, 달리기 입력을 뗐다가 다시 해야 또 달린다.
    /// 수치는 game_data.json 의 Player 에 있다.
    /// </summary>
    public sealed class StaminaSystem
    {
        readonly GameState s;
        double lastUse = double.MinValue, rollReadyAt, invulnerableUntil;
        bool exhausted;

        internal StaminaSystem(GameState state)
        {
            s = state;
            Value = Max;
        }

        PlayerDef P => s.Data.Player;

        public float Value { get; set; }
        public float Max => P.MaxStamina;
        public bool Running { get; private set; }

        /// <summary>구르는 중이라 공룡 공격이 안 들어감.</summary>
        public bool Invulnerable => s.Time < invulnerableUntil;

        public bool CanRoll => !s.Dead && s.Time >= rollReadyAt && Value >= P.RollCost;

        /// <summary>구르기: 기력을 쓰고 쿨타임·무적 시간을 건다. 못 구르면 false (기력 부족·쿨타임).</summary>
        public bool TryRoll()
        {
            if (!CanRoll) return false;
            Value -= P.RollCost;
            lastUse = s.Time;
            rollReadyAt = s.Time + P.RollCooldown;
            invulnerableUntil = s.Time + P.RollInvulnerable;
            return true;
        }

        /// <summary>
        /// 달리기: want = 달리기 입력 중이고 움직이는 중. 달리고 있으면 기력을 쓰고 true.
        /// 바닥나면 풀리고(exhausted), want 가 한 번 false 가 될 때까지 다시 달리지 않는다.
        /// </summary>
        public bool UpdateRun(bool want, float dt)
        {
            if (!want || s.Dead) { Running = false; exhausted = false; return false; }
            if (exhausted) return false;
            if (!Running && Value < P.RunMinStamina) return false;
            Running = true;
            Value = Math.Max(0, Value - P.RunCost * dt);
            lastUse = s.Time;
            if (Value <= 0) { Running = false; exhausted = true; }
            return Running;
        }

        /// <summary>시간이 흐름 (ClockSystem 이 부름): 안 쓰고 잠깐 지나면 다시 참.</summary>
        internal void Tick(float dt)
        {
            if (Value >= Max || s.Time - lastUse < P.StaminaDelay) return;
            Value = Math.Min(Max, Value + P.StaminaRegen * dt);
        }

        public void Refill()
        {
            Value = Max;
            Running = false;
            exhausted = false;
        }
    }
}
