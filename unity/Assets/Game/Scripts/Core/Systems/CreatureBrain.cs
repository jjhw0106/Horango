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
        public enum Mode { Wander, Flee, Chase, Dead }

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

        readonly GameState game;
        readonly WorldMap map;
        readonly float walkSpeed, walkAnim;
        readonly Random rng;
        Vec2 target;
        float wait, attackCd, attackHitAt = -1, calmAt;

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
            Current = State.Def.Behavior == Behavior.Flee ? Mode.Flee : Mode.Chase;
            if (Current == Mode.Flee) PickFleeTarget(player);
        }

        void Die()
        {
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

            float toPlayer = Vec2.Distance(player, Pos);
            bool playerAlive = !game.Dead;
            var def = State.Def;
            var home = new Vec2(State.Spawn.X, State.Spawn.Z);

            // 공격형: 가까이 오면 먼저 덤빈다
            if (Current == Mode.Wander && def.Behavior == Behavior.Aggressive && playerAlive && toPlayer < def.AggroRange + Radius)
            {
                Current = Mode.Chase;
                calmAt = now + 8f;
            }
            if (Current == Mode.Chase && (!playerAlive || Vec2.Distance(Pos, home) > 22f || (now > calmAt && toPlayer > def.AggroRange + 4)))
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
                if (playerAlive && toPlayer <= def.AttackRange + Radius + 0.6f)
                    dealt = game.Combat.CreatureHitsPlayer(State);
            }

            switch (Current)
            {
                case Mode.Chase:
                {
                    var to = player - Pos;
                    float want = UMath.Atan2(to.X, to.Z) * UMath.Rad2Deg;
                    if (toPlayer <= def.AttackRange + Radius)
                    {
                        Yaw = UMath.MoveTowardsAngle(Yaw, want, 360f * dt);
                        if (attackCd <= 0)
                        {
                            attackCd = def.Cooldown;
                            attackHitAt = now + 0.4f;
                            Play("attack", 1.2f, true);
                        }
                        else if (attackHitAt < 0 && attackCd < def.Cooldown - 0.8f) Play("idle", 1f);
                    }
                    else if (attackHitAt < 0)
                    {
                        MoveToward(player, def.Speed, dt);
                        Play("run", 1f);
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
                    Wander(dt);
                    break;
            }
            return dealt;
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
