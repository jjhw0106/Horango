using System;

namespace Horango.Core
{
    /// <summary>
    /// 공룡 한 마리의 행동 판단 (유니티 없음). 화면은 <c>CreatureView</c>.
    ///   도망형: 맞으면 반대로 달아남 / 반격형: 맞으면 쫓아와 공격 / 공격형: 가까이 오면 먼저 덤빔
    /// 화면은 매 프레임 <see cref="Update"/>를 부르고, <see cref="TakeAnim"/>으로 받은 동작을 틀고, <see cref="Pos"/>·<see cref="Yaw"/>로 옮긴다.
    /// 시간 비교는 화면이 넘겨 주는 now(유니티 Time.time)로 한다 — 화면에 있던 때와 똑같이 움직이게.
    /// </summary>
    public sealed class CreatureBrain
    {
        public enum Mode { Wander, Flee, Chase, Cast, Dead }

        public readonly CreatureState State;
        public Mode Current { get; private set; } = Mode.Wander;
        /// <summary>몸 방향(도).</summary>
        public float Yaw { get; private set; }
        /// <summary>몸 반지름(m) — 화면이 모델 크기로 정해 준다.</summary>
        public float Radius;
        /// <summary>쓰러진 뒤 지난 시간(초) — 화면이 가라앉히기·숨기기에 쓴다.</summary>
        public float DeadFor { get; private set; }
        /// <summary>물기 판정이 날 시각(화면이 넘겨 준 Time.time 기준), 없으면 -1 — 하이라이트·시연이 피하기 타이밍에 씀.</summary>
        public float AttackHitAt => attackHitAt;
        public Vec2 Pos { get => State.Pos; private set => State.Pos = value; }

        // ── 행동 패턴 (C2: 돌진·땅 찍기·포효·격노) — 화면은 이걸 보고 바닥 경고를 그린다
        /// <summary>지금 쓰는 패턴 (없으면 null).</summary>
        public SkillDef Casting { get; private set; }
        /// <summary>준비 중(바닥 경고가 보일 때)이면 true, 돌진이 달리는 중이면 false.</summary>
        public bool Winding { get; private set; }
        /// <summary>준비 시작·판정 시각 (화면이 넘겨 준 now 기준).</summary>
        public float CastStartedAt { get; private set; }
        public float CastHitAt { get; private set; }
        /// <summary>돌진 출발점·방향(길이 1).</summary>
        public Vec2 CastOrigin { get; private set; }
        public Vec2 CastDir { get; private set; }
        /// <summary>격노했나 (빨라지고 공격 간격이 짧아짐).</summary>
        public bool Enraged { get; private set; }
        float SpeedMul => (Enraged ? enrageSpeed : 1f) * (State.SlowLeft > 0 ? game.Data.Combat.SlowMul : 1f);
        float CdMul => Enraged ? 0.7f : 1f;

        readonly GameState game;
        readonly WorldMap map;
        readonly float walkSpeed, walkAnim;
        readonly Random rng;
        Vec2 target;
        float wait, attackCd, attackHitAt = -1, calmAt;
        float calmFor, regenAcc;
        int lastHp;
        readonly float[] skillReady;
        float dashLeft, enrageSpeed = 1.3f;
        bool dashHit;
        readonly System.Collections.Generic.HashSet<MercState> dashHitMercs = new System.Collections.Generic.HashSet<MercState>();
        string evt;

        // 이번 프레임에 틀 동작 (호출 한 번에 많아야 하나)
        string anim;
        float animSpeed;
        bool animRestart;

        /// <param name="walkSpeed">한가할 때 걷는 속도(m/초)</param>
        /// <param name="walkAnim">걷기 동작 재생 속도</param>
        public CreatureBrain(CreatureState state, GameState game, float walkSpeed, float walkAnim)
        {
            State = state;
            this.game = game;
            map = game?.Map;
            this.walkSpeed = walkSpeed;
            this.walkAnim = walkAnim;
            rng = new Random(state.Index * 7919 + 17);
            Yaw = (float)rng.NextDouble() * 360f;
            target = state.Pos;
            wait = (float)rng.NextDouble() * 4f;
            if (state.Dead) { Current = Mode.Dead; DeadFor = 99f; }
            skillReady = new float[state.Def?.Skills?.Count ?? 0];
            lastHp = state.Hp;
        }

