using System;
using Horango.Core;
using NUnit.Framework;
using UnityEngine;

namespace Horango.Tests
{
    /// <summary>
    /// Core의 UMath가 유니티 Mathf와 비트 하나까지 같은 값을 내는지.
    /// 공룡 행동 판단을 화면(CreatureView)에서 Core(CreatureBrain)로 옮기면서 Mathf 대신 UMath를 쓰므로,
    /// 이게 같아야 공룡 움직임이 옮기기 전과 똑같다.
    /// </summary>
    public class UMathTests
    {
        static void Same(float expected, float actual, string what)
        {
            if (BitConverter.SingleToInt32Bits(expected) != BitConverter.SingleToInt32Bits(actual))
                Assert.Fail($"{what}: Mathf {expected:R} ≠ UMath {actual:R}");
        }

        [Test]
        public void SameAsMathf()
        {
            Same(Mathf.PI, UMath.PI, "PI");
            Same(Mathf.Deg2Rad, UMath.Deg2Rad, "Deg2Rad");
            Same(Mathf.Rad2Deg, UMath.Rad2Deg, "Rad2Deg");

            var rng = new System.Random(7);
            float R(double span) => (float)((rng.NextDouble() * 2 - 1) * span);
            for (int i = 0; i < 20000; i++)
            {
                float a = R(1080), b = R(1080), m = Math.Abs(R(400)), x = R(30), y = R(30);
                if (i % 7 == 0) b = a + R(2);          // 거의 같은 각도
                if (i % 11 == 0) m = 0;                // 못 움직임
                Same(Mathf.Sin(x), UMath.Sin(x), "Sin");
                Same(Mathf.Cos(x), UMath.Cos(x), "Cos");
                Same(Mathf.Atan2(y, x), UMath.Atan2(y, x), "Atan2");
                Same(Mathf.Atan2(y, x) * Mathf.Rad2Deg, UMath.Atan2(y, x) * UMath.Rad2Deg, "Atan2·Rad2Deg");
                Same(Mathf.Min(x, y), UMath.Min(x, y), "Min");
                Same(Mathf.Max(x, y), UMath.Max(x, y), "Max");
                Same(Mathf.Repeat(a, 360f), UMath.Repeat(a, 360f), "Repeat");
                Same(Mathf.DeltaAngle(a, b), UMath.DeltaAngle(a, b), "DeltaAngle");
                Same(Mathf.MoveTowards(a, b, m), UMath.MoveTowards(a, b, m), "MoveTowards");
                Same(Mathf.MoveTowardsAngle(a, b, m), UMath.MoveTowardsAngle(a, b, m), "MoveTowardsAngle");
                Same(Mathf.MoveTowardsAngle(a, b, m * 0.01f), UMath.MoveTowardsAngle(a, b, m * 0.01f), "MoveTowardsAngle(작은 걸음)");
            }
        }
    }
}
