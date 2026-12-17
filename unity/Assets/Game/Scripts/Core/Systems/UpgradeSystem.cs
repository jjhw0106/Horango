using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>
    /// 장비 강화 (M6): 무기·방어구·생산도구를 +1~+3 으로 올린다. 강화 단계는 **장비 종류(아이템 id)별**로 기록한다
    /// (무기·방어구는 한 칸에 하나라 보통 한 개씩만 가짐 — 같은 것을 또 만들면 같은 단계). +N 은 그 단계의 시설 가까이에서만:
    /// +1 작업대, +2 돌 화로, +3 뼈 모루 — 그래서 기지를 키워야 더 강화할 수 있다. 비용은 game_data.json 의 Upgrade.
    /// </summary>
    public sealed class UpgradeSystem
    {
        readonly GameState s;
        internal UpgradeSystem(GameState state) => s = state;

        GameData Data => s.Data;

        public int LevelOf(string itemId) => itemId != null && s.Upgrades.TryGetValue(itemId, out var l) ? l : 0;

        public static bool CanUpgradeKind(ItemDef d) => d != null && (d.Kind == ItemKind.Weapon || d.Kind == ItemKind.Armor || d.Kind == ItemKind.Tool);

        /// <summary>강화가 붙은 값: 기본 + max(단계, 기본 × 비율 × 단계) (반올림).</summary>
        public int Boost(int baseValue, int level)
        {
            if (level <= 0 || baseValue <= 0) return baseValue;
            return baseValue + Math.Max(level, (int)Math.Round(baseValue * Data.Upgrade.Bonus * level));
        }

        public int DamageOf(ItemDef d) => d == null ? 0 : Boost(d.Damage, LevelOf(d.Id));
        public int ArmorOf(ItemDef d) => d == null ? 0 : Boost(d.Armor, LevelOf(d.Id));

        /// <summary>"돌창 +2" (강화 안 했으면 그냥 이름).</summary>
        public string DisplayName(string itemId)
        {
            int l = LevelOf(itemId);
            var rune = s.Rune.RuneOn(itemId);
            return Data.NameOf(itemId) + (l > 0 ? $" +{l}" : "") + (rune != null ? $" [{Data.NameOf(rune.Id).Replace(" 룬", "")}]" : "");
        }

        /// <summary>다음 단계 비용 (이미 최고 단계면 null).</summary>
        public UpgradeLevelDef NextStep(string itemId) => Data.Upgrade.Step(LevelOf(itemId) + 1);

        /// <summary>끼고 있거나(무기·방어구·생산도구 칸) 가방에 있는지.</summary>
        public bool Owns(string itemId)
        {
            if (itemId == null) return false;
            foreach (var v in s.Equipped.Values) if (v == itemId) return true;
            foreach (var v in s.Tools.Values) if (v == itemId) return true;
            return s.Inventory.Count(itemId) > 0;
        }

        public bool CanUpgrade(string itemId, out string reason)
        {
            reason = null;
            var d = Data.Item(itemId);
            if (!CanUpgradeKind(d)) { reason = "강화할 수 없는 물건이에요"; return false; }
            if (!Owns(itemId)) { reason = "가지고 있지 않아요"; return false; }
            var step = NextStep(itemId);
            if (step == null) { reason = "최고 단계예요"; return false; }
            if (step.Station != null && s.Crafting.NearestStation(step.Station, s.PlayerPos, Data.Player.StationRange) == null)
            {
                reason = $"+{step.Level} 강화는 {s.Crafting.StationName(step.Station)} 가까이에서 할 수 있어요";
                return false;
            }
            if (!s.Inventory.Has(step.In)) { reason = "재료가 모자라요"; return false; }
            return true;
        }

        public ActionResult Upgrade(string itemId)
        {
            if (!CanUpgrade(itemId, out var why)) return ActionResult.Fail(why);
            var d = Data.Item(itemId);
            var step = NextStep(itemId);
            int before = d.Kind == ItemKind.Armor ? ArmorOf(d) : DamageOf(d);
            s.Inventory.RemoveAll(step.In);
            s.Upgrades[itemId] = step.Level;
            int after = d.Kind == ItemKind.Armor ? ArmorOf(d) : DamageOf(d);
            s.RaiseEquipmentChanged();
            string what = d.Kind == ItemKind.Armor ? "방어" : "공격";
            return new ActionResult { Ok = true, Message = $"{DisplayName(itemId)} 강화! {what} {before} → {after}" };
        }

        /// <summary>강화 창에 보일 장비: 무기·머리·몸·방패 칸, 생산도구 칸 순 (빈 칸은 null).</summary>
        public List<(string label, string itemId)> Targets()
        {
            var list = new List<(string, string)>
            {
                ("무기", s.Equipped.TryGetValue(EquipSlot.Weapon, out var w) ? w : null),
                ("머리", s.Equipped.TryGetValue(EquipSlot.Head, out var h) ? h : null),
                ("몸", s.Equipped.TryGetValue(EquipSlot.Body, out var b) ? b : null),
                ("방패", s.Equipped.TryGetValue(EquipSlot.Offhand, out var o) ? o : null),
            };
            foreach (var t in Data.ToolSlots)
                if (Data.Items.Exists(i => i.Kind == ItemKind.Tool && i.Tool == t.Tool))
                    list.Add((t.Name, s.Tools.TryGetValue(t.Tool, out var id) ? id : null));
            return list;
        }
    }
}
