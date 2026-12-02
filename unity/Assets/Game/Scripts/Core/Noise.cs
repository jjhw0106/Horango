using System;

namespace Horango.Core
{
    /// <summary>
    /// 결정적(같은 시드면 항상 같은 값) 잡음. 유니티 없이 돌아가야 해서 직접 구현한다.
    /// </summary>
    public static class Noise
    {
        /// <summary>정수 좌표 → [0,1) 난수.</summary>
        public static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)(seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static float Grad(int ix, int iy, float dx, float dy, int seed)
        {
            double a = Hash01(ix, iy, seed) * Math.PI * 2;
            return (float)(Math.Cos(a) * dx + Math.Sin(a) * dy);
        }

        static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>펄린 잡음, 대략 [-1, 1].</summary>
        public static float Perlin(float x, float y, int seed)
        {
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            float u = Fade(fx), v = Fade(fy);
            float n00 = Grad(x0, y0, fx, fy, seed);
            float n10 = Grad(x0 + 1, y0, fx - 1, fy, seed);
            float n01 = Grad(x0, y0 + 1, fx, fy - 1, seed);
            float n11 = Grad(x0 + 1, y0 + 1, fx - 1, fy - 1, seed);
            return Lerp(Lerp(n00, n10, u), Lerp(n01, n11, u), v) * 1.41421356f;
        }

        /// <summary>여러 겹 펄린 (자연스러운 굴곡), 대략 [-1, 1].</summary>
        public static float Fbm(float x, float y, int seed, int octaves = 4)
        {
            float sum = 0, amp = 1, norm = 0, f = 1;
            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin(x * f, y * f, seed + i * 101) * amp;
                norm += amp;
                amp *= 0.5f;
                f *= 2f;
            }
            return sum / norm;
        }

        public static float SmoothStep(float a, float b, float x)
        {
            float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
            return t * t * (3 - 2 * t);
        }
    }
}
