using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>
    /// 룬 (M10b): 무기·방어구(머리·몸·방패)마다 홈 1칸. 룬 제단 가까이에서 룬 1개 + 룬석을 내고 새긴다.
    /// 이미 룬이 있으면 새 룬으로 바뀌고 옛 룬은 사라진다. 효과는 "끼고 있는" 장비의 룬만 더한다.
    /// </summary>
    public sealed class RuneSystem
    {
        public const string Altar = "rune_altar";
        readonly GameState s;
        public RuneSystem(GameState s) { this.s = s; }
        GameData Data => s.Data;
        float mendAcc;

        public RuneDef RuneOn(string itemId) => itemId != null && s.Runes.TryGetValue(itemId, out var r) ? Data.Rune(r) : null;

        /// <summary>낀 장비들의 이 효과 합.</summary>
        public float Sum(RuneEffect e)
        {
            float v = 0;
            foreach (var kv in s.Equipped)
            {
                var r = RuneOn(kv.Value);
                if (r != null && r.Effect == e) v += r.Value;
            }
            return v;
        }

        public static StatusEffect StatusOf(RuneEffect e) => e switch
        {
            RuneEffect.Burn => StatusEffect.Burn,
            RuneEffect.Slow => StatusEffect.Slow,
            RuneEffect.Stun => StatusEffect.Stun,
            RuneEffect.Bleed => StatusEffect.Bleed,
            _ => StatusEffect.None,
        };

        public static bool Fits(RuneDef r, ItemDef item) =>
            r != null && item != null && (r.Slot == RuneSlot.Weapon ? item.Kind == ItemKind.Weapon : item.Kind == ItemKind.Armor);

        /// <summary>룬 설명 한 줄 (가방·툴팁).</summary>
        public static string Describe(RuneDef r) => r == null ? "" : r.Effect switch
        {
            RuneEffect.Burn => $"무기: 맞히면 {r.Value:P0} 확률로 화상",
            RuneEffect.Slow => $"무기: 맞히면 {r.Value:P0} 확률로 둔화",
            RuneEffect.Stun => $"무기: 맞히면 {r.Value:P0} 확률로 기절",
            RuneEffect.Bleed => $"무기: 맞히면 {r.Value:P0} 확률로 출혈",
            RuneEffect.Leech => $"무기: 준 피해의 {r.Value:P0}만큼 체력 회복",
            RuneEffect.Might => $"무기: 공격 +{r.Value:P0}",
            RuneEffect.Thorns => $"방어구: 받은 피해의 {r.Value:P0}를 되돌림",
            RuneEffect.Haste => $"방어구: 이동 속도 +{r.Value:P0}",
            RuneEffect.Ward => $"방어구: 방어 +{r.Value:0}",
            RuneEffect.Vigor => $"방어구: 최대 체력 +{r.Value:0}",
            RuneEffect.Breath => $"방어구: 기력 회복 +{r.Value:P0}",
            RuneEffect.Mend => $"방어구: 초당 체력 {r.Value:0.#} 회복",
            _ => "",
        } + $" · 장비 점수 +{r.Score}";

        /// <summary>가방에서 룬을 쓰면: 맞는 칸의 낀 장비에 (방어구는 룬 없는 것 먼저 — 몸·머리·방패 순).</summary>
        public string TargetFor(string runeId)
        {
            var r = Data.Rune(runeId);
            if (r == null) return null;
            if (r.Slot == RuneSlot.Weapon) return s.Equipped.TryGetValue(EquipSlot.Weapon, out var w) ? w : null;
            string first = null;
            foreach (var slot in new[] { EquipSlot.Body, EquipSlot.Head, EquipSlot.Offhand })
            {
                if (!s.Equipped.TryGetValue(slot, out var id) || Data.Item(id)?.Kind != ItemKind.Armor) continue;
                first ??= id;
                if (RuneOn(id) == null) return id;
            }
            return first;
        }

        public bool CanInscribe(string runeId, string itemId, out string reason)
        {
            reason = null;
            var r = Data.Rune(runeId);
            var item = Data.Item(itemId);
            if (r == null || s.Inventory.Count(runeId) <= 0) { reason = "룬이 없어요"; return false; }
            if (item == null) { reason = r.Slot == RuneSlot.Weapon ? "무기를 먼저 들어요" : "방어구를 먼저 껴요"; return false; }
            if (!Fits(r, item)) { reason = r.Slot == RuneSlot.Weapon ? "무기에만 새길 수 있어요" : "방어구에만 새길 수 있어요"; return false; }
            if (s.Runes.TryGetValue(itemId, out var had) && had == runeId) { reason = "이미 같은 룬이 있어요"; return false; }
            if (s.Crafting.NearestStation("rune", s.PlayerPos, Data.Player.StationRange) == null) { reason = "룬 제단 가까이에서 새길 수 있어요"; return false; }
            if (!s.Inventory.Has(Data.RuneCost)) { reason = "룬석이 모자라요"; return false; }
            return true;
        }

        public ActionResult Inscribe(string runeId, string itemId)
        {
            if (!CanInscribe(runeId, itemId, out var why)) return ActionResult.Fail(why);
            int before = s.Gear.Score;
            s.Inventory.Remove(runeId, 1);
            s.Inventory.RemoveAll(Data.RuneCost);
            s.Runes[itemId] = runeId;
            s.Hp = Math.Min(s.Hp, s.MaxHp);
            s.RaiseEquipmentChanged();
            return new ActionResult { Ok = true, Message = $"{s.Upgrade.DisplayName(itemId)} — {Data.NameOf(runeId)}을 새겼어요 (장비 점수 {before} → {s.Gear.Score})" };
        }

        public ActionResult InscribeAuto(string runeId) => Inscribe(runeId, TargetFor(runeId));

        /// <summary>재생 룬: 1 단위로 모아 회복.</summary>
        internal void Tick(float dt)
        {
            float mend = Sum(RuneEffect.Mend);
            if (mend <= 0 || s.Dead || s.Hp >= s.MaxHp) { mendAcc = 0; return; }
            mendAcc += mend * dt;
            if (mendAcc < 1) return;
            int n = (int)mendAcc;
            mendAcc -= n;
            s.Hp = Math.Min(s.MaxHp, s.Hp + n);
        }
    }
}
