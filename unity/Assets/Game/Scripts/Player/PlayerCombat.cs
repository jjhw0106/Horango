using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using Horango.UI;
using Horango.World;
using UnityEngine;

namespace Horango.Player
{
    /// <summary>
    /// 전투: 타겟 고르기(Tab — 화면에 보이는 적을 가까운 순서로 돌아가며, Esc 취소), 앞의 공룡 고르기(무기 사거리),
    /// 근접 공격 동작·맞는 순간 판정, 원거리 쏘기(활·지팡이 — 화살·마나·쿨타임은 Core <see cref="RangedSystem"/>),
    /// 연출 — 번쩍임·피해 숫자(치명타는 금색 큼)·히트스톱·화면 흔들림.
    /// </summary>
    public sealed class PlayerCombat
    {
        readonly PlayerController p;

        public PlayerCombat(PlayerController controller) => p = controller;

        /// <summary>지금까지 맞힌 횟수·치명타 횟수·쏜 횟수 (자동 시연 보고용).</summary>
        public static int Hits, Crits, Shots, Finishers;

        /// <summary>Tab 으로 고른 적 (없으면 null). 쓰러지거나 너무 멀어지면 저절로 풀린다.</summary>
        public CreatureView Target { get; private set; }

        float TargetRange => p.State.Data.Player.TargetRange;

        // ───────────────────────── 타겟 (Tab)

        /// <summary>화면에 보이고 TargetRange 안에 있는 살아 있는 적, 가까운 순서.</summary>
        public List<CreatureView> VisibleFoes()
        {
            var list = new List<CreatureView>();
            var cam = Camera.main;
            foreach (var c in p.Creatures)
            {
                if (c == null || c.State.Dead) continue;
                if (Vec2.Distance(c.Pos, p.Pos) > TargetRange) continue;
                if (cam != null)
                {
                    var v = cam.WorldToViewportPoint(c.transform.position + Vector3.up * c.Radius);
                    if (v.z <= 0 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) continue;
                }
                list.Add(c);
            }
            list.Sort((a, b) => Vec2.Distance(a.Pos, p.Pos).CompareTo(Vec2.Distance(b.Pos, p.Pos)));
            return list;
        }

        /// <summary>
        /// 다음 적으로 (처음 누르면 가장 가까운 적). wrapToNone 이면 마지막 다음은 "타겟 없음"(터치 버튼용 — 따로 취소 버튼이 없으니).
        /// 고른 적(없으면 null)을 돌려준다.
        /// </summary>
        public CreatureView CycleTarget(bool wrapToNone = false)
        {
            var foes = VisibleFoes();
            if (foes.Count == 0) { Target = null; return null; }
            int i = Target != null ? foes.IndexOf(Target) : -1;
            if (i < 0) Target = foes[0];
            else if (i + 1 < foes.Count) Target = foes[i + 1];
            else Target = wrapToNone ? null : foes[0];
            return Target;
        }

        public void ClearTarget() => Target = null;

        /// <summary>매 프레임: 쓰러졌거나 너무 멀어진 타겟은 푼다.</summary>
        public void TickTarget()
        {
            if (Target == null) return;
            if (Target.State.Dead || Vec2.Distance(Target.Pos, p.Pos) > TargetRange + 5f) Target = null;
        }

        static float EdgeDistance(PlayerController p, CreatureView c) => Mathf.Max(0, (c.Pos - p.Pos).Length - c.Radius);

        // ───────────────────────── 고르기

