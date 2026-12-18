using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>
    /// 지역 (M8): 마을의 출정 문 → 사냥터, 사냥터의 화톳불 → 마을. 한 번에 한 지역만 메모리에 둔다.
    /// 실제로 맵을 바꾸는 일은 화면 쪽(GameApp.Travel)이 하고, 여기는 갈 수 있는지·어디서 떠나는지·우두머리 기록만 본다.
    /// </summary>
    public sealed class RegionSystem
    {
        public const string Gate = "expedition_gate";
        public const string Door = "grave_door";
        /// <summary>던전 보스를 잡고 보상 상자가 나왔음.</summary>
        public bool DungeonCleared { get; private set; }
        public DungeonLayout Layout => s.Island.Dungeon;
        readonly GameState s;
        internal RegionSystem(GameState state) => s = state;

        public IReadOnlyList<RegionDef> All => s.Data.Regions;
        public RegionDef Current => s.Region;

        public bool Unlocked(RegionDef r) => r.Unlock == null || s.Bosses.Contains(r.Unlock);

        /// <summary>출발 자리: 마을은 출정 문, 사냥터는 화톳불 곁.</summary>
        public Building Departure(Vec2 p)
        {
            float range = s.Data.Player.StationRange + 0.8f;
            string type = s.InVillage ? Gate : "campfire";
            Building best = null;
            float bestD = range;
            foreach (var b in s.Buildings.Values)
            {
                if (b.Type != type) continue;
                float d = Vec2.Distance(p, b.Center);
                if (d <= bestD) { bestD = d; best = b; }
            }
            return best;
        }

        public bool AtDeparture => Departure(s.PlayerPos) != null;

        public bool CanTravel(string id, out string reason)
        {
            reason = null;
            var r = s.Data.Region(id);
            if (r == null) { reason = "없는 지역이에요"; return false; }
            if (r.Id == Current.Id) { reason = "지금 여기예요"; return false; }
            if (s.Dead) { reason = "쓰러진 상태예요"; return false; }
            if (!Unlocked(r)) { reason = $"{s.Data.Creature(r.Unlock)?.Name ?? r.Unlock}을(를) 잡으면 열려요"; return false; }
            if (!r.IsVillage && !Current.IsVillage) { reason = "마을을 거쳐서 가요"; return false; }
            if (!AtDeparture) { reason = s.InVillage ? "출정 문 앞에서 떠나요" : "화톳불 곁에서 돌아가요"; return false; }
            return true;
        }

        /// <summary>정예·우두머리를 잡으면 기록하고, 그걸로 새 지역이 열리면 알린다.</summary>
        internal void OnKilled(CreatureDef d)
        {
            if (d.Rank == CreatureRank.Normal || !s.Bosses.Add(d.Species)) return;
            foreach (var r in All)
                if (r.Unlock == d.Species) s.Say($"새 지역이 열렸어요: {r.Name} (마을 출정 문)");
        }

        /// <summary>마을에 출정 문이 없으면(새 게임·M8 전 저장) 모닥불 곁에 세운다.</summary>
        public void EnsureGate()
        {
            if (!s.InVillage || s.Data.Building(Gate) == null) return;
            foreach (var b in s.Buildings.Values) if (b.Type == Gate) return;
            var c = s.Island.Field.Camp;
            int cx = (int)Math.Floor(c.X), cz = (int)Math.Floor(c.Z);
            foreach (var (dx, dz) in new[] { (5, 3), (5, 2), (4, 4), (6, 1), (-5, 3), (5, -3), (3, 5), (-4, 4) })
            {
                int x = cx + dx, z = cz + dz;
                if (!s.Map.InBounds(x, z) || s.Map.GroundAt(x, z) == Ground.Water || s.Map.OccupantAt(x, z) != 0) continue;
                s.Construction.AddBuilding(Gate, x, z, 0);
                return;
            }
            var (fx, fz) = s.Map.NearestFree(cx + 5, cz + 3);
            s.Construction.AddBuilding(Gate, fx, fz, 0);
        }

        /// <summary>이 지역에 사는 짐승 종 (선택 창용).</summary>
        public List<string> Species(RegionDef r)
        {
            var list = new List<string>();
            foreach (var h in r.Herds) if (!list.Contains(h.Species)) list.Add(h.Species);
            foreach (var p in r.Pool) if (!list.Contains(p)) list.Add(p);
            if (r.Boss != null && !list.Contains(r.Boss)) list.Add(r.Boss);
            return list;
        }

        // ───────────────────────── 던전 (M10)

        /// <summary>던전을 처음 만들 때: 쉼터 화톳불, 보물 상자, 전투방 출구 문.</summary>
        internal void SetupDungeon()
        {
            var L = Layout;
            if (L == null) return;
            foreach (var room in L.Rooms)
            {
                int cx = (int)Math.Floor(room.Center.X), cz = (int)Math.Floor(room.Center.Z);
                if (room.Kind == RoomKind.Rest) Place("campfire", cx, cz);
                if (room.Kind == RoomKind.Treasure) FillChest(Place("storage_chest", cx, cz), s.Region.Treasure);
                if (room.Kind == RoomKind.Battle && room.DoorX >= 0)
                    for (int dz = -3; dz <= 3; dz++)
                    {
                        int z = room.DoorZ + dz;
                        if (s.Map.GroundAt(room.DoorX, z) == Ground.Water || s.Map.OccupantAt(room.DoorX, z) != 0) continue;
                        s.Construction.AddBuilding(Door, room.DoorX, z, dz == 0 ? 1 : 0);   // 방향 1 = 문 모델이 서는 가운데 칸, 0 = 옆 돌벽
                    }
            }
        }

        Building Place(string type, int x, int z)
        {
            var (fx, fz) = s.Map.NearestFree(x, z);
            return s.Construction.AddBuilding(type, fx, fz, 0);
        }

        void FillChest(Building chest, List<DropDef> loot)
        {
            if (chest?.Storage == null) return;
            foreach (var d in loot)
            {
                if (d.Chance < 1f && s.Rng.NextDouble() > d.Chance) continue;
                int n = d.Min + s.Rng.Next(Math.Max(1, d.Max - d.Min + 1));
                var item = s.Resolve(d.Item);
                if (n > 0 && item != null) chest.Storage.Add(item, n);
            }
        }

        /// <summary>방의 적을 다 잡았나 (적이 없던 방은 true).</summary>
        public bool RoomCleared(int room)
        {
            foreach (var c in s.Creatures) if (c.Spawn.Room == room && !c.Dead) return false;
            return true;
        }

        /// <summary>매 프레임: 다 잡은 전투방의 문을 열고, 보스를 잡으면 보상 상자와 돌아갈 화톳불을 놓는다.</summary>
        internal void TickDungeon()
        {
            var L = Layout;
            if (L == null) return;
            foreach (var room in L.Rooms)
            {
                if (room.Kind != RoomKind.Battle || room.DoorX < 0 || !RoomCleared(room.Index)) continue;
                bool opened = false;
                foreach (var b in new List<Building>(s.Buildings.Values))
                    if (b.Type == Door && b.X == room.DoorX && Math.Abs(b.Z - room.DoorZ) <= 3) { s.Construction.RemoveBuilding(b); opened = true; }
                if (opened) s.Say("무덤 문이 열렸어요");
            }
            if (!DungeonCleared)
            {
                var boss = L.Rooms[L.Rooms.Count - 1];
                if (boss.Kind == RoomKind.Boss && RoomCleared(boss.Index) && s.Creatures.Exists(c => c.Spawn.Room == boss.Index))
                {
                    DungeonCleared = true;
                    int cx = (int)Math.Floor(boss.Center.X), cz = (int)Math.Floor(boss.Center.Z);
                    FillChest(Place("storage_chest", cx - 2, cz), s.Region.BossReward);
                    Place("campfire", cx + 2, cz + 2);
                    s.Say($"{s.Region.Name}을(를) 정복했어요 — 보상 상자와 돌아갈 화톳불이 나타났어요");
                }
            }
        }
    }
}

namespace Horango.Core
{
    /// <summary>지역 옮기기 (M8) — 상태만 새로 만들고, 화면은 GameApp 이 새 상태로 다시 짓는다.</summary>
    public static class Expedition
    {
        /// <summary>
        /// <paramref name="from"/> 에서 <paramref name="to"/> 맵으로. 마을을 떠날 때 마을 전체를 <paramref name="village"/> 에 담아 두고,
        /// 마을로 돌아올 땐 그걸 풀어 마을을 되살린 뒤 내 몸(가방·장비·용병…)만 얹는다.
        /// </summary>
        public static GameState Move(GameState from, Island to, ref SaveData village)
        {
            var data = from.Data;
            var carry = SaveData.From(from);
            int level = from.Base.Level;
            if (from.InVillage) village = carry;
            GameState g;
            if (to.Region.IsVillage)
            {
                g = village != null ? village.RestoreWorld(data, to) : GameState.NewGame(data, to);
                if (village == null) g.PlayerPos = to.PlayerSpawn;
                village = null;
            }
            else
            {
                g = GameState.NewGame(data, to);
                g.PlayerPos = to.PlayerSpawn;
                g.VillageLevel = level;
            }
            carry.ApplyPlayer(g, data);
            return g;
        }
    }
}
