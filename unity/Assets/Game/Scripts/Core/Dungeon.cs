using System;
using System.Collections.Generic;

namespace Horango.Core
{
    public enum RoomKind { Entrance, Battle, Treasure, Rest, Boss }

    /// <summary>던전 방 하나: 가운데·반폭(미터), 종류, 다음 방으로 가는 통로 칸(문 자리).</summary>
    public sealed class DungeonRoom
    {
        public int Index;
        public RoomKind Kind;
        public Vec2 Center;
        public float HalfW, HalfH;
        /// <summary>다음 방으로 나가는 통로 위 문 칸 (마지막 방은 없음).</summary>
        public int DoorX = -1, DoorZ = -1;
        public bool Contains(Vec2 p, float margin = 0) =>
            Math.Abs(p.X - Center.X) <= HalfW + margin && Math.Abs(p.Z - Center.Z) <= HalfH + margin;
    }

    /// <summary>
    /// 던전 방 배치 (M10): 입구 → 방 N개(전투가 대부분, 보물·쉼터 섞임) → 보스방을 서쪽에서 동쪽으로 잇는다.
    /// 방 크기·위아래 위치·종류가 시드마다 달라서 들어갈 때마다 모양이 바뀐다. 바닥 밖은 어둠(물 높이 아래)이다.
    /// </summary>
    public sealed class DungeonLayout
    {
        public readonly List<DungeonRoom> Rooms = new List<DungeonRoom>();
        public readonly List<(Vec2 a, Vec2 b)> Halls = new List<(Vec2, Vec2)>();
        public const float HallHalf = 1.4f;
        public int Size;

        public static DungeonLayout Make(int seed, int middleRooms)
        {
            var rng = new Random(seed);
            var d = new DungeonLayout();
            int n = middleRooms + 2;
            // 가운데 방 종류: 전투가 대부분, 보물 1·쉼터 1 (방이 4개 이상이면)
            var kinds = new List<RoomKind>();
            for (int i = 0; i < middleRooms; i++) kinds.Add(RoomKind.Battle);
            if (middleRooms >= 3) kinds[1 + rng.Next(middleRooms - 1)] = RoomKind.Treasure;
            if (middleRooms >= 4)
            {
                int rest = middleRooms - 1;
                if (kinds[rest] != RoomKind.Battle) rest--;
                kinds[rest] = RoomKind.Rest;
            }
            float x = 14;
            float zMid = 0;
            for (int i = 0; i < n; i++)
            {
                var kind = i == 0 ? RoomKind.Entrance : i == n - 1 ? RoomKind.Boss : kinds[i - 1];
                float hw = kind == RoomKind.Boss ? 11f : kind == RoomKind.Battle ? 6.5f + (float)rng.NextDouble() * 2.5f : 5f;
                float hh = kind == RoomKind.Boss ? 10f : kind == RoomKind.Battle ? 5.5f + (float)rng.NextDouble() * 2.5f : 4.5f;
                if (i > 0) x += d.Rooms[i - 1].HalfW + 7f + hw;
                float z = (float)(rng.NextDouble() * 2 - 1) * 9f;
                d.Rooms.Add(new DungeonRoom { Index = i, Kind = kind, Center = new Vec2(x, z), HalfW = hw, HalfH = hh });
            }
            d.Size = (int)Math.Ceiling(x + d.Rooms[n - 1].HalfW + 14);
            float zShift = d.Size / 2f;   // 맵 한가운데 줄로
            foreach (var r in d.Rooms) r.Center = new Vec2(r.Center.X, r.Center.Z + zShift);
            for (int i = 0; i + 1 < n; i++)
            {
                var a = d.Rooms[i];
                var b = d.Rooms[i + 1];
                var from = new Vec2(a.Center.X + a.HalfW - 0.5f, a.Center.Z);
                var to = new Vec2(b.Center.X - b.HalfW + 0.5f, b.Center.Z);
                // ㄱ자 통로: 가운데 x 에서 꺾음
                float mx = (from.X + to.X) / 2f;
                d.Halls.Add((from, new Vec2(mx, from.Z)));
                d.Halls.Add((new Vec2(mx, from.Z), new Vec2(mx, to.Z)));
                d.Halls.Add((new Vec2(mx, to.Z), to));
                // 문: 이 방을 나서자마자 통로 위 칸
                a.DoorX = (int)Math.Floor(a.Center.X + a.HalfW + 1.2f);
                a.DoorZ = (int)Math.Floor(a.Center.Z);
            }
            return d;
        }

        /// <summary>바닥이면 1(방)·2(통로), 아니면 0.</summary>
        public int FloorAt(float x, float z, out DungeonRoom room)
        {
            var p = new Vec2(x, z);
            foreach (var r in Rooms) if (r.Contains(p)) { room = r; return 1; }
            room = null;
            foreach (var (a, b) in Halls) if (Vec2.DistanceToSegment(p, a, b) <= HallHalf) return 2;
            return 0;
        }

        public DungeonRoom RoomAt(Vec2 p)
        {
            foreach (var r in Rooms) if (r.Contains(p, 0.5f)) return r;
            return null;
        }
    }
}