        /// <summary>
        /// 공격할 적: 타겟이 사거리 안이면 그것, 아니면 손이 닿고 대체로 앞쪽에 있는 공룡 중 가장 알맞은 것.
        /// 원거리 무기면 사거리 안의 가장 가까운 적(방향 상관없이 — 돌아서 쏨).
        /// </summary>
        public CreatureView FindFoe()
        {
            float reach = p.State.Gear.AttackRange + 0.3f;
            if (Target != null && !Target.State.Dead && EdgeDistance(p, Target) <= reach) return Target;
            bool ranged = p.State.Ranged.Equipped;
            CreatureView best = null;
            float bestScore = float.MaxValue;
            var f = p.Facing;
            foreach (var c in p.Creatures)
            {
                if (c == null || c.State.Dead) continue;
                var to = c.Pos - p.Pos;
                float dist = EdgeDistance(p, c);
                if (dist > reach) continue;
                float facing = to.Length > 0.01f ? (to.X * f.X + to.Z * f.Z) / to.Length : 1f;
                if (!ranged && facing < -0.2f && dist > 0.6f) continue;
                float score = ranged ? dist - facing * 2f : dist - facing;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            return best;
        }

        /// <summary>타겟이 있는데 사거리 밖인가 (안내 문구용).</summary>
        public bool TargetOutOfRange => Target != null && EdgeDistance(p, Target) > p.State.Gear.AttackRange + 0.3f;

        public float TargetDistance => Target != null ? EdgeDistance(p, Target) : 0;

        void Face(CreatureView foe)
        {
            if (foe == null) return;
            var to = foe.Pos - p.Pos;
            p.Yaw = Mathf.Atan2(to.X, to.Z) * Mathf.Rad2Deg;
            p.Apply();
        }

        // ───────────────────────── 근접

        /// <summary>공격 (pressed = 이번 프레임에 새로 누름 — 못 쏠 때 알림을 한 번만).</summary>
        public void StartAttack(CreatureView foe, bool pressed = true)
        {
            if (p.State.Ranged.Equipped) { StartShot(foe, pressed); return; }
            Face(foe);
            var s = p.State;
            var w = s.Gear.EquippedDef(EquipSlot.Weapon);
            // 이어 치기: 앞 공격이 끝나고 ComboWindow 초 안에 또 치면 다음 동작 (검 3타·창 2타·망치 2타), 마지막 타가 마무리 일격 (M9)
            combo = Time.time - lastSwingEnd < s.Data.Combat.ComboWindow ? combo + 1 : 0;
            var info = s.Combat.HitInfoFor(w, combo);
            string clip = MeleeClip(w, combo);
            float dur = p.View.OneShot(clip, (info.Finisher ? 1.3f : 1.5f) * s.Gear.AttackSpeed);
            lastSwingEnd = Time.time + dur;
            p.ScheduleHit(Time.time + dur * 0.42f, () =>
            {
                var target = FindFoe();
                if (target == null) return;
                Land(target, s.Combat.HitCreature(target.State, s.Gear.AttackDamage, info));
            });
        }

        int combo;
        float lastSwingEnd = -9;

        /// <summary>무기 계열별 근접 동작. combo = 이어 친 횟수(0부터).</summary>
        public static string MeleeClip(ItemDef w, int combo)
        {
            if (w == null) return combo % 2 == 0 ? "Unarmed_Melee_Attack_Punch_A" : "Unarmed_Melee_Attack_Punch_B";
            switch (w.Family)
            {
                case WeaponFamily.Sword:
                    return (combo % 3) switch { 0 => "1H_Melee_Attack_Slice_Diagonal", 1 => "1H_Melee_Attack_Slice_Horizontal", _ => "1H_Melee_Attack_Chop" };
                case WeaponFamily.Spear:
                    return combo % 2 == 0 ? "1H_Melee_Attack_Stab" : "2H_Melee_Attack_Stab";
                case WeaponFamily.Hammer:
                    return combo % 2 == 0 ? "2H_Melee_Attack_Chop" : "2H_Melee_Attack_Slice";
                default:
                    return "1H_Melee_Attack_Slice_Diagonal";
            }
        }

        // ───────────────────────── 원거리

        /// <summary>
        /// 쏘기: 화살·마나·쿨타임을 Core 에서 확인하고 한 발. 동작이 손을 놓는 순간에 화살·불덩이가 날아가 맞는다.
        /// 못 쏘면(화살 없음·마나 부족) pressed 일 때만 알림 — 누르고 있는 동안 알림이 쌓이지 않게.
        /// </summary>
        public void StartShot(CreatureView foe, bool pressed)
        {
            var s = p.State;
            var why = s.Ranged.WhyNot();
            if (why != null)
            {
                if (pressed && why != "") p.Hud.Toast(why, UiKit.Bad);
                return;
            }
            if (foe == null)
            {
                if (pressed) p.Hud.Toast(Target != null ? "너무 멀어요 — 더 다가가세요" : "쏠 적이 없어요 (Tab으로 고르기)", UiKit.Bad);
                return;
            }
            if (!s.Ranged.TryFire(out var shot)) return;
            Shots++;
            Sfx.Play(shot.Magic ? "magic" : "bow");
            Face(foe);
            string clip = shot.Magic ? "Spellcast_Shoot" : "2H_Ranged_Shoot";
            float dur = p.View.OneShot(clip, shot.Magic ? 1.6f : 1.8f);
            var target = foe;
            p.ScheduleHit(Time.time + dur * (shot.Magic ? 0.4f : 0.35f), () =>
            {
                var from = p.transform.position + Vector3.up * 1.35f + p.transform.forward * 0.5f;
                Projectile.Launch(from, () => target != null && !target.State.Dead
                        ? target.transform.position + Vector3.up * (target.Radius * 1.1f + 0.4f)
                        : (Vector3?)null,
                    shot.Magic, () =>
                    {
                        if (target == null || s.Dead) return;
                        Land(target, s.Combat.HitCreature(target.State, shot.Damage, s.Combat.HitInfoFor(s.Gear.EquippedDef(EquipSlot.Weapon), 0)), shot.Magic);
                    });
            });
        }

        // ───────────────────────── 맞는 순간 연출

        internal void Land(CreatureView target, ActionResult r, bool magic = false)
        {
            if (!r.Ok) return;
            Hits++;
            if (r.Crit) Crits++;
            if (r.Finisher) Finishers++;
            target.OnHit(r.Crit);
            p.Hud.ShowBar(target, p.Hud.CreatureLabel(target.State.Def));
            var at = target.transform.position + Vector3.up * (target.Radius * 1.4f + 0.8f);
            bool big = r.Crit || r.Finisher || r.Counter;
            string tag = r.Counter ? "받아치기 " : r.Finisher ? "마무리 " : "";
            if (r.Crit) p.Hud.Float(at, $"{tag}치명타 {r.Damage}!", UiKit.Gold, 36);
            else if (tag != "") p.Hud.Float(at, $"{tag}{r.Damage}!", new Color(1f, 0.85f, 0.45f), 32);
            else p.Hud.Float(at, r.Damage.ToString(), r.Finished ? UiKit.Gold : Color.white, r.Finished ? 30 : 26);
            Sfx.Play(big ? "crit" : "hit");
            if (r.Finished) Sfx.Play("kill");
            Chips.Burst(at - Vector3.up * 0.4f, magic ? new Color(1f, 0.55f, 0.15f) : new Color(0.85f, 0.25f, 0.2f));
            if (r.Finisher) Chips.Burst(at - Vector3.up * 0.6f, new Color(0.95f, 0.85f, 0.6f));
            CameraShake.Kick(r.Finished ? 0.25f : big ? 0.2f : 0.1f);
            HitStop.Freeze(r.Finished ? 0.12f : r.Counter ? 0.13f : big ? 0.09f : 0.05f);
            if (r.Finished)
            {
                if (Target == target) Target = null;
                p.Hud.Toast($"{target.State.Def.Name} 사냥!", UiKit.Gold);
                p.ReportGain(r.Gained, at + Vector3.up * 0.5f);
            }
        }
    }
}
