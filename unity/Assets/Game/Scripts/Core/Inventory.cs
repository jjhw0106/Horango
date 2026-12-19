using System;
using System.Collections.Generic;

namespace Horango.Core
{
    public sealed class ItemStack
    {
        public string Id;
        public int Count;
        public ItemStack(string id, int count) { Id = id; Count = count; }
    }

    /// <summary>칸 가방. 같은 아이템은 한 칸에 최대 Stack 개까지 겹친다.</summary>
    public sealed class Inventory
    {
        /// <summary>칸들. 배낭을 메면 <see cref="Resize"/> 로 늘어난다(줄지는 않음) — 배열을 따로 잡아 두지 말 것.</summary>
        public ItemStack[] Slots { get; private set; }
        readonly GameData data;
        public event Action Changed;

        public Inventory(GameData data, int size)
        {
            this.data = data;
            Slots = new ItemStack[size];
        }

        /// <summary>칸 수를 늘린다 (배낭, w20). 지금보다 작거나 같으면 그대로.</summary>
        public void Resize(int size)
        {
            if (size <= Slots.Length) return;
            var grown = new ItemStack[size];
            Array.Copy(Slots, grown, Slots.Length);
            Slots = grown;
            Changed?.Invoke();
        }

        /// <summary>칸 하나를 통째로 꺼낸다 (버리기). 빈 칸이면 null.</summary>
        public ItemStack TakeSlot(int index)
        {
            if (index < 0 || index >= Slots.Length || Slots[index] == null) return null;
            var s = Slots[index];
            Slots[index] = null;
            Changed?.Invoke();
            return s;
        }

        int StackOf(string id) => Math.Max(1, data.Item(id)?.Stack ?? 50);

        public int Count(string id)
        {
            int n = 0;
            foreach (var s in Slots) if (s != null && s.Id == id) n += s.Count;
            return n;
        }

        public bool Has(IReadOnlyDictionary<string, int> needs)
        {
            foreach (var kv in needs) if (Count(kv.Key) < kv.Value) return false;
            return true;
        }

        /// <summary>넣을 수 있는 만큼 넣고, 못 넣은 개수를 돌려준다.</summary>
        public int Add(string id, int count)
        {
            if (count <= 0) return 0;
            int max = StackOf(id);
            for (int i = 0; i < Slots.Length && count > 0; i++)
            {
                var s = Slots[i];
                if (s == null || s.Id != id || s.Count >= max) continue;
                int put = Math.Min(max - s.Count, count);
                s.Count += put;
                count -= put;
            }
            for (int i = 0; i < Slots.Length && count > 0; i++)
            {
                if (Slots[i] != null) continue;
                int put = Math.Min(max, count);
                Slots[i] = new ItemStack(id, put);
                count -= put;
            }
            Changed?.Invoke();
            return count;
        }

        public bool CanAdd(string id, int count)
        {
            int max = StackOf(id), room = 0;
            foreach (var s in Slots)
            {
                if (s == null) room += max;
                else if (s.Id == id) room += max - s.Count;
                if (room >= count) return true;
            }
            return room >= count;
        }

        public bool Remove(string id, int count)
        {
            if (Count(id) < count) return false;
            for (int i = Slots.Length - 1; i >= 0 && count > 0; i--)
            {
                var s = Slots[i];
                if (s == null || s.Id != id) continue;
                int take = Math.Min(s.Count, count);
                s.Count -= take;
                count -= take;
                if (s.Count == 0) Slots[i] = null;
            }
            Changed?.Invoke();
            return true;
        }

        public void RemoveAll(IReadOnlyDictionary<string, int> needs)
        {
            foreach (var kv in needs) Remove(kv.Key, kv.Value);
        }

        public void Clear()
        {
            for (int i = 0; i < Slots.Length; i++) Slots[i] = null;
            Changed?.Invoke();
        }

        /// <summary>칸 하나를 통째로 다른 가방으로 옮긴다 (넘치는 건 남김).</summary>
        public void MoveSlotTo(int index, Inventory other)
        {
            var s = Slots[index];
            if (s == null) return;
            int left = other.Add(s.Id, s.Count);
            if (left == 0) Slots[index] = null; else s.Count = left;
            Changed?.Invoke();
        }

        /// <summary>
        /// 모두 넣기: 가방의 모든 칸을 다른 가방(상자)으로 옮긴다. 같은 종류는 상자에 있던 칸에 먼저 합쳐진다.
        /// 넘치는 것은 남긴다. 옮긴 개수를 돌려준다.
        /// </summary>
        public int MoveAllTo(Inventory other)
        {
            int moved = 0;
            for (int i = 0; i < Slots.Length; i++)
            {
                var s = Slots[i];
                if (s == null) continue;
                int left = other.Add(s.Id, s.Count);
                moved += s.Count - left;
                if (left == 0) Slots[i] = null; else s.Count = left;
            }
            Changed?.Invoke();
            return moved;
        }

        /// <summary>
        /// 정리: 같은 종류를 합치고 탭 순서(장비 → 재료 → 식량) → 종류 → 단계 → 표 순서로 앞에서부터 채운다.
        /// </summary>
        public void Sort()
        {
            var totals = new Dictionary<string, int>();
            foreach (var s in Slots)
                if (s != null) totals[s.Id] = (totals.TryGetValue(s.Id, out var n) ? n : 0) + s.Count;
            var ids = new List<string>(totals.Keys);
            ids.Sort((a, b) => SortKey(a).CompareTo(SortKey(b)));
            for (int i = 0; i < Slots.Length; i++) Slots[i] = null;
            int at = 0;
            foreach (var id in ids)
            {
                int left = totals[id], max = StackOf(id);
                while (left > 0 && at < Slots.Length)
                {
                    int put = Math.Min(max, left);
                    Slots[at++] = new ItemStack(id, put);
                    left -= put;
                }
            }
            Changed?.Invoke();
        }

        (int tab, int kind, int tier, int order) SortKey(string id)
        {
            var d = data.Item(id);
            if (d == null) return (9, 9, 0, int.MaxValue);
            int kind = d.Kind switch
            {
                ItemKind.Weapon => 0, ItemKind.Tool => 1, ItemKind.Armor => 2,
                ItemKind.Resource => 3, ItemKind.Building => 4, ItemKind.Food => 5, _ => 6,
            };
            return ((int)d.Tab, kind, d.Tier, data.OrderOf(id));
        }

        /// <summary>이 탭에 보일 칸 번호들 (전체 탭이면 모든 칸, 빈 칸 포함).</summary>
        public List<int> SlotsIn(ItemTab tab)
        {
            var list = new List<int>();
            for (int i = 0; i < Slots.Length; i++)
            {
                if (tab == ItemTab.All) { list.Add(i); continue; }
                var s = Slots[i];
                if (s != null && data.Item(s.Id)?.Tab == tab) list.Add(i);
            }
            return list;
        }

        public IEnumerable<ItemStack> All()
        {
            foreach (var s in Slots) if (s != null) yield return s;
        }

        public void NotifyChanged() => Changed?.Invoke();
    }
}
