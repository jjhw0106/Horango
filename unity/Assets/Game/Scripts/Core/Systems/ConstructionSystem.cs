using System;

namespace Horango.Core
{
    /// <summary>건축: 놓을 수 있는 칸 판정, 짓기·철거, 칸의 건물 찾기.</summary>
    public sealed class ConstructionSystem
    {
        readonly GameState s;
        internal ConstructionSystem(GameState state) => s = state;

        GameData Data => s.Data;
        WorldMap Map => s.Map;

        public bool CanPlace(string type, int x, int z, out string reason)
        {
            reason = null;
            if (Data.Building(type) == null) { reason = "건물이 아니에요"; return false; }
            if (!s.InVillage) { reason = "건물은 마을에서만 지어요"; return false; }
            if (s.Inventory.Count(type) <= 0) { reason = Data.NameOf(type) + "이(가) 없어요"; return false; }
            if (!Map.InBounds(x, z) || Map.GroundAt(x, z) == Ground.Water) { reason = "물 위엔 못 지어요"; return false; }
            if (Map.OccupantAt(x, z) != 0) { reason = "이미 무언가 있어요"; return false; }
            int px = (int)Math.Floor(s.PlayerPos.X), pz = (int)Math.Floor(s.PlayerPos.Z);
            if (Movement.CellTouchesBox(x, z, s.PlayerPos, Movement.PlayerRadius))
            { reason = "서 있는 자리에는 못 지어요"; return false; }
            if (Math.Max(Math.Abs(x - px), Math.Abs(z - pz)) > 3) { reason = "너무 멀어요"; return false; }
            return true;
        }

        public ActionResult Place(string type, int x, int z, int rot)
        {
            if (!CanPlace(type, x, z, out var why)) return ActionResult.Fail(why);
            s.Inventory.Remove(type, 1);
            AddBuilding(type, x, z, rot);
            return new ActionResult { Ok = true, Message = Data.NameOf(type) + " 지음" };
        }

        public Building AddBuilding(string type, int x, int z, int rot, int id = 0)
        {
            var def = Data.Building(type);
            var b = new Building { Id = id != 0 ? id : s.NextBuildingId++, Type = type, X = x, Z = z, Rot = rot & 3 };
            if (id >= s.NextBuildingId) s.NextBuildingId = id + 1;
            if (def != null && def.Storage > 0) b.Storage = new Inventory(Data, def.Storage);
            s.Buildings[b.Id] = b;
            Map.Occupy(x, z, b.Id);
            s.RaiseBuildingAdded(b);
            return b;
        }

        public Building BuildingAt(int x, int z) => s.Buildings.TryGetValue(Map.OccupantAt(x, z), out var b) ? b : null;

        public ActionResult Demolish(int buildingId)
        {
            if (!s.Buildings.TryGetValue(buildingId, out var b)) return ActionResult.Fail("없어요");
            if (b.Type == RegionSystem.Gate) return ActionResult.Fail("출정 문은 옮길 수 없어요");
            if (!s.InVillage) return ActionResult.Fail("마을 밖 건물은 철거할 수 없어요");
            if (b.Storage != null && HasAny(b.Storage)) return ActionResult.Fail("보관함을 먼저 비워 주세요");
            if (!s.Inventory.CanAdd(b.Type, 1)) return ActionResult.Fail("가방이 가득 찼어요");
            s.Inventory.Add(b.Type, 1);
            s.Buildings.Remove(b.Id);
            Map.Clear(b.X, b.Z);
            s.RaiseBuildingRemoved(b);
            return new ActionResult { Ok = true, Message = Data.NameOf(b.Type) + " 철거 (가방으로)" };
        }

        /// <summary>규칙이 건물을 치움 (던전 문 열기 등) — 가방에 넣지 않음.</summary>
        internal void RemoveBuilding(Building b)
        {
            if (!s.Buildings.Remove(b.Id)) return;
            Map.Clear(b.X, b.Z);
            s.RaiseBuildingRemoved(b);
        }

        static bool HasAny(Inventory inv) { foreach (var _ in inv.All()) return true; return false; }
    }
}
