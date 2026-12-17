using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>
    /// 용병 규칙 (C3): 숙소 옆에서 고용 → 같이 다니기(기지 등급별 인원) → 무기·갑옷 등급 올리기(무기 등급이 스킬을 엶)
    /// → 쓰러지면 숙소에서 쉬다(MercRules.Rest 초) 다시 합류. 싸우는 판단은 <see cref="MercBrain"/>.
    /// </summary>
    public sealed class MercSystem
    {
        readonly GameState s;
        internal MercSystem(GameState state) => s = state;

        GameData Data => s.Data;
        MercRulesDef Rules => Data.MercRules;

        public MercState Get(string id) => s.Mercs.Find(m => m.Def.Id == id);

        /// <summary>지금 기지 등급에서 같이 다닐 수 있는 인원.</summary>
        public int Slots
        {
            get
            {
                var t = Rules.SlotsByBase;
                return t.Count == 0 ? 1 : t[Math.Min(s.Base.Level, t.Count - 1)];
            }
        }

        public int FollowingCount
        {
            get
            {
                int n = 0;
                foreach (var m in s.Mercs) if (m.Hired && m.Following) n++;
                return n;
            }
        }

        public IEnumerable<MercState> Active
        {
            get { foreach (var m in s.Mercs) if (m.Active) yield return m; }
        }

        public bool LodgeNear => s.Crafting.NearestStation("lodge", s.PlayerPos, Data.Player.StationRange) != null;

        public bool HasLodge
        {
            get
            {
                foreach (var b in s.Buildings.Values)
                    if (Data.Building(b.Type)?.Station == "lodge") return true;
                return false;
            }
        }

        // ───────────────────────── 능력치

        public int MaxHp(MercState m) => (int)Math.Round(m.Def.Hp * (1 + Rules.ArmorHpBonus * (m.ArmorTier - 1)));
        public int Armor(MercState m) => m.Def.Armor + Rules.ArmorPerTier * (m.ArmorTier - 1);
        public int Damage(MercState m) => (int)Math.Round(m.Def.Damage * (1 + Rules.WeaponBonus * (m.WeaponTier - 1)));
        public int HealAmount(MercState m, int baseHeal) => (int)Math.Round(baseHeal * (1 + Rules.WeaponBonus * (m.WeaponTier - 1)));

        /// <summary>용병 점수 (주인공 장비 점수와 같은 눈금): 공격×10 + 방어×10 + 치유×10.</summary>
        public int Score(MercState m) => Damage(m) * 10 + Armor(m) * 10 + HealAmount(m, m.Def.Heal) * 10;

        public bool Unlocked(MercState m, MercSkillDef sk) => m.WeaponTier >= sk.Tier;

        // ───────────────────────── 고용·동행

        public bool CanHire(string id, out string reason)
        {
            var m = Get(id);
            reason = null;
            if (m == null) { reason = "없는 용병"; return false; }
            if (m.Hired) { reason = "이미 고용했어요"; return false; }
            if (!HasLodge) { reason = Data.NameOf("merc_lodge") + "를 먼저 지어요"; return false; }
            if (!LodgeNear) { reason = Data.NameOf("merc_lodge") + " 가까이에서 고용해요"; return false; }
            if (!s.Inventory.Has(m.Def.Hire)) { reason = "재료가 모자라요"; return false; }
            return true;
        }

        public ActionResult Hire(string id)
        {
            if (!CanHire(id, out var why)) return ActionResult.Fail(why);
            var m = Get(id);
            s.Inventory.RemoveAll(m.Def.Hire);
            m.Hired = true;
            m.Hp = MaxHp(m);
            m.Following = FollowingCount < Slots;
            m.Pos = NearPlayer(1.5f);
            s.RaiseMercChanged(m);
            return new ActionResult { Ok = true, Message = m.Def.Name + " 고용!" + (m.Following ? " 같이 다녀요" : " (동행 자리가 없어 숙소에서 기다려요)") };
        }

        public ActionResult SetFollowing(string id, bool on)
        {
            var m = Get(id);
            if (m == null || !m.Hired) return ActionResult.Fail("고용하지 않았어요");
            if (m.Following == on) return new ActionResult { Ok = true };
            if (on && FollowingCount >= Slots)
                return ActionResult.Fail($"같이 다닐 자리가 없어요 (기지 {s.Base.Level}단계: {Slots}명)");
            m.Following = on;
            if (on) m.Pos = NearPlayer(1.5f);
            ClearFocus(m);
            s.RaiseMercChanged(m);
            return new ActionResult { Ok = true, Message = m.Def.Name + (on ? " 같이 다녀요" : " 숙소에서 쉬어요") };
        }

        Vec2 NearPlayer(float r)
        {
            var p = s.PlayerPos + new Vec2(-r, -r * 0.6f);
            var (x, z) = s.Map.NearestFree((int)Math.Floor(p.X), (int)Math.Floor(p.Z));
            return new Vec2(x + 0.5f, z + 0.5f);
        }

        // ───────────────────────── 무기·갑옷 등급

        public MercTierDef NextWeapon(MercState m) => Rules.WeaponStep(m.WeaponTier + 1);
        public MercTierDef NextArmor(MercState m) => Rules.ArmorStep(m.ArmorTier + 1);

        public bool CanUpgrade(string id, bool weapon, out string reason)
        {
            var m = Get(id);
            reason = null;
            if (m == null || !m.Hired) { reason = "고용하지 않았어요"; return false; }
            var step = weapon ? NextWeapon(m) : NextArmor(m);
            if (step == null) { reason = "최고 등급이에요"; return false; }
            if (!LodgeNear) { reason = Data.NameOf("merc_lodge") + " 가까이에서 올려요"; return false; }
            if (s.Base.Level < step.BaseLevel) { reason = $"기지 {step.BaseLevel}단계가 되어야 해요"; return false; }
            if (!s.Inventory.Has(step.In)) { reason = "재료가 모자라요"; return false; }
            return true;
        }

        public ActionResult Upgrade(string id, bool weapon)
        {
            if (!CanUpgrade(id, weapon, out var why)) return ActionResult.Fail(why);
            var m = Get(id);
            var step = weapon ? NextWeapon(m) : NextArmor(m);
            s.Inventory.RemoveAll(step.In);
            if (weapon) m.WeaponTier = step.Tier;
            else
            {
                float ratio = m.Hp / Math.Max(1, MaxHp(m));
                m.ArmorTier = step.Tier;
                m.Hp = MaxHp(m) * ratio;
            }
            s.RaiseMercChanged(m);
            string skill = "";
            if (weapon)
                foreach (var sk in m.Def.Skills)
                    if (sk.Tier == step.Tier) skill += $" · 새 스킬 '{sk.Name}'";
            return new ActionResult { Ok = true, Message = $"{m.Def.Name} {(weapon ? "무기" : "갑옷")} {step.Tier}등급{skill}" };
        }

        // ───────────────────────── 맞기·치유·쉬기

        /// <summary>짐승이 용병을 문다 (방어로 줄어듦). 체력이 다하면 쓰러져 숙소에서 쉼.</summary>
        internal int Hurt(MercState m, int rawDamage)
        {
            if (!m.Active || rawDamage <= 0) return 0;
            int dmg = CombatSystem.ReduceByArmor(rawDamage, Armor(m));
            m.Hp -= dmg;
            s.RaiseMercHurt(m, dmg);
            if (m.Hp <= 0)
            {
                m.Hp = 0;
                m.DownLeft = Math.Max(1f, Rules.Rest);
                ClearFocus(m);
                s.Say($"{m.Def.Name}이(가) 쓰러졌어요 — 숙소에서 {Rules.Rest:0}초 쉬고 돌아와요");
                s.RaiseMercChanged(m);
            }
            return dmg;
        }

        /// <summary>주인공 또는 용병을 회복 (target = null 이면 주인공). 실제로 오른 양.</summary>
        public int Heal(MercState target, int amount)
        {
            if (amount <= 0) return 0;
            if (target == null)
            {
                if (s.Dead) return 0;
                float before = s.Hp;
                s.Hp = Math.Min(s.MaxHp, s.Hp + amount);
                return (int)Math.Round(s.Hp - before);
            }
            if (!target.Active) return 0;
            float b = target.Hp;
            target.Hp = Math.Min(MaxHp(target), target.Hp + amount);
            return (int)Math.Round(target.Hp - b);
        }

        void ClearFocus(MercState m)
        {
            foreach (var c in s.Creatures)
                if (c.Focus == m) { c.Focus = null; c.FocusLeft = 0; }
        }

        /// <summary>매 프레임: 쉬는 용병은 시간이 지나면 다시 합류, 같이 다니는 용병은 천천히 회복.</summary>
        public void Tick(float dt)
        {
            foreach (var m in s.Mercs)
            {
                if (!m.Hired) continue;
                if (m.Down)
                {
                    m.DownLeft -= dt;
                    if (m.DownLeft > 0) continue;
                    m.DownLeft = 0;
                    m.Hp = MaxHp(m);
                    if (m.Following)
                    {
                        m.Pos = NearPlayer(1.5f);
                        s.Say(m.Def.Name + " 다시 합류했어요");
                    }
                    s.RaiseMercChanged(m);
                    continue;
                }
                if (m.Following && m.Hp < MaxHp(m)) m.Hp = Math.Min(MaxHp(m), m.Hp + Rules.Regen * dt);
                if (!m.Following && m.Hp < MaxHp(m)) m.Hp = MaxHp(m);   // 숙소에서 쉬면 금방 다 참
            }
        }
    }
}