        /// <summary>이번 프레임에 일어난 일 ("roar"·"slam"·"charge"·"enrage") — 화면이 흔들림·소리에 쓴다.</summary>
        public bool TakeEvent(out string e)
        {
            e = evt;
            evt = null;
            return e != null;
        }

        /// <summary>이번 프레임에 틀 동작을 꺼낸다 (없으면 false).</summary>
        public bool TakeAnim(out string key, out float speed, out bool restart)
        {
            key = anim;
            speed = animSpeed;
            restart = animRestart;
            anim = null;
            return key != null;
        }

        void Play(string key, float speed, bool restart = false)
        {
            anim = key;
            animSpeed = speed;
            animRestart = restart;
        }

        /// <summary>맞았을 때 (체력은 CombatSystem이 이미 깎음). player = 내 위치.</summary>
        public void OnHit(float now, Vec2 player)
        {
            if (State.Dead) { Die(); return; }
            calmAt = now + 12f;
            calmFor = 0;
            if (Current == Mode.Cast) return;   // 패턴 쓰는 중엔 맞아도 끊기지 않음
            if (Current != Mode.Chase && State.Def.Behavior != Behavior.Flee) Engage(now);
            Current = State.Def.Behavior == Behavior.Flee ? Mode.Flee : Mode.Chase;
            if (Current == Mode.Flee) PickFleeTarget(player);
        }

        /// <summary>싸움이 시작됨: 패턴은 조금 뒤부터 (곧장 돌진하지 않게).</summary>
        void Engage(float now)
        {
            for (int i = 0; i < skillReady.Length; i++) skillReady[i] = UMath.Max(skillReady[i], now + 1.2f + i * 0.7f);
        }

        void Die()
        {
            Casting = null;
            Current = Mode.Dead;
            DeadFor = 0;
            Play("death", 1f, true);
        }

        /// <summary>상태가 바뀜 (쓰러짐·다시 나타남). 다시 나타났으면 true — 화면이 다시 보이게 한다.</summary>
        public bool OnStateChanged()
        {
            if (State.Dead) { if (Current != Mode.Dead) Die(); return false; }
            if (Current != Mode.Dead) return false;
            Current = Mode.Wander;
            wait = 1f;
            Play("idle", 1f, true);
            return true;
        }

