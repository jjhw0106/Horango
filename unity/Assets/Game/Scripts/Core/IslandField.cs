using System;

namespace Horango.Core
{
    /// <summary>
    /// 섬의 연속 지형 함수. 어느 좌표(미터)에서든 높이·지역 비중을 계산한다.
    /// 칸(1m) 정보는 칸 가운데에서 이 함수를 재서 만들고, 화면(지형 메시·색)은 더 촘촘히 재서 그린다
    /// → 게임 판정과 보이는 모습이 어긋나지 않으면서 화면에는 칸 모양이 드러나지 않는다.
    /// 좌표: x 동쪽 +, z 북쪽 +. 물 높이 = 0.
    /// </summary>
    public sealed class IslandField
    {
        public readonly int Seed;
        public readonly int Size;
        public readonly Vec2 Center;
        public readonly float Radius;

        // 지역 중심 (설계: 남쪽 야영지·초원 / 서북 숲 / 동쪽 바위 언덕 / 북쪽 잿빛 황무지)
        public readonly Vec2 Camp, Forest, Rocks, Badlands, Pond;
        public const float CampRadius = 7f;

        readonly Vec2[][] paths;
        /// <summary>지역 규칙 (넓이 배율·흑요석 비율) — 마을은 기본값.</summary>
        public readonly RegionDef Region;
        /// <summary>던전이면 방 배치 (바닥 = 방·통로, 밖은 어둠).</summary>
        public readonly DungeonLayout Layout;

        public IslandField(int seed, int size = 112, RegionDef region = null)
        {
            Seed = seed;
            Size = size;
            Region = region ?? RegionDef.Fallback;
            if (Region.Dungeon)
            {
                Layout = DungeonLayout.Make(seed, Math.Max(1, Region.Rooms));
                size = Size = Layout.Size;
            }
            Center = new Vec2(size * 0.5f, size * 0.52f);
            Radius = size * 0.41f;
            Camp = Center + new Vec2(0, -Radius * 0.52f);
            Forest = Center + new Vec2(-Radius * 0.48f, Radius * 0.22f);
            Rocks = Center + new Vec2(Radius * 0.52f, Radius * 0.05f);
            Badlands = Center + new Vec2(Radius * 0.05f, Radius * 0.68f);
            Pond = Center + new Vec2(-Radius * 0.34f, -Radius * 0.36f);
            if (Layout != null) Camp = Layout.Rooms[0].Center;
            paths = new[]
            {
                new[] { Camp, Camp + new Vec2(-8, 9), Forest + new Vec2(6, -6) },
                new[] { Camp, Camp + new Vec2(10, 6), Rocks + new Vec2(-7, -3) },
                new[] { Camp, Center + new Vec2(2, 0), Badlands + new Vec2(0, -7) },
                new[] { Camp, Pond + new Vec2(5, 2) },
            };
        }

        /// <summary>섬 안쪽 정도. 0 근처가 해안선, 음수는 바다.</summary>
        public float Land(float x, float z)
        {
            float dx = (x - Center.X) / Radius, dz = (z - Center.Z) / Radius;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            return 1f - d + Noise.Fbm(x * 0.035f, z * 0.035f, Seed + 1, 4) * 0.24f;
        }

        float Blob(Vec2 c, float r, float x, float z, int salt, float wobble = 0.35f)
        {
            if (r <= 0.01f) return 0;
            float d = Vec2.Distance(c, new Vec2(x, z)) / r;
            float n = Noise.Fbm(x * 0.07f, z * 0.07f, Seed + salt, 3) * wobble;
            return Noise.SmoothStep(0.05f, 0.35f, 1f - d + n);
        }

        public float ForestW(float x, float z) => Blob(Forest, Radius * 0.52f * Region.Forest, x, z, 11);
        public float RockW(float x, float z) => Blob(Rocks, Radius * 0.38f * Region.Rock, x, z, 12);
        public float BadW(float x, float z) => Blob(Badlands, Radius * 0.3f * Region.Bad, x, z, 13);
        public float PondW(float x, float z) => Blob(Pond, 4.6f * Region.Pond, x, z, 14, 0.25f);

        /// <summary>던전 바닥: 방은 잿빛 돌바닥, 통로는 흙길, 그 밖은 깊은 어둠(물 높이 아래 — 못 지나감).</summary>
        FieldSample DungeonSample(float x, float z)
        {
            var s = new FieldSample();
            int f = Layout.FloorAt(x, z, out _);
            if (f == 0) { s.Land = -0.5f; s.Height = -2.6f; s.Ground = Ground.Water; return s; }
            s.Land = 1f;
            s.Height = 0.32f + Noise.Perlin(x * 0.35f, z * 0.35f, Seed + 2) * 0.04f;
            if (f == 2) { s.Path = 1f; s.Ground = Ground.Dirt; }
            else { s.Bad = 1f; s.Ground = Ground.Ash; }
            return s;
        }

