using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>
    /// 게임 판정용 칸 지도 (1칸 = 1m). 바닥 종류·높이는 IslandField에서 칸 가운데를 재서 채우고,
    /// 칸마다 그 위에 선 것(나무·바위·건물)의 번호를 들고 있다 → 이동 충돌·채집·건축 자리 판정에 쓴다.
    /// </summary>
    public sealed class WorldMap
    {
        public readonly int Width, Height;
        public readonly IslandField Field;
        public readonly Ground[] Ground;
        public readonly float[] CellHeight;
        /// <summary>칸 위에 선 것의 번호 (0 = 비어 있음)</summary>
        public readonly int[] Occupant;

        public WorldMap(IslandField field)
        {
            Field = field;
            Width = Height = field.Size;
            Ground = new Ground[Width * Height];
            CellHeight = new float[Width * Height];
            Occupant = new int[Width * Height];
            for (int z = 0; z < Height; z++)
            for (int x = 0; x < Width; x++)
            {
                var s = field.Sample(x + 0.5f, z + 0.5f);
                Ground[z * Width + x] = s.Ground;
                CellHeight[z * Width + x] = s.Height;
            }
        }

        public bool InBounds(int x, int z) => x >= 0 && z >= 0 && x < Width && z < Height;
        public int Index(int x, int z) => z * Width + x;
        public Ground GroundAt(int x, int z) => InBounds(x, z) ? Ground[Index(x, z)] : Core.Ground.Water;
        public int OccupantAt(int x, int z) => InBounds(x, z) ? Occupant[Index(x, z)] : 0;

        /// <summary>못 지나가는 칸: 지도 밖, 물, 무언가 서 있는 칸.</summary>
        public bool IsSolid(int x, int z) => !InBounds(x, z) || Ground[Index(x, z)] == Core.Ground.Water || Occupant[Index(x, z)] != 0;

        public bool IsSolidAt(float x, float z) => IsSolid((int)Math.Floor(x), (int)Math.Floor(z));

        /// <summary>빈 땅(물 아님, 아무것도 없음)인지.</summary>
        public bool IsFree(int x, int z) => InBounds(x, z) && !IsSolid(x, z);

        public void Occupy(int x, int z, int id) { if (InBounds(x, z)) Occupant[Index(x, z)] = id; }
        public void Clear(int x, int z) { if (InBounds(x, z)) Occupant[Index(x, z)] = 0; }

        /// <summary>start 에서 가장 가까운 빈 칸 (나선형으로 찾음). 없으면 start.</summary>
        public (int x, int z) NearestFree(int sx, int sz, int maxRadius = 12)
        {
            if (IsFree(sx, sz)) return (sx, sz);
            for (int r = 1; r <= maxRadius; r++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dz)) != r) continue;
                if (IsFree(sx + dx, sz + dz)) return (sx + dx, sz + dz);
            }
            return (sx, sz);
        }
    }

    /// <summary>캘 수 있는 것(나무·바위·덤불)이 놓일 자리.</summary>
    public sealed class NodeSpawn
    {
        public int Id;
        public string Kind;      // tree_common, tree_pine, tree_twisted, tree_dead, rock, bush
        public int Variant;      // 같은 종류 안 모양 번호
        public int CellX, CellZ;
        public float X, Z;       // 칸 안에서 조금 흔든 실제 위치
        public float Yaw;
        public float Scale;      // 1 근처
    }

    /// <summary>짐승 무리가 사는 자리.</summary>
    public sealed class CreatureSpawn
    {
        public string Species;   // Velociraptor 등 (모델 이름과 같음)
        public float X, Z;
        public float HomeRadius;
        /// <summary>던전 방 번호 (-1 = 던전 아님). 방의 적을 다 잡으면 그 방 문이 열린다.</summary>
        public int Room = -1;
    }

    public sealed class Island
    {
        public IslandField Field;
        public WorldMap Map;
        /// <summary>이 맵의 지역 (M8).</summary>
        public RegionDef Region = RegionDef.Fallback;
        /// <summary>던전 방 배치 (던전일 때만).</summary>
        public DungeonLayout Dungeon;
        public readonly List<NodeSpawn> Nodes = new List<NodeSpawn>();
        public readonly List<CreatureSpawn> Creatures = new List<CreatureSpawn>();
        public Vec2 PlayerSpawn;
    }
}
