using System.Collections.Generic;
using Primal.Core;
using UnityEngine;

namespace Primal.World
{
    /// <summary>
    /// 공룡 한 마리. M0에서는 사는 곳 주변을 어슬렁거리기만 한다 (사냥·공격은 M4).
    /// </summary>
    public sealed class CreatureView : MonoBehaviour
    {
        public sealed class Species
        {
            public float Length, WalkSpeed, WalkAnim;
        }

        public static readonly Dictionary<string, Species> Table = new Dictionary<string, Species>
        {
            ["Velociraptor"] = new Species { Length = 2.6f, WalkSpeed = 1.8f, WalkAnim = 1.2f },
            ["Parasaurolophus"] = new Species { Length = 5.2f, WalkSpeed = 1.3f, WalkAnim = 1f },
            ["Stegosaurus"] = new Species { Length = 6.2f, WalkSpeed = 1.0f, WalkAnim = 0.9f },
            ["Triceratops"] = new Species { Length = 5.8f, WalkSpeed = 1.1f, WalkAnim = 0.9f },
            ["Apatosaurus"] = new Species { Length = 13f, WalkSpeed = 1.1f, WalkAnim = 0.7f },
            ["Trex"] = new Species { Length = 9.5f, WalkSpeed = 1.6f, WalkAnim = 0.9f },
        };

        public string SpeciesName { get; private set; }
        public Vec2 Pos;
        CreatureSpawn spawn;
        Species sp;
        WorldMap map;
        TerrainView terrain;
        Animation anim;
        System.Random rng;
        Vec2 target;
        float wait;
        float yaw;
        string playing;

        public static CreatureView Create(CreatureSpawn spawn, WorldMap map, TerrainView terrain, Transform parent, int index)
        {
            Table.TryGetValue(spawn.Species, out var sp);
            sp ??= new Species { Length = 3, WalkSpeed = 1, WalkAnim = 1 };
            var rng = new System.Random(index * 7919 + 17);
            float yaw = (float)rng.NextDouble() * 360f;
            var pos = new Vector3(spawn.X, terrain.HeightAt(spawn.X, spawn.Z), spawn.Z);
            var holder = Models.Place("dinos/" + spawn.Species, parent, pos, yaw, width: sp.Length, pose: "idle");
            if (holder == null) return null;
            var c = holder.AddComponent<CreatureView>();
            c.SpeciesName = spawn.Species;
            c.spawn = spawn;
            c.sp = sp;
            c.map = map;
            c.terrain = terrain;
            c.rng = rng;
            c.yaw = yaw;
            c.Pos = new Vec2(spawn.X, spawn.Z);
            c.target = c.Pos;
            c.wait = (float)rng.NextDouble() * 4f;
            c.anim = holder.GetComponentInChildren<Animation>();
            if (c.anim != null)
                foreach (AnimationState st in c.anim)
                    st.wrapMode = st.name.ToLowerInvariant().Contains("death") || st.name.ToLowerInvariant().Contains("attack") ? WrapMode.Once : WrapMode.Loop;
            c.Play("idle", 1f);
            return c;
        }

        void Play(string key, float speed)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, key);
            if (clip == null) return;
            anim[clip.name].speed = speed;
            if (playing == clip.name) return;
            playing = clip.name;
            anim.CrossFade(clip.name, 0.25f);
        }

        /// <summary>에디터 사진용: 특정 동작의 한 순간으로 멈춤.</summary>
        public void Freeze(string key, float t)
        {
            if (anim == null) return;
            var clip = Models.FindClip(anim, key);
            if (clip != null) clip.SampleAnimation(anim.gameObject, clip.length * t);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (wait > 0)
            {
                wait -= dt;
                Play("idle", 1f);
                if (wait <= 0) PickTarget();
            }
            else
            {
                var to = target - Pos;
                float dist = to.Length;
                if (dist < 0.3f)
                {
                    wait = 2f + (float)rng.NextDouble() * 5f;
                }
                else
                {
                    float step = Mathf.Min(dist, sp.WalkSpeed * dt);
                    var next = Movement.Move(map, Pos, to.X / dist * step, to.Z / dist * step, 0.4f);
                    if ((next - Pos).Length < step * 0.3f) wait = 1f + (float)rng.NextDouble() * 2f; // 막힘 → 잠깐 쉬고 다른 곳
                    Pos = next;
                    float want = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
                    yaw = Mathf.MoveTowardsAngle(yaw, want, 120f * dt);
                    Play("walk", sp.WalkAnim);
                }
            }
            transform.SetPositionAndRotation(new Vector3(Pos.X, terrain.HeightAt(Pos.X, Pos.Z), Pos.Z), Quaternion.Euler(0, yaw, 0));
        }

        void PickTarget()
        {
            for (int i = 0; i < 8; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2;
                float r = (float)rng.NextDouble() * spawn.HomeRadius;
                var p = new Vec2(spawn.X + Mathf.Cos(a) * r, spawn.Z + Mathf.Sin(a) * r);
                if (!map.IsSolidAt(p.X, p.Z)) { target = p; return; }
            }
            wait = 2f;
        }
    }
}