        public Vec2 Anchor(string name) => name switch
        {
            "Camp" => Camp, "Forest" => Forest, "Rocks" => Rocks, "Badlands" => Badlands, "Pond" => Pond, _ => Center,
        };

        public float CampW(float x, float z)
        {
            float d = Vec2.Distance(Camp, new Vec2(x, z));
            return 1f - Noise.SmoothStep(CampRadius - 2.5f, CampRadius + 0.5f, d + Noise.Perlin(x * 0.3f, z * 0.3f, Seed + 15) * 0.8f);
        }

        /// <summary>야영지에서 각 지역으로 가는 흙길. 1 = 길 한가운데.</summary>
        public float PathW(float x, float z)
        {
            var p = new Vec2(x, z);
            float best = float.MaxValue;
            foreach (var line in paths)
                for (int i = 0; i + 1 < line.Length; i++)
                    best = Math.Min(best, Vec2.DistanceToSegment(p, line[i], line[i + 1]));
            best += Noise.Perlin(x * 0.18f, z * 0.18f, Seed + 16) * 0.5f;
            return 1f - Noise.SmoothStep(0.55f, 1.5f, best);
        }

        public float Height(float x, float z) => Sample(x, z).Height;
        public Ground GroundAt(float x, float z) => Sample(x, z).Ground;

        /// <summary>한 지점의 높이·지역 비중·바닥 종류를 한 번에 잰다.</summary>
        public FieldSample Sample(float x, float z)
        {
            if (Layout != null) return DungeonSample(x, z);
            var s = new FieldSample
            {
                Land = Land(x, z),
                Forest = ForestW(x, z),
                Rock = RockW(x, z),
                Bad = BadW(x, z),
                Pond = PondW(x, z),
                Camp = CampW(x, z),
                Path = PathW(x, z),
            };
            float h;
            if (s.Land < 0) h = Math.Max(-3f, s.Land * 9f);
            else
            {
                float inland = Noise.SmoothStep(0f, 0.18f, s.Land);
                h = 0.18f + inland * 0.45f + Noise.Fbm(x * 0.05f, z * 0.05f, Seed + 2, 3) * 0.7f * inland;
                h += s.Rock * (1.6f + Noise.Fbm(x * 0.11f, z * 0.11f, Seed + 3, 3) * 1.4f);
                h += s.Bad * 0.6f;
            }
            h += (0.55f - h) * s.Camp;
            h -= s.Path * 0.06f;
            h += (-0.9f - h) * s.Pond;
            s.Height = h;

            if (h < 0.05f) s.Ground = Ground.Water;
            else if (s.Land < 0.075f && s.Pond < 0.05f) s.Ground = Ground.Sand;
            else if (s.Camp > 0.5f || s.Path > 0.5f) s.Ground = Ground.Dirt;
            else if (s.Bad > 0.5f) s.Ground = Ground.Ash;
            else if (s.Rock > 0.5f) s.Ground = Ground.Rock;
            else if (s.Forest > 0.5f) s.Ground = Ground.Forest;
            else s.Ground = Ground.Grass;
            return s;
        }
    }

    public struct FieldSample
    {
        public float Land, Forest, Rock, Bad, Pond, Camp, Path, Height;
        public Ground Ground;
    }

    public enum Ground : byte { Water, Sand, Grass, Forest, Rock, Ash, Dirt }

    /// <summary>엔진 없는 2D 좌표 (x 동쪽, z 북쪽, 단위 미터).</summary>
    public readonly struct Vec2
    {
        public readonly float X, Z;
        public Vec2(float x, float z) { X = x; Z = z; }
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Z + b.Z);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Z - b.Z);
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(a.X * k, a.Z * k);
        public float Length => (float)Math.Sqrt(X * X + Z * Z);
        public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

        public static float DistanceToSegment(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            float len2 = ab.X * ab.X + ab.Z * ab.Z;
            float t = len2 < 1e-6f ? 0 : Math.Clamp(((p.X - a.X) * ab.X + (p.Z - a.Z) * ab.Z) / len2, 0f, 1f);
            return Distance(p, a + ab * t);
        }

        public override string ToString() => $"({X:F2}, {Z:F2})";
    }
}
