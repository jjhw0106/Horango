using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Horango.Core
{
    /// <summary>저장 파일 내용. 섬 자체는 시드로 다시 만들고, 바뀐 것(가방·건물·캔 자리·쓰러진 짐승)만 담는다.</summary>
    public sealed class SaveData
    {
        /// <summary>2 = 생산도구 칸(Tools) 생김. 1이면 무기 칸에 있던 도구를 생산도구 칸으로 옮긴다.</summary>
        /// <summary>3 = M8 지역 (마을 짐승 표가 바뀌어 그 전 저장의 짐승 번호는 버림).</summary>
        public int Version = 3;
        public int Seed;
        public double Time;
        public float X, Z, Hp;
        public List<SlotSave> Inventory = new List<SlotSave>();
        /// <summary>메고 있는 배낭 id (w20). 예전 저장엔 없음 → 기본 가방.</summary>
        public string Bag;
        public Dictionary<string, string> Equipped = new Dictionary<string, string>();
        public Dictionary<string, string> Tools = new Dictionary<string, string>();
        public List<BuildingSave> Buildings = new List<BuildingSave>();
        public List<TimerSave> DepletedNodes = new List<TimerSave>();
        public List<TimerSave> DeadCreatures = new List<TimerSave>();
        /// <summary>퀵슬롯 1~8 (null = 빈 칸). 예전 저장엔 없음 → 빈 칸.</summary>
        public List<string> Quickbar = new List<string>();
        /// <summary>장비 강화 단계 (아이템 id → 1~3). 예전 저장엔 없음 → 강화 없음.</summary>
        public Dictionary<string, int> Upgrades = new Dictionary<string, int>();
        public Dictionary<string, string> Runes = new Dictionary<string, string>();
        public Dictionary<string, List<string>> Skills = new Dictionary<string, List<string>>();
        /// <summary>용병 (C3) — 고용한 것만.</summary>
        public List<MercSave> Mercs = new List<MercSave>();
        public List<string> Bosses = new List<string>();

        public sealed class SlotSave { public int Slot; public string Id; public int Count; }
        public sealed class BuildingSave { public int Id; public string Type; public int X, Z, Rot; public List<SlotSave> Storage; }
        public sealed class TimerSave { public int Id; public double Left; }
        public sealed class MercSave { public string Id; public bool Following; public int WeaponTier = 1, ArmorTier = 1; public float Hp; public float DownLeft; }

        public string ToJson() => JsonConvert.SerializeObject(this, Formatting.Indented);
        public static SaveData FromJson(string json) => JsonConvert.DeserializeObject<SaveData>(json);

        static List<SlotSave> Slots(Inventory inv)
        {
            var list = new List<SlotSave>();
            for (int i = 0; i < inv.Slots.Length; i++)
                if (inv.Slots[i] != null) list.Add(new SlotSave { Slot = i, Id = inv.Slots[i].Id, Count = inv.Slots[i].Count });
            return list;
        }

        static void Fill(Inventory inv, List<SlotSave> slots, GameData data)
        {
            inv.Clear();
            if (slots == null) return;
            var over = new List<SlotSave>();
            foreach (var s in slots)
            {
                var id = data.CurrentId(s.Id);   // 옛 id(M7 전) → 지금 id
                if (data.Item(id) == null) continue;   // 없어진 아이템은 버림
                if (s.Count <= 0) continue;
                if (s.Slot >= 0 && s.Slot < inv.Slots.Length && inv.Slots[s.Slot] == null) inv.Slots[s.Slot] = new ItemStack(id, s.Count);
                else over.Add(s);   // 칸이 없어졌거나(배낭이 데이터에서 빠짐) 겹침 — 빈 자리에 넣는다
            }
            foreach (var s in over) inv.Add(data.CurrentId(s.Id), s.Count);
            inv.NotifyChanged();
        }

        public static SaveData From(GameState g)
        {
            var s = new SaveData
            {
                Seed = g.Island.Field.Seed,
                Time = g.Time,
                X = g.PlayerPos.X,
                Z = g.PlayerPos.Z,
                Hp = g.Dead ? g.MaxHp : g.Hp,
                Inventory = Slots(g.Inventory),
                Bag = g.Bag,
            };
            s.Quickbar.AddRange(g.Quickbar);
            s.Bosses.AddRange(g.Bosses);
            foreach (var kv in g.Upgrades) s.Upgrades[kv.Key] = kv.Value;
            foreach (var kv in g.Runes) s.Runes[kv.Key] = kv.Value;
            foreach (var kv in g.Skills) s.Skills[kv.Key] = new List<string>(kv.Value);
            foreach (var m in g.Mercs)
                if (m.Hired) s.Mercs.Add(new MercSave { Id = m.Def.Id, Following = m.Following, WeaponTier = m.WeaponTier, ArmorTier = m.ArmorTier, Hp = m.Hp, DownLeft = m.DownLeft });
            foreach (var kv in g.Equipped) s.Equipped[kv.Key.ToString()] = kv.Value;
            foreach (var kv in g.Tools) s.Tools[kv.Key.ToString()] = kv.Value;
            foreach (var b in g.Buildings.Values)
                s.Buildings.Add(new BuildingSave { Id = b.Id, Type = b.Type, X = b.X, Z = b.Z, Rot = b.Rot, Storage = b.Storage != null ? Slots(b.Storage) : null });
            foreach (var n in g.Nodes.Values)
                if (n.Depleted) s.DepletedNodes.Add(new TimerSave { Id = n.Id, Left = Math.Max(0, n.RespawnAt - g.Time) });
            foreach (var c in g.Creatures)
                if (c.Dead) s.DeadCreatures.Add(new TimerSave { Id = c.Index, Left = Math.Max(0, c.RespawnAt - g.Time) });
            return s;
        }

        /// <summary>새로 만든 섬(같은 시드) 위에 저장 내용을 덮어 상태를 되살린다.</summary>
        /// <summary>
        /// 사냥터에서 저장할 때: 내 몸(가방·장비·용병·우두머리 기록)은 지금 것, 맵(건물·캔 자리·위치)은 떠나 온 마을 것.
        /// → 파일은 늘 마을 저장이고, 다시 켜면 마을 출정 문 앞에서 시작한다.
        /// </summary>
        public SaveData WithWorld(SaveData village)
        {
            if (village == null) return this;
            Seed = village.Seed;
            X = village.X;
            Z = village.Z;
            Buildings = village.Buildings;
            DepletedNodes = village.DepletedNodes;
            DeadCreatures = village.DeadCreatures;
            return this;
        }

        public GameState Restore(GameData data, Island island)
        {
            var g = new GameState(data, island) { Time = Time };
            g.PlayerPos = new Vec2(X, Z);
            RestoreWorld(g, data, island);
            ApplyPlayer(g, data);
            return g;
        }

        /// <summary>마을 맵만 (캔 자리·잡은 짐승·건물·출정 문). 위치는 저장된 곳.</summary>
        public GameState RestoreWorld(GameData data, Island island)
        {
            var g = new GameState(data, island) { Time = Time };
            g.PlayerPos = new Vec2(X, Z);
            RestoreWorld(g, data, island);
            return g;
        }

        void RestoreWorld(GameState g, GameData data, Island island)
        {
            foreach (var t in DepletedNodes)
            {
                if (!g.Nodes.TryGetValue(t.Id, out var n)) continue;
                n.Depleted = true;
                n.Hp = 0;
                n.RespawnAt = g.Time + t.Left;
                island.Map.Clear(n.Spawn.CellX, n.Spawn.CellZ);
            }
            if (Version >= 3)
                foreach (var t in DeadCreatures)
                {
                    if (t.Id < 0 || t.Id >= g.Creatures.Count) continue;
                    var c = g.Creatures[t.Id];
                    c.Dead = true;
                    c.Hp = 0;
                    c.RespawnAt = g.Time + t.Left;
                }
            foreach (var b in Buildings)
            {
                if (data.Building(b.Type) == null) continue;
                if (island.Map.OccupantAt(b.X, b.Z) != 0) continue; // 그 자리에 나무가 다시 자랐으면 건너뜀
                var built = g.Construction.AddBuilding(b.Type, b.X, b.Z, b.Rot, b.Id);
                if (built.Storage != null) Fill(built.Storage, b.Storage, data);
            }
            g.Regions.EnsureGate();
        }

        /// <summary>내 몸에 딸린 것 (체력·가방·도구·장비·퀵슬롯·강화·우두머리 기록·용병). 지역을 옮길 때도 이것만 옮긴다.
        /// 용병 동행 인원이 기지 등급을 따르므로 마을 건물(또는 VillageLevel)과 내 위치를 먼저 정해 두고 부른다.</summary>
        public void ApplyPlayer(GameState g, GameData data)
        {
            g.Time = Time;
            g.Hp = Math.Max(1, Math.Min(g.MaxHp, Hp));
            g.Bosses.Clear();
            foreach (var b in Bosses ?? new List<string>()) if (data.Creature(b) != null) g.Bosses.Add(b);
            // 배낭부터 — 가방 칸 수가 정해져야 뒤 칸의 물건이 제자리에 들어간다
            var bag = string.IsNullOrEmpty(Bag) ? null : data.Item(data.CurrentId(Bag));
            g.Bag = bag != null && bag.Kind == ItemKind.Bag ? bag.Id : null;
            if (g.Bag != null) g.Inventory.Resize(bag.BagSlots);
            Fill(g.Inventory, Inventory, data);
            foreach (var kv in Tools ?? new Dictionary<string, string>())
            {
                var d = data.Item(data.CurrentId(kv.Value));
                if (Enum.TryParse<ToolType>(kv.Key, out var tool) && d != null && d.Kind == ItemKind.Tool && d.Tool == tool) g.Tools[tool] = d.Id;
            }
            foreach (var kv in Equipped)
            {
                var d = data.Item(data.CurrentId(kv.Value));
                if (!Enum.TryParse<EquipSlot>(kv.Key, out var slot) || d == null) continue;
                if (d.Slot == slot) { g.Equipped[slot] = d.Id; continue; }
                // 예전 저장(Version 1): 무기 칸에 끼워 둔 도끼·곡괭이 → 생산도구 칸(비었으면) 또는 가방
                if (d.Kind == ItemKind.Tool && !g.Tools.ContainsKey(d.Tool)) g.Tools[d.Tool] = d.Id;
                else g.Inventory.Add(d.Id, 1);
            }
            if (Quickbar != null)
                for (int i = 0; i < Quickbar.Count && i < g.Quickbar.Length; i++)
                {
                    var q = data.CurrentId(Quickbar[i]);
                    if (QuickbarSystem.CanHold(data.Item(q))) g.Quickbar[i] = q;
                }
            foreach (var kv in Runes ?? new Dictionary<string, string>())
            {
                var it = data.CurrentId(kv.Key);
                if (UpgradeSystem.CanUpgradeKind(data.Item(it)) && data.Rune(kv.Value) != null) g.Runes[it] = kv.Value;
            }
            foreach (var kv in Skills ?? new Dictionary<string, List<string>>())
            {
                var it = data.CurrentId(kv.Key);
                int max = GearSkillSystem.SlotsOf(data.Item(it));
                var l = new List<string>();
                foreach (var k in kv.Value ?? new List<string>())
                    if (l.Count < max && !l.Contains(k) && GearSkillSystem.Fits(data.GearSkill(k), data.Item(it))) l.Add(k);
                if (l.Count > 0) g.Skills[it] = l;
            }
            foreach (var kv in Upgrades ?? new Dictionary<string, int>())
            {
                var up = data.CurrentId(kv.Key);
                if (UpgradeSystem.CanUpgradeKind(data.Item(up)) && kv.Value > 0)
                    g.Upgrades[up] = Math.Max(g.Upgrades.TryGetValue(up, out var had) ? had : 0, Math.Min(kv.Value, data.Upgrade.MaxLevel));
            }
            // 용병은 건물 다음에 (동행 인원이 기지 등급을 따름) — 위치는 내 곁
            foreach (var ms in Mercs ?? new List<MercSave>())
            {
                var m = g.Merc.Get(ms.Id);
                if (m == null) continue;
                m.Hired = true;
                m.WeaponTier = Math.Max(1, Math.Min(ms.WeaponTier, data.MercRules.Weapon.Count + 1));
                m.ArmorTier = Math.Max(1, Math.Min(ms.ArmorTier, data.MercRules.Armor.Count + 1));
                m.Hp = Math.Max(1, Math.Min(ms.Hp, g.Merc.MaxHp(m)));
                m.DownLeft = Math.Max(0, ms.DownLeft);
                m.Following = ms.Following && g.Merc.FollowingCount < g.Merc.Slots;
                m.Pos = g.PlayerPos + new Vec2(-1.5f, -1f);
            }
        }
    }
}
