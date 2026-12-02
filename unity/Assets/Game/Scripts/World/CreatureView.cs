using System.Collections.Generic;
using Horango.Core;
using UnityEngine;

namespace Horango.World
{
    /// <summary>
    /// 공룡 한 마리 (화면 + 행동). 체력·죽음·드랍은 GameState(CreatureState)가, 움직임·공격 타이밍은 여기서.
    ///   도망형: 맞으면 반대로 달아남 / 반격형: 맞으면 쫓아와 공격 / 공격형: 가까이 오면 먼저 덤빔
    /// </summary>
    public sealed class CreatureView : MonoBehaviour
    {
        public sealed class Species
        {
            public string Model;
            public float WalkSpeed, WalkAnim;
        }

        /// <summary>
        /// 종 → 모델 목록 id와 걷는 속도 (화면용). 몸길이(m)는 model_catalog.json 의 size_m.width, 체력·피해는 game_data.json.
        /// </summary>
        public static readonly Dictionary<string, Species> Table = new Dictionary<string, Species>
        {
            ["Velociraptor"] = new Species { Model = "creatures.velociraptor", WalkSpeed = 1.8f, WalkAnim = 1.2f },
            ["Parasaurolophus"] = new Species { Model = "creatures.parasaurolophus", WalkSpeed = 1.3f, WalkAnim = 1f },
            ["Stegosaurus"] = new Species { Model = "creatures.stegosaurus", WalkSpeed = 1.0f, WalkAnim = 0.9f },
            ["Triceratops"] = new Species { Model = "creatures.triceratops", WalkSpeed = 1.1f, WalkAnim = 0.9f },
            ["Apatosaurus"] = new Species { Model = "creatures.apatosaurus", WalkSpeed = 1.1f, WalkAnim = 0.7f },
            ["Trex"] = new Species { Model = "creatures.trex", WalkSpeed = 1.6f, WalkAnim = 0.9f },
        };

        public string SpeciesName { get; private set; }
        public CreatureState State { get; private set; }
        /// <summary>몸길이(m) — 모델 목록 크기.</summary>
        public float Length { get; private set; }
        public float Radius => Length * 0.22f;
        public Vec2 Pos { get => State.Pos; set => State.Pos = value; }

        Species sp;
        GameState game;
        WorldMap map;
        TerrainView terrain;
        Animation anim;
        Transform model;
        System.Random rng;
        Vec2 target;
        float wait, yaw, attackCd, attackHitAt = -1, calmAt, deadFor;
        string playing;

        public System.Func<Vec2> PlayerPos;
        public System.Action<CreatureView, int> OnHitPlayer;

        enum Mode { Wander, Flee, Chase, Dead }
        Mode mode = Mode.Wander;

        public static CreatureView Create(CreatureState cs, GameState game, TerrainView terrain, Transform parent)
        {
            var spawn = cs.Spawn;
            if (!Table.TryGetValue(spawn.Species, out var sp))
            {
                Debug.LogWarning($"[horango] 공룡 화면 정보 없음(CreatureView.Table): {spawn.Species}");
                return null;
            }
            var rng = new System.Random(cs.Index * 7919 + 17);
            float yaw = (float)rng.NextDouble() * 360f;
            var pos = new Vector3(cs.Pos.X, terrain.HeightAt(cs.Pos.X, cs.Pos.Z), cs.Pos.Z);
            var holder = Models.Place(sp.Model, parent, pos, yaw, pose: "idle");
            if (holder == null) return null;
            var c = holder.AddComponent<CreatureView>();
            float length = Models.Entry(sp.Model)?.Width ?? 0;
            if (length <= 0 && Models.MeasureBounds(holder, out var b)) length = Mathf.Max(b.size.x, b.size.z);
            c.Length = length > 0 ? length : 3f;
            c.SpeciesName = spawn.Species;
            c.State = cs;
            c.game = game;
            c.sp = sp;
            c.map = game?.Map;
            c.terrain = terrain;
            c.rng = rng;
            c.yaw = yaw;
            c.target = cs.Pos;
            c.wait = (float)rng.NextDouble() * 4f;
            c.model = holder.transform.childCount > 0 ? holder.transform.GetChild(0) : holder.transform;
            c.anim = holder.GetComponentInChildren<Animation>();
            if (c.anim != null)
                foreach (AnimationState st in c.anim)
                {
                    string n = st.name.ToLowerInvariant();
                    st.wrapMode = n.Contains("death") ? WrapMode.ClampForever : n.Contains("attack") || n.Contains("jump") ? WrapMode.Once : WrapMode.Loop;
                }
            c.Play("idle", 1f);
            if (cs.Dead) { c.mode = Mode.Dead; c.deadFor = 99f; c.gameObject.SetActive(false); }
            return c;
        }

