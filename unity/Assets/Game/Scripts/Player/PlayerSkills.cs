using Horango.Core;
using Horango.Fx;
using Horango.Input;
using Horango.UI;
using Horango.World;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>
    /// 장비 스킬 쓰기 (M11a): Q·R = 무기에 새긴 스킬 1·2, G = 방패에 새긴 스킬. 규칙(기력·쿨타임·판정)은 Core <see cref="GearSkillSystem"/>,
    /// 여기는 동작·맞는 순간·이펙트·알림.
    /// </summary>
    public sealed class PlayerSkills
    {
        readonly PlayerController p;
        readonly PlayerCombat combat;
        public PlayerSkills(PlayerController controller, PlayerCombat playerCombat) { p = controller; combat = playerCombat; }

        /// <summary>지금까지 쓴 횟수·스킬로 맞힌 횟수 (자동 시연 보고용).</summary>
        public static int Casts, Landed;

        /// <summary>스킬 키가 눌렸으면 쓴다. 썼으면 true (이번 프레임 다른 행동을 막음).</summary>
        public bool TickInput()
        {
            for (int i = 0; i < GearSkillSystem.Slots; i++)
                if (p.Input.Pressed(GameAction.Skill1 + i)) return Use(i);
            return false;
        }

        static string ClipFor(GearSkillDef k) => !string.IsNullOrEmpty(k.Anim) ? k.Anim : k.Shape switch
        {
            SkillShape.Circle => "2H_Melee_Attack_Spin",
            SkillShape.Line => "2H_Melee_Attack_Stab",
            SkillShape.Blast => "Spellcast_Shoot",
            SkillShape.Volley => "2H_Ranged_Shoot",
            SkillShape.Buff => "Cheer",
            _ => "2H_Melee_Attack_Slice",
        };

        public bool Use(int slot)
        {
            var s = p.State;
            var why = s.Skill.WhyNot(slot);
            if (why != null)
            {
                // 스킬을 새길 수 없는 장비(칸 없음)면 조용히 넘어감
                bool hasSlot = GearSkillSystem.SlotsOf(s.Gear.EquippedDef(slot == 2 ? EquipSlot.Offhand : EquipSlot.Weapon)) > (slot == 2 ? 0 : slot);
                if (why != "" && (hasSlot || s.Skill.At(slot) != null)) p.Hud.Toast(why, UiKit.Bad);
                return false;
            }
            var k = s.Skill.Begin(slot);
            if (k == null) return false;
            Casts++;
            var foe = combat.Target != null && !combat.Target.State.Dead ? combat.Target : combat.FindFoe();
            if (foe != null && k.Shape != SkillShape.Buff && k.Shape != SkillShape.Circle)
            {
                var to = foe.Pos - p.Pos;
                if (to.Length > 0.05f) { p.Yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg; p.Apply(); }
            }
            float dur = p.View.OneShot(ClipFor(k), k.Shape == SkillShape.Buff ? 1.6f : 1.35f);
            p.Hud.Float(p.transform.position + Vector3.up * 2.3f, k.Name, SkillFx.ColorOf(k), 30);
            Sfx.Play(k.Shape == SkillShape.Blast || k.Shape == SkillShape.Buff ? "magic" : "roll");
            if (k.Shape == SkillShape.Buff)
            {
                SkillFx.Play(k, p.transform.position, p.Yaw, p.transform.position);
                p.Hud.Toast($"{k.Name} — {GearSkillSystem.Describe(k).Split('·')[0].Trim()}", UiKit.Gold);
                return true;
            }
            var target = foe;
            p.ScheduleHit(Time.time + dur * 0.4f, () =>
            {
                if (s.Dead) return;
                var facing = new Vec2(Mathf.Sin(p.Yaw * Mathf.Deg2Rad), Mathf.Cos(p.Yaw * Mathf.Deg2Rad));
                var tstate = target != null && !target.State.Dead ? target.State : null;
                Vector3 center = tstate != null && k.Shape == SkillShape.Blast && Vec2.Distance(tstate.Pos, p.Pos) - tstate.Radius <= k.Range
                    ? target.transform.position
                    : p.transform.position + new Vector3(facing.X, 0, facing.Z) * k.Range;
                SkillFx.Play(k, p.transform.position, p.Yaw, center);
                var hits = s.Skill.Resolve(k, p.Pos, facing, tstate);
                CameraShake.Kick(hits.Count > 0 ? 0.3f : 0.12f);
                foreach (var h in hits)
                {
                    var view = p.Creatures.Find(c => c != null && c.State == h.Creature);
                    if (view == null) continue;
                    Landed++;
                    if (k.Shape == SkillShape.Volley)
                    {
                        var from = p.transform.position + Vector3.up * 1.35f + p.transform.forward * 0.5f;
                        var v = view;
                        Projectile.Launch(from, () => v != null ? v.transform.position + Vector3.up * (v.Radius * 1.1f + 0.4f) : (Vector3?)null, false, () => { });
                    }
                    combat.Land(view, h.Result, k.Shape == SkillShape.Blast);
                }
            });
            return true;
        }
    }
}
