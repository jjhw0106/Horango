using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>스킬 한 번 쓴 결과 — 맞은 적과 피해 (화면이 숫자·이펙트를 띄운다).</summary>
    public struct SkillHit
    {
        public CreatureState Creature;
        public ActionResult Result;
    }

    /// <summary>
    /// 장비 스킬 (M11a): 무기에 1~2칸(등급 2부터 2칸), 방패에 1칸. 스킬석을 룬 제단 가까이에서 쓰면 "낀" 장비의 빈 칸에 새긴다
    /// (칸이 다 찼으면 가장 먼저 새긴 것이 밀려나 사라진다). 쓰기 = 기력 + 쿨타임. 칸 번호: 0·1 = 무기, 2 = 방패.
    /// 판정은 모양별 — 부채꼴(Arc)·둘레(Circle)·직선(Line)·떨어진 곳 폭발(Blast)·여러 적 쏘기(Volley)·내 몸 강화(Buff).
    /// </summary>
    public sealed class GearSkillSystem
    {
        public const int Slots = 3;
        readonly GameState s;
        public GearSkillSystem(GameState s) { this.s = s; }
        GameData Data => s.Data;
        readonly Dictionary<string, double> readyAt = new Dictionary<string, double>();
        double attackBuffUntil = -1, guardBuffUntil = -1;
        float attackBuff, guardBuff;

        /// <summary>이 장비에 스킬을 몇 칸 새길 수 있나.</summary>
        public static int SlotsOf(ItemDef d) =>
            d == null ? 0 : d.Slot == EquipSlot.Weapon ? (d.Tier >= 2 ? 2 : 1) : d.Slot == EquipSlot.Offhand && d.Kind == ItemKind.Armor ? 1 : 0;

        public IReadOnlyList<string> On(string itemId) =>
            itemId != null && s.Skills.TryGetValue(itemId, out var l) ? l : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>칸 번호(0·1 무기, 2 방패)에 지금 걸린 스킬. 없으면 null.</summary>
        public GearSkillDef At(int slot)
        {
            string item = s.Equipped.TryGetValue(slot == 2 ? EquipSlot.Offhand : EquipSlot.Weapon, out var id) ? id : null;
            var l = On(item);
            int i = slot == 2 ? 0 : slot;
            return i >= 0 && i < l.Count ? Data.GearSkill(l[i]) : null;
        }

        public static bool Fits(GearSkillDef k, ItemDef item) => k != null && item != null && SlotsOf(item) > 0 && k.Families.Contains(item.Family);

        /// <summary>낀 장비들의 스킬 점수 합 (장비 점수에 더함).</summary>
        public int ScoreOf(string itemId)
        {
            int v = 0;
            foreach (var id in On(itemId)) v += Data.GearSkill(id)?.Score ?? 0;
            return v;
        }

        // ───────────────────────── 새기기
        /// <summary>가방에서 스킬석을 쓰면 새겨질 장비: 낀 무기 먼저, 계열이 안 맞으면 낀 방패.</summary>
        public string TargetFor(string stoneId)
        {
            var k = Data.GearSkill(stoneId);
            if (k == null) return null;
            foreach (var slot in new[] { EquipSlot.Weapon, EquipSlot.Offhand })
                if (s.Equipped.TryGetValue(slot, out var id) && Fits(k, Data.Item(id))) return id;
            return null;
        }

        public bool CanEngrave(string stoneId, string itemId, out string reason)
        {
            reason = null;
            var k = Data.GearSkill(stoneId);
            if (k == null || s.Inventory.Count(stoneId) <= 0) { reason = "스킬석이 없어요"; return false; }
            var item = Data.Item(itemId);
            if (item == null || !Fits(k, item)) { reason = $"{FamilyNames(k)}을(를) 들고 있어야 새길 수 있어요"; return false; }
            if (s.Skills.TryGetValue(itemId, out var had) && had.Contains(stoneId)) { reason = "이미 같은 스킬이 있어요"; return false; }
            if (s.Crafting.NearestStation("rune", s.PlayerPos, Data.Player.StationRange) == null) { reason = "룬 제단 가까이에서 새길 수 있어요"; return false; }
            return true;
        }

        public ActionResult Engrave(string stoneId, string itemId)
        {
            if (!CanEngrave(stoneId, itemId, out var why)) return ActionResult.Fail(why);
            s.Inventory.Remove(stoneId, 1);
            if (!s.Skills.TryGetValue(itemId, out var l)) s.Skills[itemId] = l = new List<string>();
            string lost = null;
            if (l.Count >= SlotsOf(Data.Item(itemId))) { lost = l[0]; l.RemoveAt(0); }
            l.Add(stoneId);
            s.RaiseEquipmentChanged();
            string name = Data.GearSkill(stoneId).Name;
            return new ActionResult { Ok = true, Message = lost != null
                ? $"{s.Upgrade.DisplayName(itemId)} — {name} 새김 ({Data.GearSkill(lost)?.Name} 사라짐)"
                : $"{s.Upgrade.DisplayName(itemId)} — {name} 새김" };
        }

        public ActionResult EngraveAuto(string stoneId) => Engrave(stoneId, TargetFor(stoneId));

        public static string FamilyName(WeaponFamily f) => f switch
        {
            WeaponFamily.Sword => "검", WeaponFamily.Spear => "창", WeaponFamily.Hammer => "망치", WeaponFamily.Bow => "활",
            WeaponFamily.Staff => "지팡이", WeaponFamily.Axe => "도끼", WeaponFamily.Pick => "곡괭이", WeaponFamily.Shield => "방패", _ => "무기",
        };

        public static string FamilyNames(GearSkillDef k)
        {
            var names = new List<string>();
            foreach (var f in k.Families) names.Add(FamilyName(f));
            return string.Join("·", names);
        }

        /// <summary>스킬 설명 한 줄 (가방·툴팁).</summary>
        public static string Describe(GearSkillDef k)
        {
            if (k == null) return "";
            string what = k.Shape switch
            {
                SkillShape.Arc => $"앞 부채꼴 {k.Range:0.#}m에 피해 ×{k.Damage:0.#}",
                SkillShape.Circle => $"둘레 {k.Radius:0.#}m에 피해 ×{k.Damage:0.#}",
                SkillShape.Line => $"앞 {k.Range:0.#}m를 꿰뚫어 피해 ×{k.Damage:0.#}",
                SkillShape.Blast => $"노린 곳 둘레 {k.Radius:0.#}m에 피해 ×{k.Damage:0.#}",
                SkillShape.Volley => $"가까운 적 {k.Count}에게 피해 ×{k.Damage:0.#}씩",
                _ => k.Buff == SkillBuff.Attack ? $"{k.Duration:0}초 동안 공격 +{k.Value:P0}" : $"{k.Duration:0}초 동안 받는 피해 −{k.Value:P0}",
            };
            string st = k.Status switch { StatusEffect.Bleed => " · 출혈", StatusEffect.Stun => " · 기절", StatusEffect.Burn => " · 화상", StatusEffect.Slow => " · 둔화", _ => "" };
            return $"{what}{st} · 기력 {k.Stamina:0} · {k.Cooldown:0}초 ({FamilyNames(k)})";
        }

        // ───────────────────────── 쓰기
        public float CooldownLeft(GearSkillDef k) => k != null && readyAt.TryGetValue(k.Id, out var t) ? (float)Math.Max(0, t - s.Time) : 0;
        public float AttackBuff => s.Time < attackBuffUntil ? attackBuff : 0;
        public float GuardBuff => s.Time < guardBuffUntil ? guardBuff : 0;

        /// <summary>못 쓰는 이유 (쓸 수 있으면 null).</summary>
        public string WhyNot(int slot)
        {
            var k = At(slot);
            if (k == null) return "새긴 스킬이 없어요";
            if (s.Dead) return "";
            if (CooldownLeft(k) > 0) return $"{k.Name} — {CooldownLeft(k):0.#}초 뒤";
            if (s.Stamina.Value < k.Stamina) return "기력이 모자라요";
            return null;
        }

        /// <summary>쓰기 시작: 기력을 쓰고 쿨타임을 건다. 강화(Buff)는 바로 걸린다. 판정은 동작이 닿는 순간 <see cref="Resolve"/>.</summary>
        public GearSkillDef Begin(int slot)
        {
            if (WhyNot(slot) != null) return null;
            var k = At(slot);
            s.Stamina.Spend(k.Stamina);
            readyAt[k.Id] = s.Time + k.Cooldown;
            if (k.Shape == SkillShape.Buff)
            {
                if (k.Buff == SkillBuff.Attack) { attackBuff = k.Value; attackBuffUntil = s.Time + k.Duration; }
                else { guardBuff = k.Value; guardBuffUntil = s.Time + k.Duration; }
                s.RaiseEquipmentChanged();
            }
            return k;
        }

        /// <summary>
        /// 판정: from 에서 facing(길이 1) 쪽으로. target = 노린 적(Blast 의 중심, Volley 의 첫 대상 — 없으면 앞쪽 Range 지점·가까운 순).
        /// 거리는 적 몸 가장자리까지로 잰다.
        /// </summary>
        public List<SkillHit> Resolve(GearSkillDef k, Vec2 from, Vec2 facing, CreatureState target = null)
        {
            var hits = new List<SkillHit>();
            if (k == null || k.Shape == SkillShape.Buff || s.Dead) return hits;
            var picked = new List<CreatureState>();
            Vec2 center = from;
            if (k.Shape == SkillShape.Blast)
                center = target != null && !target.Dead && Vec2.Distance(target.Pos, from) - target.Radius <= k.Range ? target.Pos : from + facing * k.Range;
            foreach (var c in s.Creatures)
            {
                if (c.Dead) continue;
                var to = c.Pos - from;
                float dist = Math.Max(0, to.Length - c.Radius);
                float along = to.X * facing.X + to.Z * facing.Z;
                bool hit = false;
                switch (k.Shape)
                {
                    case SkillShape.Arc:
                        hit = dist <= k.Range && (to.Length < 0.3f || along / to.Length >= Math.Cos(k.Angle * 0.5 * Math.PI / 180.0));
                        break;
                    case SkillShape.Circle:
                        hit = dist <= k.Radius;
                        break;
                    case SkillShape.Line:
                        hit = Vec2.DistanceToSegment(c.Pos, from, from + facing * k.Range) <= k.Radius + c.Radius;
                        break;
                    case SkillShape.Blast:
                        hit = Vec2.Distance(c.Pos, center) - c.Radius <= k.Radius;
                        break;
                    case SkillShape.Volley:
                        hit = dist <= k.Range;
                        break;
                }
                if (hit) picked.Add(c);
            }
            if (k.Shape == SkillShape.Volley)
            {
                picked.Sort((a, b) => (a == target ? -1f : Vec2.Distance(a.Pos, from)).CompareTo(b == target ? -1f : Vec2.Distance(b.Pos, from)));
                if (picked.Count > k.Count) picked.RemoveRange(k.Count, picked.Count - k.Count);
            }
            var info = new HitInfo { Mult = k.Damage, Knock = k.Knock, Status = k.Status, Chance = k.Status != StatusEffect.None ? 1f : 0f, Player = true };
            foreach (var c in picked)
            {
                var r = s.Combat.HitCreature(c, s.Gear.AttackDamage, info);
                if (r.Ok) hits.Add(new SkillHit { Creature = c, Result = r });
            }
            return hits;
        }

        internal void Reset() { readyAt.Clear(); attackBuffUntil = guardBuffUntil = -1; }
    }
}
