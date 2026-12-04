using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using UnityEngine;

namespace Horango.World
{
    /// <summary>
    /// 공룡 한 마리의 화면 (모델·애니메이션·쓰러진 뒤 가라앉기). 체력·죽음·드랍은 CombatSystem이,
    /// 배회·도망·추격·공격 타이밍 판단은 Core의 <see cref="CreatureBrain"/>이 한다.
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
        public CreatureBrain Brain { get; private set; }
        /// <summary>몸길이(m) — 모델 목록 크기.</summary>
        public float Length { get; private set; }
        public float Radius => Length * 0.22f;
        public Vec2 Pos { get => State.Pos; set => State.Pos = value; }

        GameState game;
        TerrainView terrain;
        Animation anim;
        Transform model;
        string playing;
        float sinkDepth;

        public System.Func<Vec2> PlayerPos;
        public System.Action<CreatureView, int> OnHitPlayer;

        public static CreatureView Create(CreatureState cs, GameState game, TerrainView terrain, Transform parent)
        {
            var spawn = cs.Spawn;
            if (!Table.TryGetValue(spawn.Species, out var sp))
            {
                Debug.LogWarning($"[horango] 공룡 화면 정보 없음(CreatureView.Table): {spawn.Species}");
                return null;
            }
            var brain = new CreatureBrain(cs, game, sp.WalkSpeed, sp.WalkAnim);
            var pos = new Vector3(cs.Pos.X, terrain.HeightAt(cs.Pos.X, cs.Pos.Z), cs.Pos.Z);
            var holder = Models.Place(sp.Model, parent, pos, brain.Yaw, pose: "idle");
            if (holder == null) return null;
            var c = holder.AddComponent<CreatureView>();
            float length = Models.Entry(sp.Model)?.Width ?? 0;
            if (length <= 0 && Models.MeasureBounds(holder, out var b)) length = Mathf.Max(b.size.x, b.size.z);
            c.Length = length > 0 ? length : 3f;
            brain.Radius = c.Radius;
            c.SpeciesName = spawn.Species;
            c.State = cs;
            c.Brain = brain;
            c.game = game;
            c.terrain = terrain;
            c.model = holder.transform.childCount > 0 ? holder.transform.GetChild(0) : holder.transform;
            c.anim = holder.GetComponentInChildren<Animation>();
            if (c.anim != null)
                foreach (AnimationState st in c.anim)
                {
                    string n = st.name.ToLowerInvariant();
                    st.wrapMode = n.Contains("death") ? WrapMode.ClampForever : n.Contains("attack") || n.Contains("jump") ? WrapMode.Once : WrapMode.Loop;
                }
            c.Play("idle", 1f);
            if (brain.Current == CreatureBrain.Mode.Dead) c.gameObject.SetActive(false);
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

        /// <summary>판단 쪽이 고른 동작을 튼다.</summary>
        void ApplyAnim()
        {
            if (Brain.TakeAnim(out var key, out var speed, out var restart)) Play(key, speed, restart);
        }

        /// <summary>에디터 사진용: 특정 동작의 한 순간으로 멈춤.</summary>
        public void Freeze(string key, float t)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, key);
            if (clip != null) clip.SampleAnimation(anim.gameObject, clip.length * t);
        }

        /// <summary>맞았을 때 (CombatSystem에서 체력은 이미 깎임): 흔들림 + 하얗게 번쩍 (치명타면 더 세게).</summary>
        public void OnHit(bool crit = false)
        {
            Shaker.Shake(model.gameObject, crit ? 7f : 4f, crit ? 0.28f : 0.2f);
            HitFlash.Flash(model.gameObject, crit ? 0.12f : 0.08f, crit ? 0.85f : 0.65f);
            Brain.OnHit(Time.time, PlayerPos != null ? PlayerPos() : Pos);
            ApplyAnim();
        }

        /// <summary>상태가 바뀜 (쓰러짐·다시 나타남 등).</summary>
        public void OnStateChanged()
        {
            bool revived = Brain.OnStateChanged();
            if (revived)
            {
                gameObject.SetActive(true);
                model.localPosition = new Vector3(model.localPosition.x, model.localPosition.y + sinkDepth, model.localPosition.z);
                sinkDepth = 0;
            }
            ApplyAnim();
            if (revived) gameObject.AddComponent<PopIn>();
        }

        void Update()
        {
            if (game == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);

            var player = PlayerPos != null ? PlayerPos() : new Vec2(-999, -999);
            int dmg = Brain.Update(dt, Time.time, player);
            if (dmg > 0) OnHitPlayer?.Invoke(this, dmg);
            ApplyAnim();

            if (Brain.Current == CreatureBrain.Mode.Dead)
            {
                if (Brain.DeadFor > 2.5f)
                {
                    float d = dt * 0.6f;
                    sinkDepth += d;
                    model.localPosition -= new Vector3(0, d, 0);
                    if (Brain.DeadFor > 5f) gameObject.SetActive(false);
                }
                return;
            }
            transform.SetPositionAndRotation(new Vector3(Pos.X, terrain.HeightAt(Pos.X, Pos.Z), Pos.Z), Quaternion.Euler(0, Brain.Yaw, 0));
        }
    }
}
