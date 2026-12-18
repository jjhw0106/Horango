using System;

namespace Horango.Core
{
    /// <summary>한 방의 성격 (M9): 배율·마무리 일격·밀쳐내기·상태 이상.</summary>
    public struct HitInfo
    {
        public float Mult;
        public bool Finisher;
        public float Knock;
        public StatusEffect Status;
        public float Chance;
        /// <summary>무기 룬이 거는 상태 이상 (계열 효과와 따로 굴림).</summary>
        public StatusEffect RuneStatus;
        public float RuneChance;
        /// <summary>주인공이 친 것 (흡혈 룬은 이때만).</summary>
        public bool Player;
    }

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
        public ActionResult HitCreature(CreatureState c, int baseDamage) => HitCreature(c, baseDamage, default);

        /// <summary>
        /// 내가 때림 (M9): 마무리 일격·받아치기 배율, 밀쳐내기, 상태 이상까지. info 를 비우면 예전과 같은 평타.
        /// </summary>
        public ActionResult HitCreature(CreatureState c, int baseDamage, HitInfo info)
        {
            if (s.Dead || c == null || c.Dead) return ActionResult.Fail("");
            var cd = s.Data.Combat;
            float mult = info.Mult > 0 ? info.Mult : 1f;
            bool counter = s.Time < s.CounterUntil;
            if (counter) { mult *= cd.CounterBonus; s.CounterUntil = -1; }
            int dmg = RollDamage((int)Math.Round(baseDamage * mult), out bool crit);
            c.Hp -= dmg;
            c.Angry = true;
            var r = new ActionResult { Ok = true, Damage = dmg, Crit = crit, Finisher = info.Finisher, Counter = counter };
            if (c.Hp <= 0) Kill(c, ref r);
            else
            {
                var st = info.Status;
                if (st != StatusEffect.None && (info.Finisher || s.CombatRng.NextDouble() < info.Chance))
                {
                    Apply(c, st, dmg);
                    r.Status = st;
                }
                if (info.RuneStatus != StatusEffect.None && info.RuneStatus != r.Status && s.CombatRng.NextDouble() < info.RuneChance)
                {
                    Apply(c, info.RuneStatus, dmg);
                    if (r.Status == StatusEffect.None) r.Status = info.RuneStatus;
                }
                if (info.Knock > 0) Knock(c, info.Knock);
            }
            if (info.Player && !s.Dead)
            {
                float leech = s.Rune.Sum(RuneEffect.Leech);
                if (leech > 0) s.Hp = Math.Min(s.MaxHp, s.Hp + dmg * leech);
            }
            s.RaiseCreatureChanged(c);
            return r;
        }

        void Kill(CreatureState c, ref ActionResult r)
        {
            c.Hp = 0;
            c.Dead = true;
            c.RespawnAt = s.Region.Dungeon ? double.MaxValue : s.Time + c.Def.Respawn;   // 던전 적은 다시 안 나옴
            c.Focus = null;
            c.FocusLeft = 0;
            c.StunLeft = c.BleedLeft = c.BurnLeft = c.SlowLeft = 0;
            r.Finished = true;
            r.Gained = s.Grant(c.Def.Drops);
            s.Regions.OnKilled(c.Def);
        }

        /// <summary>지금 든 무기로 combo 번째(0부터) 휘두를 때의 일격 정보 — 계열 이어 치기의 마지막이면 마무리 일격. 용암 무기는 화상.</summary>
        public HitInfo HitInfoFor(ItemDef weapon, int combo)
        {
            var cd = s.Data.Combat;
            var fam = cd.For(weapon?.Family ?? WeaponFamily.None);
            bool fin = fam.Hits > 1 && combo % fam.Hits == fam.Hits - 1;
            var info = new HitInfo
            {
                Finisher = fin,
                Mult = fin ? fam.Finisher : 1f,
                Knock = fin ? fam.Knock : 0,
                Status = fam.Status,
                Chance = fam.Chance,
            };
            if (weapon != null && weapon.Id.StartsWith("lava_") && info.Status == StatusEffect.None)
            {
                info.Status = StatusEffect.Burn;
                info.Chance = cd.BurnChance;
                if (!fin) info.Finisher = false;
            }
            info.Player = true;
            var rune = weapon != null ? s.Rune.RuneOn(weapon.Id) : null;
            if (rune != null)
            {
                var st = RuneSystem.StatusOf(rune.Effect);
                if (st != StatusEffect.None) { info.RuneStatus = st; info.RuneChance = rune.Value; }
            }
            return info;
        }

        /// <summary>상태 이상 걸기. 출혈·화상은 이번 피해의 Share 만큼을 나눠 깎고, 기절은 우두머리일수록 짧다.</summary>
        public void Apply(CreatureState c, StatusEffect e, int hitDamage)
        {
            var cd = s.Data.Combat;
            switch (e)
            {
                case StatusEffect.Bleed:
                    c.BleedLeft = cd.BleedTime;
                    c.BleedDps = Math.Max(c.BleedDps * 0.5f, hitDamage * cd.BleedShare / cd.BleedTime);
                    break;
                case StatusEffect.Burn:
                    c.BurnLeft = cd.BurnTime;
                    c.BurnDps = Math.Max(c.BurnDps * 0.5f, hitDamage * cd.BurnShare / cd.BurnTime);
                    break;
                case StatusEffect.Stun:
                    c.StunLeft = Math.Max(c.StunLeft, cd.StunTime * StunScale(c));
                    break;
                case StatusEffect.Slow:
                    c.SlowLeft = cd.SlowTime;
                    break;
                default: return;
            }
            s.RaiseCreatureStatus(c, e);
        }

