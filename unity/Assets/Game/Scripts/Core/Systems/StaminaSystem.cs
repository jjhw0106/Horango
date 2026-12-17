using System;

namespace Horango.Core
{
    /// <summary>
    /// 기력: 구르기(한 번에 RollCost, 쿨타임, 잠깐 무적)에 쓰고, 안 쓰면 StaminaDelay 초 뒤부터 다시 찬다.
    /// 달리기는 기력을 쓰지 않는다(12-04 사용자 결정). 수치는 game_data.json 의 Player 에 있다.
    /// </summary>
    public sealed class StaminaSystem
    {
        readonly GameState s;
        double lastUse = double.MinValue, rollReadyAt, invulnerableUntil;

        internal StaminaSystem(GameState state)
        {
            s = state;
            Value = Max;
        }

        PlayerDef P => s.Data.Player;

        public float Value { get; set; }
        public float Max => P.MaxStamina;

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

        /// <summary>시간이 흐름 (ClockSystem 이 부름): 안 쓰고 잠깐 지나면 다시 참.</summary>
        internal void Tick(float dt)
        {
            if (Value >= Max || s.Time - lastUse < P.StaminaDelay) return;
            Value = Math.Min(Max, Value + P.StaminaRegen * (1 + s.Rune.Sum(RuneEffect.Breath)) * s.Base.RegenMultiplierAt(s.PlayerPos) * dt);
        }

        public void Refill() => Value = Max;

        /// <summary>기력을 씀 (막기 등). 모자라면 false 이고 안 씀.</summary>
        public bool Spend(float amount)
        {
            if (Value < amount) return false;
            Value -= amount;
            lastUse = s.Time;
            return true;
        }
    }
}
