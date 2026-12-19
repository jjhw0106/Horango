using System;

namespace Horango.Core
{
    /// <summary>장비·도구·능력치: 장착·벗기·먹기, 공격력·공격 속도·방어력, 생산도구 칸.</summary>
    public sealed class GearSystem
    {
        readonly GameState s;
        internal GearSystem(GameState state) => s = state;

        GameData Data => s.Data;

        public ItemDef EquippedDef(EquipSlot slot) => s.Equipped.TryGetValue(slot, out var id) ? Data.Item(id) : null;

        /// <summary>공격력 (강화 포함). 무기가 없으면 맨손.</summary>
        public int AttackDamage
        {
            get
            {
                var w = EquippedDef(EquipSlot.Weapon);
                int dmg = w != null ? s.Upgrade.DamageOf(w) : Data.Player.HandDamage;
                float might = s.Rune.Sum(RuneEffect.Might);
                might += s.Skill.AttackBuff;
                return might > 0 ? (int)Math.Round(dmg * (1 + might)) : dmg;
            }
        }
        public float AttackSpeed => EquippedDef(EquipSlot.Weapon)?.Speed ?? 1f;

        /// <summary>공격 사거리(m): 무기에 Range 가 있으면 그것, 없으면 손 거리.</summary>
        public float AttackRange
        {
            get
            {
                var w = EquippedDef(EquipSlot.Weapon);
                return w != null && w.Range > 0 ? w.Range : Data.Player.ReachRange;
            }
        }

        public int Armor
        {
            get
            {
                int a = 0;
                foreach (var kv in s.Equipped) a += s.Upgrade.ArmorOf(Data.Item(kv.Value));
                return a + (int)s.Rune.Sum(RuneEffect.Ward);
            }
        }

        // ───────────────────────── 장비 점수 (레벨 대신)

        /// <summary>이 장비가 지금 강화 단계에서 주는 점수 (무기·방어구만, 도구·재료는 0).</summary>
        public int ScoreOf(ItemDef d) => d == null ? 0 : ScoreAt(d, s.Upgrade.LevelOf(d.Id)) + (s.Rune.RuneOn(d.Id)?.Score ?? 0) + s.Skill.ScoreOf(d.Id);

        /// <summary>이 장비가 강화 <paramref name="level"/> 단계일 때의 점수.</summary>
        public int ScoreAt(ItemDef d, int level)
        {
            if (d == null) return 0;
            var w = Data.GearScore;
            if (d.Kind == ItemKind.Weapon) return (int)Math.Round(s.Upgrade.Boost(d.Damage, level) * d.Speed * w.Weapon);
            if (d.Kind == ItemKind.Armor) return (int)Math.Round(s.Upgrade.Boost(d.Armor, level) * w.Armor);
            return 0;
        }

        /// <summary>캐릭터의 강함: 착용한 무기·방어구 점수의 합.</summary>
        public int Score
        {
            get
            {
                int sum = 0;
                foreach (var kv in s.Equipped) sum += ScoreOf(Data.Item(kv.Value));
                return sum;
            }
        }

        /// <summary>이 장비로 바꿔 끼면 점수가 얼마나 달라지나 (같은 칸의 지금 장비 대비).</summary>
        public int ScoreChangeIfEquipped(ItemDef d)
        {
            if (d == null || d.Slot == EquipSlot.None) return 0;
            if (s.Equipped.TryGetValue(d.Slot, out var cur) && cur == d.Id) return 0;
            return ScoreOf(d) - ScoreOf(EquippedDef(d.Slot));
        }

        // ───────────────────────── 생산도구 칸

        /// <summary>생산도구 칸에 낀 이 종류의 도구 (없으면 null = 맨손).</summary>
        public ItemDef ToolIn(ToolType tool) => tool != ToolType.None && s.Tools.TryGetValue(tool, out var id) ? Data.Item(id) : null;

        /// <summary>도구로 맞는 자원을 칠 때 피해: 도구 공격력(강화 포함) × 배율(기본 4).</summary>
        public int ToolDamage(ItemDef tool) => Math.Max(1, (int)Math.Round(s.Upgrade.DamageOf(tool) * Data.Player.ToolBonus));

        /// <summary>가방의 도구를 생산도구 칸에 낀다 (같은 종류가 있으면 가방으로 돌려보냄).</summary>
        public ActionResult EquipTool(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null || d.Kind != ItemKind.Tool || d.Tool == ToolType.None) return ActionResult.Fail("생산도구가 아니에요");
            if (!s.Inventory.Remove(itemId, 1)) return ActionResult.Fail("가방에 없어요");
            if (s.Tools.TryGetValue(d.Tool, out var old) && old != null) s.Inventory.Add(old, 1);
            s.Tools[d.Tool] = itemId;
            s.RaiseEquipmentChanged();
            return new ActionResult { Ok = true, Message = $"{d.Name} → 생산도구 칸({Data.ToolName(d.Tool)})" };
        }

        public ActionResult UnequipTool(ToolType tool)
        {
            if (!s.Tools.TryGetValue(tool, out var id) || id == null) return ActionResult.Fail("빈 칸이에요");
            if (!s.Inventory.CanAdd(id, 1)) return ActionResult.Fail("가방이 가득 찼어요");
            s.Inventory.Add(id, 1);
            s.Tools.Remove(tool);
            s.RaiseEquipmentChanged();
            return new ActionResult { Ok = true, Message = Data.NameOf(id) + " 뺌" };
        }

