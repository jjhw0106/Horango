using System;

namespace Horango.Core
{
    /// <summary>
    /// 유니티 <c>Mathf</c>와 똑같은 계산 (Core는 유니티를 모르므로). 공룡 행동을 화면에서 Core로 옮기면서
    /// 결과가 한 치도 달라지지 않게 유니티 소스와 같은 식으로 적었다 — EditMode 테스트가 Mathf와 비교한다.
    /// </summary>
    public static class UMath
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI * 2F / 360F;
        public const float Rad2Deg = 1F / Deg2Rad;

        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Abs(float f) => Math.Abs(f);
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Floor(float f) => (float)Math.Floor(f);
        public static float Sign(float f) => f >= 0F ? 1F : -1F;

        public static float Clamp(float value, float min, float max)
        {
            if (value < min) value = min;
            else if (value > max) value = max;
            return value;
        }

        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0.0f, length);

        public static float DeltaAngle(float current, float target)
        {
            float delta = Repeat(target - current, 360.0F);
            if (delta > 180.0F) delta -= 360.0F;
            return delta;
        }

        public static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Abs(target - current) <= maxDelta) return target;
            return current + Sign(target - current) * maxDelta;
        }

        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float deltaAngle = DeltaAngle(current, target);
            if (-maxDelta < deltaAngle && deltaAngle < maxDelta) return target;
            target = current + deltaAngle;
            return MoveTowards(current, target, maxDelta);
        }
    }
}