        /// <summary>한 프레임 생각하고 움직인다. 이번에 나를 문 피해를 돌려준다(없으면 0).</summary>
        public int Update(float dt, float now, Vec2 player)
        {
            int dealt = 0;
            attackCd -= dt;

            if (Current == Mode.Dead)
            {
                DeadFor += dt;
                return 0;
            }

            // 기절 (M9: 망치 마무리·받아치기): 패턴·공격이 끊기고 제자리에서 휘청
            if (State.StunLeft > 0)
            {
                attackHitAt = -1;
                if (Current == Mode.Cast) EndCast(now);
                if (Current != Mode.Flee) Current = Mode.Chase;
                Play("idle", 0.35f);
                return 0;
            }

            float toPlayer = Vec2.Distance(player, Pos);
            bool playerAlive = !game.Dead;
            var def = State.Def;
            var home = new Vec2(State.Spawn.X, State.Spawn.Z);

            // 노리는 대상: 용병에게 맞았거나 도발당했으면 그 용병 (FocusLeft 초), 아니면 주인공
            if (State.Focus != null)
            {
                State.FocusLeft -= dt;
                if (State.FocusLeft <= 0 || !State.Focus.Active) { State.Focus = null; State.FocusLeft = 0; }
            }
            var focus = State.Focus;
            var tgt = focus != null ? focus.Pos : player;
            float toTgt = Vec2.Distance(tgt, Pos);

            // 격노: 체력이 줄면 한 번
            if (!Enraged)
                foreach (var sk in def.Skills)
                    if (sk.Type == SkillType.Enrage && sk.HpBelow > 0 && State.Hp < def.Hp * sk.HpBelow)
                    {
                        Enraged = true;
                        enrageSpeed = sk.Speed > 0 ? sk.Speed : 1.3f;
                        evt = "enrage";
                        break;
                    }

            // 공격형: 가까이 오면 먼저 덤빈다 / 동료의 포효를 들었으면(Angry) 같이 덤빈다
            if (Current == Mode.Wander && playerAlive &&
                ((def.Behavior == Behavior.Aggressive && toPlayer < def.AggroRange + Radius) || (State.Angry && def.Behavior != Behavior.Flee)))
            {
                Current = Mode.Chase;
                calmAt = now + 8f;
                Engage(now);
            }
            if (Current == Mode.Cast)
            {
                if (!playerAlive) EndCast(now);
                else return dealt + UpdateCast(dt, now, player, toPlayer, tgt);
            }
            if (Current == Mode.Chase && (!playerAlive || Vec2.Distance(Pos, home) > 22f || (now > calmAt && toTgt > def.AggroRange + 4)))
            {
                Current = Mode.Wander;
                target = home;
                wait = 0;
                State.Angry = false;
            }

            // 공격 순간: 휘두르기 시작 후 조금 뒤 아직 닿으면 피해
            if (attackHitAt > 0 && now >= attackHitAt)
            {
                attackHitAt = -1;
                if (focus != null)
                {
                    if (toTgt <= def.AttackRange + Radius + 0.6f) game.Combat.CreatureHitsMerc(State, focus);
                }
                else if (playerAlive && toPlayer <= def.AttackRange + Radius + 0.6f)
                    dealt = game.Combat.CreatureHitsPlayer(State);
            }

            switch (Current)
            {
                case Mode.Chase:
                {
                    var to = tgt - Pos;
                    float want = UMath.Atan2(to.X, to.Z) * UMath.Rad2Deg;
                    if (attackHitAt < 0 && TryStartSkill(now, toTgt, to)) break;
                    if (toTgt <= def.AttackRange + Radius)
                    {
                        Yaw = UMath.MoveTowardsAngle(Yaw, want, 360f * dt);
                        if (attackCd <= 0)
                        {
                            attackCd = def.Cooldown * CdMul;
                            attackHitAt = now + 0.4f;
                            Play("attack", 1.2f, true);
                        }
                        else if (attackHitAt < 0 && attackCd < def.Cooldown - 0.8f) Play("idle", 1f);
                    }
                    else if (attackHitAt < 0)
                    {
                        MoveToward(tgt, def.Speed * SpeedMul, dt);
                        Play("run", SpeedMul);
                    }
                    break;
                }
                case Mode.Flee:
                {
                    if (now > calmAt - 6f || Vec2.Distance(Pos, target) < 0.5f) { Current = Mode.Wander; wait = 1f; State.Angry = false; break; }
                    MoveToward(target, def.Speed, dt);
                    Play("run", 1.1f);
                    break;
                }
                default:
                    Recover(dt);
                    Wander(dt);
                    break;
            }
            if (Current != Mode.Wander) { calmFor = 0; lastHp = State.Hp; }
            return dealt;
        }

        /// <summary>
        /// 비전투 회복 (보드 w19): 싸움이 끝나 한가해진 뒤(쫓다 포기·도망 끝) <see cref="CombatDef.CreatureRegenDelay"/>초가 지나면
        /// 초당 최대 체력의 <see cref="CombatDef.CreatureRegenRate"/>만큼 찬다. 그사이 또 맞거나 출혈·화상이 남아 있으면 처음부터 다시 센다.
        /// 다 차면 격노도 풀린다 (다시 싸우면 체력이 줄 때 또 격노).
        /// </summary>
        void Recover(float dt)
        {
            var c = game.Data.Combat;
            int max = State.Def.Hp;
            if (State.Hp < lastHp || State.BleedLeft > 0 || State.BurnLeft > 0) calmFor = 0;
            lastHp = State.Hp;
            if (State.Hp >= max || c.CreatureRegenRate <= 0) { regenAcc = 0; return; }
            calmFor += dt;
            if (calmFor < c.CreatureRegenDelay) return;
            regenAcc += max * c.CreatureRegenRate * dt;
            int n = (int)regenAcc;
            if (n <= 0) return;
            regenAcc -= n;
            State.Hp = Math.Min(max, State.Hp + n);
            lastHp = State.Hp;
            if (State.Hp >= max) Enraged = false;
        }

