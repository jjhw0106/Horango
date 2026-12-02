using System;

namespace Horango.Core
{
    /// <summary>
    /// 칸 지도 위 이동. 물리 엔진 없이 몸통(정사각형 반폭 radius)이 막힌 칸에 닿지 않게 움직인다.
    /// 가로·세로를 따로 움직여 벽을 따라 미끄러진다.
    /// </summary>
    public static class Movement
    {
        public const float PlayerRadius = 0.3f;
        public const float PlayerSpeed = 4.6f;

        public static bool Hits(WorldMap map, float x, float z, float r)
        {
            return map.IsSolidAt(x - r, z - r) || map.IsSolidAt(x + r, z - r)
                || map.IsSolidAt(x - r, z + r) || map.IsSolidAt(x + r, z + r);
        }

        public static Vec2 Move(WorldMap map, Vec2 p, float dx, float dz, float r = PlayerRadius)
        {
            float nx = p.X, nz = p.Z;
            if (dx != 0 && !Hits(map, p.X + dx, p.Z, r)) nx = p.X + dx;
            if (dz != 0 && !Hits(map, nx, p.Z + dz, r)) nz = p.Z + dz;
            return new Vec2(nx, nz);
        }

        /// <summary>입력을 길이 1 이하로 (대각선이 더 빠르지 않게), 작은 흔들림은 0.</summary>
        public static Vec2 NormalizeInput(float x, float z)
        {
            float len = (float)Math.Sqrt(x * x + z * z);
            if (len < 0.15f) return new Vec2(0, 0);
            float k = len > 1 ? 1 / len : 1;
            return new Vec2(x * k, z * k);
        }
    }
}
