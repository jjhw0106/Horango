using System;

namespace Horango.Core
{
    /// <summary>한 발 쏜 결과 — 날아가 맞는 순간에 <see cref="CombatSystem.HitCreature(CreatureState,int)"/>로 피해를 준다.</summary>
    public struct ShotInfo
    {
        public ItemDef Weapon;
        /// <summary>쏜 순간의 공격력 (날아가는 동안 무기를 바꿔 들어도 그대로).</summary>
        public int Damage;
        public bool Magic;
    }

    /// <summary>
    /// 원거리 무기(v0.4): 활은 한 발에 화살 하나, 마법 지팡이는 마나를 쓰고, 둘 다 쿨타임이 있다.
    /// 마나는 마법에만 쓰고 늘 천천히 찬다(Player.ManaRegen). 수치는 game_data.json.
    /// </summary>
    public sealed class RangedSystem
    {
        readonly GameState s;
        double readyAt;

        internal RangedSystem(GameState state)
        {
            s = state;
            Mana = MaxMana;
        }

        PlayerDef P => s.Data.Player;

        public float Mana { get; set; }
        public float MaxMana => P.MaxMana;

        /// <summary>지금 든 무기가 원거리면 그 무기, 아니면 null.</summary>
        public ItemDef Weapon
        {
            get
            {
                var w = s.Gear.EquippedDef(EquipSlot.Weapon);
                return w != null && w.IsRanged ? w : null;
            }
        }

        public bool Equipped => Weapon != null;

        /// <summary>다음 발까지 남은 시간(초).</summary>
        public float CooldownLeft => (float)Math.Max(0, readyAt - s.Time);

        /// <summary>남은 화살 수 (활이 아니면 0).</summary>
        public int AmmoLeft
        {
            get
            {
                var w = Weapon;
                return w != null && !string.IsNullOrEmpty(w.Ammo) ? s.Inventory.Count(w.Ammo) : 0;
            }
        }

        /// <summary>지금 쏠 수 있으면 null, 못 쏘면 그 까닭 (화살 없음·마나 부족·쿨타임).</summary>
        public string WhyNot()
        {
            var w = Weapon;
            if (w == null) return "원거리 무기가 아니에요";
            if (s.Dead) return "쓰러져 있어요";
            if (!string.IsNullOrEmpty(w.Ammo) && s.Inventory.Count(w.Ammo) <= 0) return s.Data.NameOf(w.Ammo) + "이 없어요 — 작업대에서 만들어요";
            if (w.Mana > 0 && Mana < w.Mana) return $"마나가 모자라요 ({(int)Mana}/{w.Mana})";
            if (s.Time < readyAt) return "";   // 쿨타임 — 알림 없이 기다림
            return null;
        }

        public bool CanFire => WhyNot() == null;

        /// <summary>한 발 쏜다: 화살·마나를 쓰고 쿨타임을 건다. 못 쏘면 false.</summary>
        public bool TryFire(out ShotInfo shot)
        {
            shot = default;
            if (!CanFire) return false;
            var w = Weapon;
            if (!string.IsNullOrEmpty(w.Ammo)) s.Inventory.Remove(w.Ammo, 1);
            if (w.Mana > 0) Mana -= w.Mana;
            readyAt = s.Time + w.Cooldown;
            shot = new ShotInfo { Weapon = w, Damage = s.Gear.AttackDamage, Magic = w.IsMagic };
            return true;
        }

        /// <summary>시간이 흐름 (ClockSystem 이 부름): 마나가 천천히 참.</summary>
        internal void Tick(float dt)
        {
            if (Mana < MaxMana) Mana = Math.Min(MaxMana, Mana + P.ManaRegen * s.Base.RegenMultiplierAt(s.PlayerPos) * dt);
        }

        public void Refill()
        {
            Mana = MaxMana;
            readyAt = 0;
        }
    }
}
