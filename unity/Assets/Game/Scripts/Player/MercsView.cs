using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using Horango.UI;
using Horango.World;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>용병 한 명의 화면 (체력 막대 열쇠·모습·판단 묶음).</summary>
    public sealed class MercView : MonoBehaviour
    {
        public MercState State;
        public MercBrain Brain;
        public CharacterView Body;
        public float Height = 1.9f;
    }

    /// <summary>
    /// 용병 화면 (C3): 같이 다니는 용병을 세우고 없애고, 매 프레임 판단(<see cref="MercBrain"/>)을 돌려
    /// 움직임·동작·맞는 연출·치유 숫자·전리품을 보여 준다.
    /// </summary>
    public sealed class MercsView : MonoBehaviour
    {
        GameState s;
        TerrainView terrain;
        Hud hud;
        PlayerController player;
        IReadOnlyDictionary<CreatureState, CreatureView> creatures;
        Transform root;
        readonly Dictionary<MercState, MercView> live = new Dictionary<MercState, MercView>();

        public IEnumerable<MercView> Live => live.Values;
        /// <summary>용병 공격이 닿은 횟수 (자동 시연 점검용).</summary>
        public static int Hits;

        public static MercsView Create(GameObject host, GameState state, TerrainView terrain, Hud hud, PlayerController player,
            IReadOnlyDictionary<CreatureState, CreatureView> creatures)
        {
            var v = host.AddComponent<MercsView>();
            v.s = state;
            v.terrain = terrain;
            v.hud = hud;
            v.player = player;
            v.creatures = creatures;
            v.root = new GameObject("Mercs").transform;
            state.MercChanged += _ => v.Sync();
            state.MercHurt += v.OnHurt;
            v.Sync();
            return v;
        }

        /// <summary>같이 다니는 용병만 화면에 둔다. 대열 자리는 순서대로.</summary>
        void Sync()
        {
            int slot = 0;
            foreach (var m in s.Mercs)
            {
                bool want = m.Active;
                live.TryGetValue(m, out var mv);
                if (want && mv == null) mv = live[m] = Spawn(m);
                else if (!want && mv != null)
                {
                    Chips.Burst(mv.transform.position + Vector3.up, new Color(0.9f, 0.9f, 0.8f));
                    Destroy(mv.gameObject);
                    live.Remove(m);
                    mv = null;
                }
                if (mv != null) mv.Brain.Slot = slot++;
            }
        }

        MercView Spawn(MercState m)
        {
            var pos = new Vector3(m.Pos.X, terrain.HeightAt(m.Pos.X, m.Pos.Z), m.Pos.Z);
            var body = CharacterView.Create(root, pos, 180f, m.Def.Model);
            body.name = "Merc_" + m.Def.Id;
            if (!string.IsNullOrEmpty(m.Def.Weapon)) body.ShowWeapon(m.Def.Weapon);
            if (!string.IsNullOrEmpty(m.Def.Tint) && ColorUtility.TryParseHtmlString(m.Def.Tint, out var tint)) Toon.Tint(body.gameObject, tint);
            var mv = body.gameObject.AddComponent<MercView>();
            mv.State = m;
            mv.Body = body;
            mv.Brain = new MercBrain(m, s);
            mv.Height = Models.Entry(m.Def.Model)?.Height ?? 1.9f;
            if (mv.Height <= 0) mv.Height = 1.9f;
            body.gameObject.AddComponent<PopIn>();
            return mv;
        }

        void Update()
        {
            if (s == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            var target = player != null && player.Target != null ? player.Target.State : null;
            foreach (var mv in live.Values)
            {
                if (mv == null) continue;
                var b = mv.Brain;
                b.Update(dt, Time.time, s.PlayerPos, target);
                var m = mv.State;
                var want = new Vector3(m.Pos.X, terrain.HeightAt(m.Pos.X, m.Pos.Z), m.Pos.Z);
                mv.transform.SetPositionAndRotation(want, Quaternion.Slerp(mv.transform.rotation, Quaternion.Euler(0, b.Yaw, 0), 1 - Mathf.Exp(-14f * dt)));
                if (b.TakeAnim(out var key, out var speed, out _)) Animate(mv, key, speed);
                foreach (var e in b.Events) Show(mv, e);
                hud.ShowAllyBar(mv, $"<color=#B8F0A0>{m.Def.Name}</color>");
            }
        }

        void Animate(MercView mv, string key, float speed)
        {
            var role = mv.State.Def.Role;
            switch (key)
            {
                case "run": mv.Body.Loop("Running_A", speed); break;
                case "idle": mv.Body.Loop(role == MercRole.Melee ? "Idle" : "Idle"); break;
                case "attack":
                    mv.Body.OneShot(role == MercRole.Melee ? "1H_Melee_Attack_Chop" : role == MercRole.Ranged ? "2H_Ranged_Shoot" : "Spellcast_Shoot", 1.5f);
                    if (role != MercRole.Melee) Sfx.Play(role == MercRole.Ranged ? "bow" : "magic");
                    break;
                case "skill": mv.Body.OneShot("2H_Melee_Attack_Spin", 1.4f); break;
                case "heal": mv.Body.OneShot("Spellcast_Raise", 1.6f); break;
            }
        }

        void Show(MercView mv, MercBrain.Event e)
        {
            var m = mv.State;
            switch (e.Kind)
            {
                case MercBrain.EventKind.Hit:
                    Land(mv, e.Creature, e.Result);
                    break;
                case MercBrain.EventKind.Shot:
                {
                    var c = e.Creature;
                    var r = e.Result;
                    creatures.TryGetValue(c, out var cv);
                    var from = mv.transform.position + Vector3.up * (mv.Height * 0.7f) + mv.transform.forward * 0.4f;
                    Projectile.Launch(from, () => cv != null ? cv.transform.position + Vector3.up * (cv.Radius * 1.1f + 0.4f) : (Vector3?)null,
                        m.Def.Role == MercRole.Healer, () => Land(mv, c, r));
                    break;
                }
                case MercBrain.EventKind.Heal:
                {
                    Vector3 at;
                    if (e.HealTarget == null) at = player.transform.position + Vector3.up * 2.2f;
                    else if (live.TryGetValue(e.HealTarget, out var tv) && tv != null) at = tv.transform.position + Vector3.up * (tv.Height + 0.3f);
                    else break;
                    hud.Float(at, "+" + e.Amount, new Color(0.55f, 1f, 0.55f), 24);
                    Chips.Burst(at - Vector3.up * 0.6f, new Color(0.5f, 1f, 0.6f));
                    break;
                }
                case MercBrain.EventKind.Skill:
                {
                    var sk = m.Def.Skills.Find(x => x.Type == e.Skill);
                    hud.Float(mv.transform.position + Vector3.up * (mv.Height + 0.6f), (sk?.Name ?? e.Skill.ToString()) + "!", UiKit.Gold, 24);
                    if (e.Skill == MercSkillType.Taunt || e.Skill == MercSkillType.Whirl) CameraShake.Kick(0.08f);
                    break;
                }
            }
        }

        /// <summary>용병의 공격이 닿은 순간 (주인공 공격보다 가볍게: 흔들림·멈춤 없음).</summary>
        void Land(MercView mv, CreatureState c, ActionResult r)
        {
            if (!r.Ok || c == null || !creatures.TryGetValue(c, out var cv) || cv == null) return;
            Hits++;
            cv.OnHit(r.Crit);
            hud.ShowBar(cv, hud.CreatureLabel(c.Def));
            var at = cv.transform.position + Vector3.up * (cv.Radius * 1.4f + 0.8f);
            hud.Float(at + Vector3.right * 0.4f, r.Damage.ToString(), new Color(0.75f, 0.95f, 1f), r.Crit ? 26 : 20);
            Sfx.Play("hit");
            if (r.Finished)
            {
                Sfx.Play("kill");
                hud.Toast($"{mv.State.Def.Name}이(가) {c.Def.Name} 사냥!", UiKit.Gold);
                player.ReportGain(r.Gained, at + Vector3.up * 0.5f);
                if (player.Target == cv) player.ClearTarget();
            }
        }

        void OnHurt(MercState m, int dmg)
        {
            if (!live.TryGetValue(m, out var mv) || mv == null) return;
            hud.Float(mv.transform.position + Vector3.up * (mv.Height + 0.2f), "-" + dmg, new Color(1f, 0.55f, 0.45f), 20);
            HitFlash.Flash(mv.Body.gameObject, 0.08f, 0.6f);
        }

        void OnDestroy()
        {
            if (root != null) Destroy(root.gameObject);
        }
    }
}