        // ───────────────────────── 행동 패턴

        /// <summary>사진·시험용: 이 종류 패턴을 바로 준비시킨다 (조건 무시). 없으면 false.</summary>
        public bool ForceSkill(SkillType type, float now, Vec2 player)
        {
            var skills = State.Def.Skills;
            for (int i = 0; i < skills.Count; i++)
                if (skills[i].Type == type) { skillReady[i] = 0; return StartSkill(i, now, player - Pos); }
            return false;
        }

        /// <summary>쓸 수 있는 패턴이 있으면 준비를 시작한다.</summary>
        bool TryStartSkill(float now, float toPlayer, Vec2 to)
        {
            var skills = State.Def.Skills;
            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                if (now < skillReady[i]) continue;
                bool ok = sk.Type switch
                {
                    SkillType.Charge => toPlayer >= sk.MinRange && toPlayer <= sk.Range * 0.9f,
                    SkillType.Slam => toPlayer <= sk.Radius * 0.85f,
                    SkillType.Roar => sk.HpBelow <= 0 || State.Hp < State.Def.Hp * sk.HpBelow,
                    _ => false,
                };
                if (!ok) continue;
                return StartSkill(i, now, to);
            }
            return false;
        }

        bool StartSkill(int i, float now, Vec2 to)
        {
            {
                var sk = State.Def.Skills[i];
                skillReady[i] = now + sk.Cooldown * CdMul;
                Casting = sk;
                Winding = true;
                CastStartedAt = now;
                CastHitAt = now + sk.Windup;
                CastOrigin = Pos;
                float len = UMath.Max(0.01f, to.Length);
                CastDir = new Vec2(to.X / len, to.Z / len);
                Yaw = UMath.Atan2(to.X, to.Z) * UMath.Rad2Deg;
                Current = Mode.Cast;
                attackHitAt = -1;
                dashHit = false;
                dashHitMercs.Clear();
                if (sk.Type == SkillType.Charge) Play("idle", 1.6f, true);
                else Play("attack", 0.55f, true);
                return true;
            }
        }

        int UpdateCast(float dt, float now, Vec2 player, float toPlayer, Vec2 tgt)
        {
            var sk = Casting;
            int dealt = 0;
            if (Winding)
            {
                if (sk.Type == SkillType.Slam)   // 땅 찍기는 준비 중에도 나를 바라봄
                {
                    var to = tgt - Pos;
                    Yaw = UMath.MoveTowardsAngle(Yaw, UMath.Atan2(to.X, to.Z) * UMath.Rad2Deg, 120f * dt);
                }
                if (now < CastHitAt) return 0;
                Winding = false;
                switch (sk.Type)
                {
                    case SkillType.Charge:
                        dashLeft = sk.Range;
                        evt = "charge";
                        Play("run", 1.7f, true);
                        return 0;
                    case SkillType.Slam:
                        evt = "slam";
                        if (toPlayer <= sk.Radius + 0.3f) dealt = game.Combat.CreatureHitsPlayer(State, sk.Damage);
                        foreach (var m in game.Mercs)   // 둘레의 용병도 맞음
                            if (m.Active && Vec2.Distance(m.Pos, Pos) <= sk.Radius + 0.3f) game.Combat.CreatureHitsMerc(State, m, sk.Damage);
                        break;
                    case SkillType.Roar:
                        evt = "roar";
                        CallAllies(sk.Radius > 0 ? sk.Radius : 15f);
                        break;
                }
                EndCast(now);
                return dealt;
            }

            // 돌진: 정한 방향으로 곧게 달림
            float step = UMath.Min(dashLeft, State.Def.Speed * sk.Speed * SpeedMul * dt);
            var next = Movement.Move(map, Pos, CastDir.X * step, CastDir.Z * step, 0.4f);
            bool blocked = (next - Pos).Length < step * 0.3f;
            Pos = next;
            dashLeft -= step;
            if (!dashHit && Vec2.Distance(player, Pos) <= Radius + sk.Radius)
            {
                dashHit = true;
                dealt = game.Combat.CreatureHitsPlayer(State, sk.Damage);
            }
            foreach (var m in game.Mercs)   // 길에 있던 용병도 한 번씩
                if (m.Active && !dashHitMercs.Contains(m) && Vec2.Distance(m.Pos, Pos) <= Radius + sk.Radius)
                {
                    dashHitMercs.Add(m);
                    game.Combat.CreatureHitsMerc(State, m, sk.Damage);
                }
            if (blocked || dashLeft <= 0.01f) EndCast(now);
            return dealt;
        }

