using UnityEngine;

namespace Horango.Fx
{
    /// <summary>
    /// 게임 멈춤 (일시정지 메뉴·타이틀 화면). 시간 배율을 0으로 두고, 풀 때 멈추기 전 배율로 되돌린다
    /// (자동 시연은 1.6배로 돌고, 히트스톱 중일 수도 있어서 1로 되돌리지 않는다).
    /// 게임 시계·입력은 GameApp 이 멈춘 동안 건너뛴다.
    /// </summary>
    public static class GamePause
    {
        public static bool Paused { get; private set; }
        static float saved = 1f;

        public static void Set(bool on)
        {
            if (on == Paused) return;
            Paused = on;
            if (on)
            {
                saved = Time.timeScale;
                Time.timeScale = 0f;
            }
            else Time.timeScale = saved;
        }

        // 에디터에서 멈춘 채 플레이를 끄고 다시 켜도 멈춤이 남지 않게
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Paused = false;
            saved = 1f;
        }
    }
}
