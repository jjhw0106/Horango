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
            return list;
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
