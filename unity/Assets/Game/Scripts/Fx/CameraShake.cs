using UnityEngine;

namespace Horango.Fx
{
    /// <summary>카메라 살짝 흔들기 (맞을 때·잡을 때). 세기는 GameApp이 매 프레임 줄여 가며 카메라에 더한다.</summary>
    public static class CameraShake
    {
        public static float Amount;
        /// <summary>설정의 '화면 흔들림' — 끄면 흔들지 않는다.</summary>
        public static bool Enabled = true;
        public static void Kick(float amount) { if (Enabled) Amount = Mathf.Max(Amount, amount); }
    }
}
