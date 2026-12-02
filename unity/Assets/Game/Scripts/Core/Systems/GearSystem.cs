using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>장비·도구·능력치: 장착·벗기·먹기, 공격력·공격 속도·방어력, 캐는 힘.</summary>
    public sealed class GearSystem
    {
        readonly GameState s;
        internal GearSystem(GameState state) => s = state;

        GameData Data => s.Data;

        public ItemDef EquippedDef(EquipSlot slot) => s.Equipped.TryGetValue(slot, out var id) ? Data.Item(id) : null;

        public int AttackDamage => EquippedDef(EquipSlot.Weapon)?.Damage ?? Data.Player.HandDamage;
        public float AttackSpeed => EquippedDef(EquipSlot.Weapon)?.Speed ?? 1f;

        public int Armor
        {
            get
            {
                int a = 0;
                foreach (var kv in s.Equipped) a += Data.Item(kv.Value)?.Armor ?? 0;
                return a;
            }
        }

        /// <summary>가방에 있는 도구·장착 무기 중 이 종류에서 가장 센 캐는 힘 (없으면 손 = 1).</summary>
        public int ToolPower(ToolType tool, out ItemDef best)
        {
            best = null;
            int power = 1;
            if (tool == ToolType.None) return power;
            var ids = new List<string>();
            foreach (var st in s.Inventory.All()) ids.Add(st.Id);
            ids.AddRange(s.Equipped.Values);
            foreach (var id in ids)
            {
                var d = Data.Item(id);
                if (d != null && d.Tool == tool && d.Power > power) { power = d.Power; best = d; }
            }
            return power;
        }

        public ActionResult Equip(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null || d.Slot == EquipSlot.None) return ActionResult.Fail("장착할 수 없는 물건이에요");
            if (!s.Inventory.Remove(itemId, 1)) return ActionResult.Fail("가방에 없어요");
            if (s.Equipped.TryGetValue(d.Slot, out var old) && old != null) s.Inventory.Add(old, 1);
            s.Equipped[d.Slot] = itemId;
            s.RaiseEquipmentChanged();
            return new ActionResult { Ok = true, Message = d.Name + " 장착" };
        }

        public ActionResult Unequip(EquipSlot slot)
        {
            if (!s.Equipped.TryGetValue(slot, out var id) || id == null) return ActionResult.Fail("빈 칸이에요");
            if (!s.Inventory.CanAdd(id, 1)) return ActionResult.Fail("가방이 가득 찼어요");
            s.Inventory.Add(id, 1);
            s.Equipped.Remove(slot);
            s.RaiseEquipmentChanged();
            return new ActionResult { Ok = true, Message = Data.NameOf(id) + " 벗음" };
        }

        public ActionResult Eat(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null || d.Heal <= 0) return ActionResult.Fail("먹을 수 없어요");
            if (!s.Inventory.Remove(itemId, 1)) return ActionResult.Fail("가방에 없어요");
            s.Hp = Math.Min(s.MaxHp, s.Hp + d.Heal);
            return new ActionResult { Ok = true, Message = $"{d.Name} 먹음 (+{d.Heal})" };
        }

        /// <summary>장비·음식·건물 아이템을 "쓴다" (가방에서 누름).</summary>
        public ActionResult Use(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null) return ActionResult.Fail("?");
            if (d.Heal > 0) return Eat(itemId);
            if (d.Slot != EquipSlot.None) return Equip(itemId);
            return ActionResult.Fail(d.Kind == ItemKind.Building ? "B 키로 건축 모드에서 놓아요" : "재료예요");
        }
    }
}