        float StunScale(CreatureState c) => c.Def.Rank == CreatureRank.Boss ? s.Data.Combat.BossStunScale : c.Def.Rank == CreatureRank.Elite ? 0.7f : 1f;

        /// <summary>나에게서 먼 쪽으로 밀어냄 (우두머리는 안 밀림, 정예는 반만). 벽·물은 못 넘음.</summary>
        public void Knock(CreatureState c, float distance)
        {
            if (c.Def.Rank == CreatureRank.Boss) return;
            if (c.Def.Rank == CreatureRank.Elite) distance *= 0.5f;
            var dir = c.Pos - s.PlayerPos;
            float len = dir.Length;
            if (len < 0.01f) return;
            dir = dir * (1f / len);
            float r = Math.Min(0.6f, c.Radius * 0.5f);
            for (float moved = 0; moved < distance; moved += 0.2f)
            {
                var next = Movement.Move(s.Map, c.Pos, dir.X * 0.2f, dir.Z * 0.2f, r);
                if (Vec2.Distance(next, c.Pos) < 0.05f) break;
                c.Pos = next;
            }
        }

        /// <summary>매 프레임: 기절 시간, 출혈·화상 피해 (1 단위로 모아서 깎음, 쓰러지면 전리품).</summary>
        internal void TickStatus(float dt)
        {
            foreach (var c in s.Creatures)
            {
                if (c.Dead) continue;
                if (c.StunLeft > 0) c.StunLeft = Math.Max(0, c.StunLeft - dt);
                if (c.SlowLeft > 0) c.SlowLeft = Math.Max(0, c.SlowLeft - dt);
                float dps = 0;
                var kind = StatusEffect.None;
                if (c.BleedLeft > 0) { c.BleedLeft -= dt; dps += c.BleedDps; kind = StatusEffect.Bleed; if (c.BleedLeft <= 0) c.BleedDps = 0; }
                if (c.BurnLeft > 0) { c.BurnLeft -= dt; dps += c.BurnDps; kind = StatusEffect.Burn; if (c.BurnLeft <= 0) c.BurnDps = 0; }
                if (dps <= 0) { c.DotAcc = 0; continue; }
                c.DotAcc += dps * dt;
                if (c.DotAcc < 1) continue;
                int n = (int)c.DotAcc;
                c.DotAcc -= n;
                c.Hp -= n;
                c.Angry = true;
                s.RaiseCreatureDot(c, n, kind);
                if (c.Hp <= 0)
                {
                    var r = new ActionResult { Ok = true };
                    Kill(c, ref r);
                    if (r.Gained != null && r.Gained.Count > 0) s.Say($"{c.Def.Name} 쓰러짐 — 전리품을 챙겼어요");
                }
                s.RaiseCreatureChanged(c);
            }
        }

        // ───────────────────────── 막기 (M9)

        public ItemDef Shield => s.Gear.EquippedDef(EquipSlot.Offhand);
        public bool CanBlock => !s.Dead && Shield != null;

        /// <summary>막는 동안 줄이는 비율: 기본 + 방패 방어력 × 비율 (최대 BlockMax).</summary>
        public float BlockReduce
        {
            get
            {
                var cd = s.Data.Combat;
                int armor = Shield != null ? s.Upgrade.ArmorOf(Shield) : 0;
                return Math.Min(cd.BlockMax, cd.BlockReduce + armor * cd.BlockPerArmor);
            }
        }

        /// <summary>막기 키를 누르는 동안 true. 방패가 없으면 늘 false.</summary>
        public void SetBlocking(bool on)
        {
            if (on && !CanBlock) on = false;
            if (on && s.BlockSince < 0) s.BlockSince = s.Time;
            if (!on) s.BlockSince = -1;
        }

        bool Facing(CreatureState c)
        {
            var to = c.Pos - s.PlayerPos;
            float len = to.Length;
            if (len < 0.01f) return true;
            return (to.X * s.PlayerFacing.X + to.Z * s.PlayerFacing.Z) / len > 0.2f;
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
            int dmg = ReduceByArmor((int)Math.Round(c.Def.Damage * multiplier * (1 - s.Skill.GuardBuff)), s.Gear.Armor);
            if (dmg <= 0) return 0;
            if (s.Blocking && Facing(c))
            {
                var cd = s.Data.Combat;
                if (s.Time - s.BlockSince <= cd.ParryWindow)
                {
                    // 받아치기: 막 들어 올린 방패에 맞음 → 피해 없음, 상대 기절, 다음 한 방이 셈
                    c.StunLeft = Math.Max(c.StunLeft, cd.ParryStun * StunScale(c));
                    s.CounterUntil = s.Time + cd.CounterTime;
                    s.RaiseParried(c);
                    s.RaiseCreatureStatus(c, StatusEffect.Stun);
                    return 0;
                }
                if (s.Stamina.Spend(cd.BlockStamina))
                {
                    dmg = Math.Max(0, (int)Math.Round(dmg * (1 - BlockReduce)));
                    s.RaiseBlocked(dmg);
                    if (dmg <= 0) return 0;
                }
                else
                {
                    s.BlockSince = -1;
                    s.Say("기력이 없어 방패가 밀렸어요");
                }
            }
            s.Hp -= dmg;
            s.RaisePlayerHurt(dmg);
            float thorns = s.Rune.Sum(RuneEffect.Thorns);
            if (thorns > 0 && !c.Dead)
            {
                int back = Math.Max(1, (int)Math.Round(dmg * thorns));
                c.Hp -= back;
                c.Angry = true;
                s.RaiseCreatureDot(c, back, StatusEffect.None);
                if (c.Hp <= 0) { var r = new ActionResult { Ok = true }; Kill(c, ref r); }
                s.RaiseCreatureChanged(c);
            }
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
