using Horango.Core;
using Horango.Fx;
using Horango.UI;
using Horango.World;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>
    /// 전투: 앞의 공룡 고르기(무기 사거리), 근접 공격 동작·맞는 순간 판정·연출 — 번쩍임·피해 숫자(치명타는 금색 큼)·히트스톱·화면 흔들림.
    /// (나중에 원거리·Tab 타겟도 여기)
    /// </summary>
    public sealed class PlayerCombat
    {
        readonly PlayerController p;

        public PlayerCombat(PlayerController controller) => p = controller;

        /// <summary>지금까지 맞힌 횟수·치명타 횟수 (자동 시연 보고용).</summary>
        public static int Hits, Crits;

        /// <summary>손이 닿고 대체로 앞쪽에 있는 공룡 중 가장 알맞은 것.</summary>
        public CreatureView FindFoe()
        {
            CreatureView best = null;
            float bestScore = float.MaxValue;
            var f = p.Facing;
            float reach = p.State.Gear.AttackRange + 0.3f;
            foreach (var c in p.Creatures)
            {
                if (c == null || c.State.Dead) continue;
                var to = c.Pos - p.Pos;
                float dist = Mathf.Max(0, to.Length - c.Radius);
                if (dist > reach) continue;
                float facing = to.Length > 0.01f ? (to.X * f.X + to.Z * f.Z) / to.Length : 1f;
                if (facing < -0.2f && dist > 0.6f) continue;
                float score = dist - facing;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        public void StartAttack(CreatureView foe)
        {
            if (foe != null)
            {
                var to = foe.Pos - p.Pos;
                p.Yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
                p.Apply();
            }
            var s = p.State;
            var w = s.Gear.EquippedDef(EquipSlot.Weapon);
            string clip = w == null ? "Unarmed_Melee_Attack_Punch_A"
                : w.Id.Contains("spear") || w.Id.Contains("dagger") ? "1H_Melee_Attack_Stab"
                : w.Id.Contains("club") || w.Id.Contains("hammer") ? "2H_Melee_Attack_Chop"
                : "1H_Melee_Attack_Slice_Diagonal";
            float dur = p.View.OneShot(clip, 1.5f * s.Gear.AttackSpeed);
            p.ScheduleHit(Time.time + dur * 0.42f, () =>
            {
                var target = FindFoe();
                if (target == null) return;
                var r = s.Combat.HitCreature(target.State);
                if (!r.Ok) return;
                Hits++;
                if (r.Crit) Crits++;
                target.OnHit(r.Crit);
                p.Hud.ShowBar(target, target.State.Def.Name);
                var at = target.transform.position + Vector3.up * (target.Radius * 1.4f + 0.8f);
                if (r.Crit) p.Hud.Float(at, $"치명타 {r.Damage}!", UiKit.Gold, 36);
                else p.Hud.Float(at, r.Damage.ToString(), r.Finished ? UiKit.Gold : Color.white, r.Finished ? 30 : 26);
                Chips.Burst(at - Vector3.up * 0.4f, new Color(0.85f, 0.25f, 0.2f));
                CameraShake.Kick(r.Finished ? 0.25f : r.Crit ? 0.2f : 0.1f);
                HitStop.Freeze(r.Finished ? 0.12f : r.Crit ? 0.09f : 0.05f);
                if (r.Finished)
                {
                    p.Hud.Toast($"{target.State.Def.Name} 사냥!", UiKit.Gold);
                    p.ReportGain(r.Gained, at + Vector3.up * 0.5f);
                }
            });
        }
    }
}