        void Play(string key, float speed, bool restart = false)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, key);
            if (clip == null) return;
            anim[clip.name].speed = speed;
            if (playing == clip.name && !restart) return;
            playing = clip.name;
            if (restart) anim[clip.name].time = 0;
            anim.CrossFade(clip.name, 0.2f);
        }

        /// <summary>에디터 사진용: 특정 동작의 한 순간으로 멈춤.</summary>
        public void Freeze(string key, float t)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, key);
            if (clip != null) clip.SampleAnimation(anim.gameObject, clip.length * t);
        }

        /// <summary>맞았을 때 (GameState에서 체력은 이미 깎임).</summary>
        public void OnHit()
        {
            Shaker.Shake(model.gameObject, 4f, 0.2f);
            if (State.Dead) { Die(); return; }
            calmAt = Time.time + 12f;
            mode = State.Def.Behavior == Behavior.Flee ? Mode.Flee : Mode.Chase;
            if (mode == Mode.Flee) PickFleeTarget();
        }

        void Die()
        {
            mode = Mode.Dead;
            deadFor = 0;
            Play("death", 1f, true);
        }

        /// <summary>상태가 바뀜 (다시 나타남 등).</summary>
        public void OnStateChanged()
        {
            if (State.Dead) { if (mode != Mode.Dead) Die(); return; }
            if (mode == Mode.Dead)
            {
                mode = Mode.Wander;
                gameObject.SetActive(true);
                model.localPosition = new Vector3(model.localPosition.x, model.localPosition.y + sinkDepth, model.localPosition.z);
                sinkDepth = 0;
                wait = 1f;
                Play("idle", 1f, true);
                gameObject.AddComponent<PopIn>();
            }
        }

        float sinkDepth;

        void Update()
        {
            if (game == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            attackCd -= dt;

            if (mode == Mode.Dead)
            {
                deadFor += dt;
                if (deadFor > 2.5f)
                {
                    float d = dt * 0.6f;
                    sinkDepth += d;
                    model.localPosition -= new Vector3(0, d, 0);
                    if (deadFor > 5f) gameObject.SetActive(false);
                }
                return;
            }

            var player = PlayerPos != null ? PlayerPos() : new Vec2(-999, -999);
            float toPlayer = Vec2.Distance(player, Pos);
            bool playerAlive = !game.Dead;
            var def = State.Def;
            var home = new Vec2(State.Spawn.X, State.Spawn.Z);

            // 공격형: 가까이 오면 먼저 덤빈다
            if (mode == Mode.Wander && def.Behavior == Behavior.Aggressive && playerAlive && toPlayer < def.AggroRange + Radius)
            {
                mode = Mode.Chase;
                calmAt = Time.time + 8f;
            }
            if (mode == Mode.Chase && (!playerAlive || Vec2.Distance(Pos, home) > 22f || (Time.time > calmAt && toPlayer > def.AggroRange + 4)))
            {
                mode = Mode.Wander;
                target = home;
                wait = 0;
                State.Angry = false;
            }

            // 공격 순간: 휘두르기 시작 후 조금 뒤 아직 닿으면 피해
            if (attackHitAt > 0 && Time.time >= attackHitAt)
            {
                attackHitAt = -1;
                if (playerAlive && toPlayer <= def.AttackRange + Radius + 0.6f)
                {
                    int dmg = game.CreatureHitsPlayer(State);
                    if (dmg > 0) OnHitPlayer?.Invoke(this, dmg);
                }
            }

            switch (mode)
            {
                case Mode.Chase:
                {
                    var to = player - Pos;
                    float want = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
                    if (toPlayer <= def.AttackRange + Radius)
                    {
                        yaw = Mathf.MoveTowardsAngle(yaw, want, 360f * dt);
                        if (attackCd <= 0)
                        {
                            attackCd = def.Cooldown;
                            attackHitAt = Time.time + 0.4f;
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
                    if (Time.time > calmAt - 6f || Vec2.Distance(Pos, target) < 0.5f) { mode = Mode.Wander; wait = 1f; State.Angry = false; break; }
                    MoveToward(target, def.Speed, dt);
                    Play("run", 1.1f);
                    break;
                }
                default:
                    Wander(dt);
                    break;
            }
            transform.SetPositionAndRotation(new Vector3(Pos.X, terrain.HeightAt(Pos.X, Pos.Z), Pos.Z), Quaternion.Euler(0, yaw, 0));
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
            if (!MoveToward(target, sp.WalkSpeed, dt)) wait = 1f + (float)rng.NextDouble() * 2f;
            Play("walk", sp.WalkAnim);
        }

        /// <summary>목표 쪽으로 걷는다. 막혀서 거의 못 갔으면 false.</summary>
        bool MoveToward(Vec2 goal, float speed, float dt)
        {
            var to = goal - Pos;
            float dist = to.Length;
            if (dist < 0.05f) return true;
            float step = Mathf.Min(dist, speed * dt);
            var next = Movement.Move(map, Pos, to.X / dist * step, to.Z / dist * step, 0.4f);
            bool moved = (next - Pos).Length >= step * 0.3f;
            Pos = next;
            float want = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, want, 200f * dt);
            return moved;
        }

        void PickTarget()
        {
            for (int i = 0; i < 8; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2;
                float r = (float)rng.NextDouble() * State.Spawn.HomeRadius;
                var p = new Vec2(State.Spawn.X + Mathf.Cos(a) * r, State.Spawn.Z + Mathf.Sin(a) * r);
                if (!map.IsSolidAt(p.X, p.Z)) { target = p; return; }
            }
            wait = 2f;
        }

        void PickFleeTarget()
        {
            var player = PlayerPos != null ? PlayerPos() : Pos;
            var away = Pos - player;
            float len = Mathf.Max(0.01f, away.Length);
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.Atan2(away.Z, away.X) + ((float)rng.NextDouble() - 0.5f) * 1.2f;
                var p = Pos + new Vec2(Mathf.Cos(a), Mathf.Sin(a)) * (8f + (float)rng.NextDouble() * 4f);
                if (!map.IsSolidAt(p.X, p.Z)) { target = p; return; }
            }
            target = Pos + away * (6f / len);
        }
    }
}
