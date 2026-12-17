using System;

namespace Horango.Core
{
    /// <summary>전투: 공룡 때리기(피해 흔들림·치명타)·물리기(구르기 무적), 방어력 공식, 쓰러진 뒤 부활.</summary>
    public sealed class CombatSystem
    {
        readonly GameState s;
        internal CombatSystem(GameState state) => s = state;

        public CreatureState NearestCreature(Vec2 p, float range, bool aliveOnly = true)
        {
            CreatureState best = null;
            float bestD = range;
            foreach (var c in s.Creatures)
            {
                if (aliveOnly && c.Dead) continue;
                float d = Vec2.Distance(p, c.Pos);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// <summary>근접: 지금 든 무기 공격력으로 때림.</summary>
        public ActionResult HitCreature(CreatureState c) => HitCreature(c, s.Gear.AttackDamage);

        /// <summary>공격력을 정해 때림 — 원거리는 쏜 순간의 공격력(<see cref="ShotInfo.Damage"/>)으로 맞는다.</summary>
        public ActionResult HitCreature(CreatureState c, int baseDamage)
        {
            if (s.Dead || c == null || c.Dead) return ActionResult.Fail("");
            int dmg = RollDamage(baseDamage, out bool crit);
            c.Hp -= dmg;
            c.Angry = true;
            var r = new ActionResult { Ok = true, Damage = dmg, Crit = crit };
            if (c.Hp <= 0)
            {
                c.Hp = 0;
                c.Dead = true;
                c.RespawnAt = s.Time + c.Def.Respawn;
                c.Focus = null;
                c.FocusLeft = 0;
                r.Finished = true;
                r.Gained = s.Grant(c.Def.Drops);
                s.Regions.OnKilled(c.Def);
            }
            s.RaiseCreatureChanged(c);
            return r;
        }

        /// <summary>한 번 때릴 때 피해: 공격력 × (1 ± 흔들림), 가끔 치명타 × 배율. 최소 1.</summary>
        public int RollDamage(int baseDamage, out bool crit)
        {
            var p = s.Data.Player;
            double k = 1 + (s.CombatRng.NextDouble() * 2 - 1) * p.DamageSpread;
            crit = s.CombatRng.NextDouble() < p.CritChance;
            double d = baseDamage * k * (crit ? p.CritMultiplier : 1);
            return Math.Max(1, (int)Math.Round(d));
        }

        /// <summary>짐승이 나를 문다. 방어력이 피해를 줄인다: 피해 × 25/(25+방어력). 구르는 중(무적)이면 피함.</summary>
        public int CreatureHitsPlayer(CreatureState c) => CreatureHitsPlayer(c, 1f);

        /// <summary>패턴 공격(돌진·땅 찍기)처럼 기본 피해에 배율을 곱해 문다.</summary>
        public int CreatureHitsPlayer(CreatureState c, float multiplier)
        {
            if (s.Dead || c.Dead) return 0;
            if (s.Stamina.Invulnerable) { s.RaisePlayerDodged(); return 0; }
            int dmg = ReduceByArmor((int)Math.Round(c.Def.Damage * multiplier), s.Gear.Armor);
            if (dmg <= 0) return 0;
            s.Hp -= dmg;
            s.RaisePlayerHurt(dmg);
            if (s.Hp <= 0)
            {
                s.Hp = 0;
                s.Dead = true;
                s.RaisePlayerDied();
            }
            return dmg;
        }

        /// <summary>짐승이 용병을 문다 (패턴 배율 포함).</summary>
        public int CreatureHitsMerc(CreatureState c, MercState m, float multiplier = 1f)
        {
            if (c.Dead || m == null) return 0;
            return s.Merc.Hurt(m, (int)Math.Round(c.Def.Damage * multiplier));
        }

        /// <summary>
        /// 용병이 짐승을 친다 (공격력 × 배율, 흔들림·치명타는 주인공과 같은 규칙, 전리품은 내 가방으로).
        /// 맞은 짐승은 가끔(전사는 자주) 그 용병을 노린다.
        /// </summary>
        public ActionResult MercHitsCreature(MercState m, CreatureState c, float multiplier = 1f)
        {
            if (m == null || !m.Active || c == null || c.Dead) return ActionResult.Fail("");
            int dmg = Math.Max(1, (int)Math.Round(s.Merc.Damage(m) * multiplier));
            var r = HitCreature(c, dmg);
            if (r.Ok && !c.Dead && c.Def.Behavior != Behavior.Flee)
            {
                double chance = m.Def.Role == MercRole.Melee ? 0.6 : 0.25;
                if (c.Focus == null && s.CombatRng.NextDouble() < chance) { c.Focus = m; c.FocusLeft = 6f; }
            }
            return r;
        }

        public static int ReduceByArmor(int damage, int armor) => damage <= 0 ? 0 : Math.Max(1, (int)Math.Round(damage * 25.0 / (25.0 + armor)));

        /// <summary>쓰러진 뒤 가장 가까운 모닥불 옆에서 다시 일어난다 (가방은 그대로).</summary>
        public void Revive()
        {
            var fire = s.Crafting.NearestStation("campfire", s.PlayerPos, float.MaxValue);
            var at = fire != null ? fire.Center + new Vec2(1.2f, -1.2f) : s.Island.PlayerSpawn;
            var (fx, fz) = s.Map.NearestFree((int)Math.Floor(at.X), (int)Math.Floor(at.Z));
            s.PlayerPos = new Vec2(fx + 0.5f, fz + 0.5f);
            s.Hp = s.MaxHp;
            s.Dead = false;
            s.Stamina.Refill();
            s.Ranged.Refill();
            foreach (var c in s.Creatures) c.Angry = false;
        }
    }
}
