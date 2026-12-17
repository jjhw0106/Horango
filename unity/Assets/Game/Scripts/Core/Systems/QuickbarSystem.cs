using System;

namespace Horango.Core
{
    /// <summary>
    /// 퀵슬롯 1~8 (보드 w13): 칸에는 <b>아이템 종류(id)만</b> 등록한다(바로가기). 물건은 가방에 그대로 있어서
    /// 복제·사라짐이 생길 수 없다. 누를 때마다 그 id 의 지금 종류로 판단한다 —
    /// 먹을 것 = 가방에서 하나 먹기(0개면 회색 칸으로 남음), 무기 = 지금 무기와 바꿔 들기(전 무기는 가방으로).
    /// 같은 칸에 먹을 것·무기가 번갈아 들어와도 칸이 따로 기억하는 상태가 없으니 꼬이지 않는다.
    /// </summary>
    public sealed class QuickbarSystem
    {
        public const int Size = 8;

        readonly GameState s;
        internal QuickbarSystem(GameState state) => s = state;

        string[] Slots => s.Quickbar;

        /// <summary>퀵슬롯에 넣을 수 있는 것: 먹을 것·무기.</summary>
        public static bool CanHold(ItemDef d) => d != null && (d.Heal > 0 || d.Slot == EquipSlot.Weapon);

        public string IdAt(int i) => i >= 0 && i < Size ? Slots[i] : null;

        /// <summary>칸에 보일 개수: 가방에 있는 수 (무기는 손에 든 것도 하나로 셈).</summary>
        public int CountAt(int i)
        {
            var id = IdAt(i);
            if (id == null) return 0;
            int n = s.Inventory.Count(id);
            if (IsHeld(i)) n++;
            return n;
        }

        /// <summary>이 칸의 무기를 지금 손에 들고 있나.</summary>
        public bool IsHeld(int i)
        {
            var id = IdAt(i);
            return id != null && s.Equipped.TryGetValue(EquipSlot.Weapon, out var w) && w == id;
        }

        /// <summary>i 번 칸에 등록. 같은 것이 다른 칸에 있으면 그 칸은 비운다(한 종류는 한 칸).</summary>
        public ActionResult Assign(int i, string itemId)
        {
            if (i < 0 || i >= Size) return ActionResult.Fail("없는 칸이에요");
            var d = s.Data.Item(itemId);
            if (!CanHold(d)) return ActionResult.Fail("퀵슬롯엔 먹을 것·무기만 넣어요");
            for (int k = 0; k < Size; k++) if (Slots[k] == itemId) Slots[k] = null;
            Slots[i] = itemId;
            s.RaiseQuickbarChanged();
            return new ActionResult { Ok = true, Message = $"{i + 1}번 칸 ← {d.Name}" };
        }

        public void Clear(int i)
        {
            if (i < 0 || i >= Size || Slots[i] == null) return;
            Slots[i] = null;
            s.RaiseQuickbarChanged();
        }

        /// <summary>두 칸을 맞바꾼다 (끌어다 놓기).</summary>
        public void Swap(int a, int b)
        {
            if (a < 0 || a >= Size || b < 0 || b >= Size || a == b) return;
            (Slots[a], Slots[b]) = (Slots[b], Slots[a]);
            s.RaiseQuickbarChanged();
        }

        /// <summary>i 번 칸 쓰기: 먹을 것 = 하나 먹기, 무기 = 바꿔 들기.</summary>
        public ActionResult Use(int i)
        {
            var id = IdAt(i);
            if (id == null) return ActionResult.Fail("");
            var d = s.Data.Item(id);
            if (d == null) return ActionResult.Fail("?");
            if (s.Dead) return ActionResult.Fail("");
            if (d.Heal > 0)
            {
                if (s.Inventory.Count(id) <= 0) return ActionResult.Fail(d.Name + "이 다 떨어졌어요");
                return s.Gear.Eat(id);
            }
            if (d.Slot == EquipSlot.Weapon)
            {
                if (IsHeld(i)) return ActionResult.Fail("");
                if (s.Inventory.Count(id) <= 0) return ActionResult.Fail(d.Name + "이 가방에 없어요");
                var r = s.Gear.Equip(id);
                if (r.Ok) r.Message = d.Name + " 들기";
                return r;
            }
            return ActionResult.Fail("쓸 수 없는 칸이에요");
        }
    }
}