        void EndCast(float now)
        {
            Casting = null;
            Winding = false;
            Current = Mode.Chase;
            attackCd = UMath.Max(attackCd, 0.6f);
            Play("idle", 1f);
        }

        /// <summary>포효: 반경 안의 살아 있는 동료(도망형 빼고)를 화나게 해서 같이 덤비게 한다.</summary>
        void CallAllies(float radius)
        {
            if (game == null) return;
            foreach (var c in game.Creatures)
            {
                if (c == State || c.Dead || c.Def.Behavior == Behavior.Flee) continue;
                if (Vec2.Distance(c.Pos, Pos) <= radius) c.Angry = true;
            }
        }

        void Wander(float dt)
        {
            if (wait > 0)
            {
                wait -= dt;
                Play("idle", 1f);
                if (wait <= 0) PickTarget();
                return;
            }
            if (Vec2.Distance(target, Pos) < 0.3f) { wait = 2f + (float)rng.NextDouble() * 5f; return; }
            if (!MoveToward(target, walkSpeed, dt)) wait = 1f + (float)rng.NextDouble() * 2f;
            Play("walk", walkAnim);
        }

        /// <summary>목표 쪽으로 걷는다. 막혀서 거의 못 갔으면 false.</summary>
        bool MoveToward(Vec2 goal, float speed, float dt)
        {
            var to = goal - Pos;
            float dist = to.Length;
            if (dist < 0.05f) return true;
            float step = UMath.Min(dist, speed * dt);
            var next = Movement.Move(map, Pos, to.X / dist * step, to.Z / dist * step, 0.4f);
            bool moved = (next - Pos).Length >= step * 0.3f;
            Pos = next;
            float want = UMath.Atan2(to.X, to.Z) * UMath.Rad2Deg;
            Yaw = UMath.MoveTowardsAngle(Yaw, want, 200f * dt);
            return moved;
        }

        void PickTarget()
        {
            for (int i = 0; i < 8; i++)
            {
                float a = (float)rng.NextDouble() * UMath.PI * 2;
                float r = (float)rng.NextDouble() * State.Spawn.HomeRadius;
                var p = new Vec2(State.Spawn.X + UMath.Cos(a) * r, State.Spawn.Z + UMath.Sin(a) * r);
                if (!map.IsSolidAt(p.X, p.Z)) { target = p; return; }
            }
            wait = 2f;
        }

        void PickFleeTarget(Vec2 player)
        {
            var away = Pos - player;
            float len = UMath.Max(0.01f, away.Length);
            for (int i = 0; i < 8; i++)
            {
                float a = UMath.Atan2(away.Z, away.X) + ((float)rng.NextDouble() - 0.5f) * 1.2f;
                var p = Pos + new Vec2(UMath.Cos(a), UMath.Sin(a)) * (8f + (float)rng.NextDouble() * 4f);
                if (!map.IsSolidAt(p.X, p.Z)) { target = p; return; }
            }
            target = Pos + away * (6f / len);
        }
    }
}
