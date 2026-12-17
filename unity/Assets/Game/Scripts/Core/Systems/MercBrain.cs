using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>
    /// 용병 한 명의 행동 판단 (유니티 없음, C3). 화면은 <c>MercView</c>.
    ///   따라다니기: 주인공 뒤 자리(Slot)로 — 너무 멀면(25m) 바로 옆으로 옮겨 옴
    ///   싸우기: 내가 고른 적(타겟) → 없으면 내 둘레 10m 안 화난 적 → 나를 노리는 적. 근접은 붙어서, 원거리는 거리를 두고
    ///   치유사: 체력이 줄어든 사람(나·용병) 먼저 치유, 아니면 약하게 공격
    ///   물러나기: 체력 25% 아래면(치유사 빼고) 싸움을 멈추고 내 곁으로
    ///   스킬: 무기 등급으로 열린 것을 조건이 되면 씀
    /// 일어난 일은 <see cref="Events"/>(화면이 연출·숫자 띄우기), 동작은 <see cref="TakeAnim"/>.
    /// </summary>
    public sealed class MercBrain
    {
        public readonly MercState M;
        readonly GameState game;
        /// <summary>대열 자리 (0 왼쪽 뒤, 1 오른쪽 뒤, 2 바로 뒤).</summary>
        public int Slot;
        public CreatureState Target { get; private set; }
        public float Yaw { get; private set; }
        /// <summary>지금 움직이는 중 (화면: 달리기 동작).</summary>
        public bool Moving { get; private set; }

        public enum EventKind { Hit, Shot, Heal, Skill }
        public struct Event
        {
            public EventKind Kind;
            public MercSkillType Skill;
            /// <summary>맞은 짐승 (Hit·Shot·공격 스킬) — 맞은 결과는 Result.</summary>
            public CreatureState Creature;
            public ActionResult Result;
            /// <summary>치유: 회복한 용병 (null = 주인공), 오른 양.</summary>
            public MercState HealTarget;
            public int Amount;
        }
        /// <summary>이번 Update 에서 일어난 일 (다음 Update 때 비움).</summary>
        public readonly List<Event> Events = new List<Event>();

        static readonly Vec2[] Offsets = { new Vec2(-1.8f, -1.6f), new Vec2(1.8f, -1.6f), new Vec2(0f, -2.6f) };

        float attackCd, hitAt = -1, healCd;
        CreatureState pending;
        readonly float[] skillReady;
        string anim;
        float animSpeed = 1f;
        bool animRestart;

        public MercBrain(MercState m, GameState game, int slot = 0)
        {
            M = m;
            this.game = game;
            Slot = slot;
            skillReady = new float[m.Def.Skills.Count];
        }

        public bool TakeAnim(out string key, out float speed, out bool restart)
        {
            key = anim; speed = animSpeed; restart = animRestart;
            anim = null;
            return key != null;
        }

        void Play(string key, float speed = 1f, bool restart = false) { anim = key; animSpeed = speed; animRestart = restart; }

        MercSystem Sys => game.Merc;
        MercRole Role => M.Def.Role;

        /// <param name="playerTarget">주인공이 고른 적 (Tab·공격 대상, 없으면 null)</param>
        public void Update(float dt, float now, Vec2 player, CreatureState playerTarget)
        {
            Events.Clear();
            Moving = false;
            attackCd -= dt;
            healCd -= dt;
            if (!M.Active || game.Dead) { Target = null; hitAt = -1; return; }

            // 너무 멀어졌으면 (주인공이 달려가 버림) 곁으로 옮겨 옴
            if (Vec2.Distance(M.Pos, player) > 25f) { M.Pos = Spot(player); Target = null; }

            // 휘두른 공격이 닿는 순간
            if (hitAt > 0 && now >= hitAt)
            {
                hitAt = -1;
                var c = pending;
                pending = null;
                if (c != null && !c.Dead && (Role != MercRole.Melee || Gap(c) <= M.Def.AttackRange + 0.8f))
                    Events.Add(new Event { Kind = Role == MercRole.Melee ? EventKind.Hit : EventKind.Shot, Creature = c, Result = game.Combat.MercHitsCreature(M, c) });
            }

            // 치유사: 다친 사람 먼저
            if (Role == MercRole.Healer && TryHeal(now, player, dt)) return;

            bool retreat = Role != MercRole.Healer && M.Hp < Sys.MaxHp(M) * 0.25f;
            Target = retreat ? null : PickTarget(player, playerTarget);
            if (Target == null)
            {
                Follow(player, dt);
                return;
            }

            if (hitAt < 0 && TrySkill(now)) return;

            float want = Role == MercRole.Melee ? M.Def.AttackRange : M.Def.AttackRange * 0.85f;
            float gap = Gap(Target);
            if (gap > want)
            {
                if (hitAt < 0) MoveTo(Target.Pos, M.Def.Speed, dt, want);
                return;
            }
            Face(Target.Pos);
            if (attackCd <= 0 && hitAt < 0)
            {
                attackCd = M.Def.Cooldown;
                hitAt = now + (Role == MercRole.Melee ? 0.35f : 0.3f);
                pending = Target;
                Play("attack", 1f, true);
            }
            else if (hitAt < 0) Play("idle");
        }

        /// <summary>짐승 몸 가장자리까지 거리.</summary>
        float Gap(CreatureState c) => Math.Max(0f, Vec2.Distance(M.Pos, c.Pos) - c.Radius);

        CreatureState PickTarget(Vec2 player, CreatureState playerTarget)
        {
            if (playerTarget != null && !playerTarget.Dead && Vec2.Distance(playerTarget.Pos, player) <= 14f) return playerTarget;
            if (Target != null && !Target.Dead && Target.Angry && Vec2.Distance(Target.Pos, player) <= 14f) return Target;
            CreatureState best = null;
            float bestD = float.MaxValue;
            foreach (var c in game.Creatures)
            {
                if (c.Dead) continue;
                bool threat = c.Focus == M || (c.Angry && c.Def.Behavior != Behavior.Flee && Vec2.Distance(c.Pos, player) <= 10f);
                if (!threat) continue;
                float d = Vec2.Distance(c.Pos, M.Pos);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        Vec2 Spot(Vec2 player)
        {
            var o = Offsets[Math.Abs(Slot) % Offsets.Length];
            var p = player + o;
            var map = game.Map;
            if (map.IsSolidAt(p.X, p.Z))
            {
                var (x, z) = map.NearestFree((int)Math.Floor(p.X), (int)Math.Floor(p.Z));
                p = new Vec2(x + 0.5f, z + 0.5f);
            }
            return p;
        }

        void Follow(Vec2 player, float dt)
        {
            var spot = Spot(player);
            float d = Vec2.Distance(spot, M.Pos);
            if (d > 0.7f)
            {
                MoveTo(spot, M.Def.Speed * (d > 5f ? 1.3f : 1f), dt, 0f);
                return;
            }
            Face(player);
            Play("idle");
        }

        void MoveTo(Vec2 goal, float speed, float dt, float stopAt)
        {
            var to = goal - M.Pos;
            float dist = to.Length;
            if (dist <= stopAt + 0.02f) return;
            float step = Math.Min(dist - stopAt, speed * dt);
            M.Pos = Movement.Move(game.Map, M.Pos, to.X / dist * step, to.Z / dist * step, 0.3f);
            Yaw = UMath.MoveTowardsAngle(Yaw, UMath.Atan2(to.X, to.Z) * UMath.Rad2Deg, 540f * dt);
            Moving = true;
            Play("run");
        }

        void Face(Vec2 p)
        {
            var to = p - M.Pos;
            if (to.Length > 0.01f) Yaw = UMath.Atan2(to.X, to.Z) * UMath.Rad2Deg;
        }

        // ───────────────────────── 치유

        /// <summary>(나·용병 중 체력 비율이 가장 낮은 사람, 그 비율, 위치).</summary>
        (bool player, MercState merc, float ratio, Vec2 pos) Weakest(Vec2 player)
        {
            (bool, MercState, float, Vec2) best = (true, null, game.Dead ? 1f : game.Hp / game.MaxHp, player);
            foreach (var m in game.Mercs)
            {
                if (!m.Active) continue;
                float r = m.Hp / Math.Max(1, Sys.MaxHp(m));
                if (r < best.Item3) best = (false, m, r, m.Pos);
            }
            return best;
        }

        bool TryHeal(float now, Vec2 player, float dt)
        {
            var (_, merc, ratio, pos) = Weakest(player);
            // 스킬: 큰 치유(40% 아래) · 함께 치유(60% 아래)
            for (int i = 0; i < M.Def.Skills.Count; i++)
            {
                var sk = M.Def.Skills[i];
                if (!Sys.Unlocked(M, sk) || now < skillReady[i]) continue;
                bool need = sk.Type == MercSkillType.BigHeal ? ratio < 0.4f : sk.Type == MercSkillType.GroupHeal && ratio < 0.6f;
                if (!need) continue;
                skillReady[i] = now + sk.Cooldown;
                int amount = Sys.HealAmount(M, sk.Heal);
                if (Vec2.Distance(player, M.Pos) <= sk.Radius) AddHeal(null, amount);
                foreach (var m in game.Mercs)
                    if (m.Active && Vec2.Distance(m.Pos, M.Pos) <= sk.Radius) AddHeal(m, amount);
                Events.Add(new Event { Kind = EventKind.Skill, Skill = sk.Type });
                Play("heal", 1f, true);
                return true;
            }
            if (ratio >= 0.7f || M.Def.Heal <= 0) return false;
            if (Vec2.Distance(pos, M.Pos) > M.Def.AttackRange)
            {
                MoveTo(pos, M.Def.Speed, dt, M.Def.AttackRange * 0.8f);
                return true;
            }
            if (healCd > 0) return false;   // 쉬는 동안엔 공격
            healCd = M.Def.Cooldown * 2.5f;
            Face(pos);
            AddHeal(merc, Sys.HealAmount(M, M.Def.Heal));
            Play("heal", 1f, true);
            return true;
        }

        void AddHeal(MercState who, int amount)
        {
            int got = Sys.Heal(who, amount);
            if (got > 0) Events.Add(new Event { Kind = EventKind.Heal, HealTarget = who, Amount = got });
        }

        // ───────────────────────── 공격 스킬

        bool TrySkill(float now)
        {
            for (int i = 0; i < M.Def.Skills.Count; i++)
            {
                var sk = M.Def.Skills[i];
                if (!Sys.Unlocked(M, sk) || now < skillReady[i]) continue;
                switch (sk.Type)
                {
                    case MercSkillType.Taunt:
                    {
                        int n = 0;
                        foreach (var c in game.Creatures)
                            if (!c.Dead && c.Angry && c.Def.Behavior != Behavior.Flee && Vec2.Distance(c.Pos, M.Pos) <= sk.Radius + c.Radius)
                            {
                                c.Focus = M;
                                c.FocusLeft = sk.Duration;
                                n++;
                            }
                        if (n == 0) continue;
                        break;
                    }
                    case MercSkillType.Whirl:
                    {
                        var hit = new List<CreatureState>();
                        foreach (var c in game.Creatures)
                            if (!c.Dead && c.Angry && Gap(c) <= sk.Radius) hit.Add(c);
                        if (hit.Count == 0) continue;
                        foreach (var c in hit)
                            Events.Add(new Event { Kind = EventKind.Hit, Creature = c, Result = game.Combat.MercHitsCreature(M, c, sk.Damage) });
                        break;
                    }
                    case MercSkillType.Pierce:
                        if (Gap(Target) > M.Def.AttackRange) continue;
                        Events.Add(new Event { Kind = EventKind.Shot, Creature = Target, Result = game.Combat.MercHitsCreature(M, Target, sk.Damage) });
                        break;
                    case MercSkillType.Volley:
                    {
                        if (Gap(Target) > M.Def.AttackRange) continue;
                        var center = Target.Pos;
                        var hit = new List<CreatureState>();
                        foreach (var c in game.Creatures)
                            if (!c.Dead && Vec2.Distance(c.Pos, center) <= sk.Radius + c.Radius && (c == Target || c.Angry)) hit.Add(c);
                        foreach (var c in hit)
                            Events.Add(new Event { Kind = EventKind.Shot, Creature = c, Result = game.Combat.MercHitsCreature(M, c, sk.Damage) });
                        break;
                    }
                    default:
                        continue;
                }
                skillReady[i] = now + sk.Cooldown;
                attackCd = Math.Max(attackCd, 0.5f);
                Face(Target.Pos);
                Events.Add(new Event { Kind = EventKind.Skill, Skill = sk.Type, Creature = Target });
                Play(sk.Type == MercSkillType.Whirl || sk.Type == MercSkillType.Taunt ? "skill" : "attack", 1f, true);
                return true;
            }
            return false;
        }
    }
}