        // ───────────────────────── 무기·방어구

        public ActionResult Equip(string itemId)
        {
            var d = Data.Item(itemId);
            if (d != null && d.Kind == ItemKind.Tool) return EquipTool(itemId);
            if (d == null || d.Slot == EquipSlot.None) return ActionResult.Fail("장착할 수 없는 물건이에요");
            if (s.Inventory.Count(itemId) <= 0) return ActionResult.Fail("가방에 없어요");
            // 두 손 무기(활·지팡이)와 방패는 같이 못 든다
            if (d.Slot == EquipSlot.Offhand && EquippedDef(EquipSlot.Weapon)?.TwoHanded == true)
                return ActionResult.Fail(EquippedDef(EquipSlot.Weapon).Name + "은(는) 두 손으로 써서 방패를 못 들어요");
            string shield = null;
            if (d.TwoHanded && s.Equipped.TryGetValue(EquipSlot.Offhand, out shield) && shield != null)
            {
                if (!s.Inventory.CanAdd(shield, 1)) return ActionResult.Fail("가방이 가득 차서 방패를 내려놓을 수 없어요");
            }
            s.Inventory.Remove(itemId, 1);
            if (s.Equipped.TryGetValue(d.Slot, out var old) && old != null) s.Inventory.Add(old, 1);
            if (shield != null) { s.Equipped.Remove(EquipSlot.Offhand); s.Inventory.Add(shield, 1); }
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

        /// <summary>
        /// 배낭 메기 (w20): 가방이 그 배낭의 칸 수로 늘어난다. 배낭은 써서 없어지고 한 번 메면 계속 —
        /// 벗는 일이 없으니 "넘치는 물건을 어디 두나"가 생기지 않는다. 지금 가방보다 작거나 같은 배낭은 못 멘다.
        /// </summary>
        public ActionResult WearBag(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null || d.Kind != ItemKind.Bag || d.BagSlots <= 0) return ActionResult.Fail("배낭이 아니에요");
            int before = s.Inventory.Slots.Length;
            if (d.BagSlots <= before) return ActionResult.Fail($"지금 가방({before}칸)이 더 크거나 같아요");
            if (!s.Inventory.Remove(itemId, 1)) return ActionResult.Fail("가방에 없어요");
            s.Bag = itemId;
            s.Inventory.Resize(d.BagSlots);
            return new ActionResult { Ok = true, Message = $"{d.Name} 멤 — 가방 {before} → {d.BagSlots}칸" };
        }

        /// <summary>가방 칸 하나를 통째로 버린다 (w20). 버린 것은 <see cref="GameState.Trash"/> 에 하나만 남아 되돌릴 수 있다.</summary>
        public ActionResult Discard(int slotIndex)
        {
            var st = s.Inventory.TakeSlot(slotIndex);
            if (st == null) return ActionResult.Fail("");
            s.Trash = st;
            s.Inventory.NotifyChanged();   // 버리기 칸 그림 갱신
            return new ActionResult { Ok = true, Message = $"{Data.NameOf(st.Id)}{(st.Count > 1 ? " ×" + st.Count : "")} 버림 — 버리기 칸을 누르면 되돌려요" };
        }

        /// <summary>마지막에 버린 것을 가방으로 되돌린다. 자리가 모자라면 들어가는 만큼만.</summary>
        public ActionResult RestoreTrash()
        {
            var st = s.Trash;
            if (st == null) return ActionResult.Fail("");
            if (!s.Inventory.CanAdd(st.Id, 1)) return ActionResult.Fail("가방이 가득 찼어요");
            s.Trash = null;
            int left = s.Inventory.Add(st.Id, st.Count);
            if (left > 0) { s.Trash = new ItemStack(st.Id, left); s.Inventory.NotifyChanged(); }
            return new ActionResult { Ok = true, Message = $"{Data.NameOf(st.Id)} 되돌림" + (left > 0 ? $" ({left}개는 자리가 없어 남음)" : "") };
        }

        /// <summary>장비·도구·음식·건물 아이템을 "쓴다" (가방에서 누름).</summary>
        public ActionResult Use(string itemId)
        {
            var d = Data.Item(itemId);
            if (d == null) return ActionResult.Fail("?");
            if (d.Heal > 0) return Eat(itemId);
            if (d.Kind == ItemKind.Tool) return EquipTool(itemId);
            if (d.Kind == ItemKind.Bag) return WearBag(itemId);
            if (d.Kind == ItemKind.Rune) return s.Rune.InscribeAuto(itemId);
            if (d.Kind == ItemKind.SkillStone) return s.Skill.EngraveAuto(itemId);
            if (d.Slot != EquipSlot.None) return Equip(itemId);
            if (d.Kind == ItemKind.Ammo) return ActionResult.Fail("활을 들면 쏠 때 하나씩 써요");
            return ActionResult.Fail(d.Kind == ItemKind.Building ? "B 키로 건축 모드에서 놓아요" : "재료예요");
        }
    }
}
