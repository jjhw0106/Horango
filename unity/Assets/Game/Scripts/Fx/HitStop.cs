using UnityEngine;

namespace Horango.Fx
{
    /// <summary>
    /// 히트스톱: 때린 순간 세상을 아주 잠깐(0.05~0.12초) 거의 멈춰 묵직하게 느끼게 한다.
    /// 시간 배율을 낮췄다가 실제 시간으로 재서 되돌린다(겹치면 더 긴 쪽까지). 이 물체가 사라져도 배율은 되돌린다.
    /// </summary>
    public sealed class HitStop : MonoBehaviour
    {
        static HitStop inst;
        float until;
        float saved = -1;

        public static void Freeze(float seconds)
        {
            if (!Application.isPlaying || seconds <= 0 || GamePause.Paused) return;
            if (inst == null) inst = new GameObject("HitStop").AddComponent<HitStop>();
            if (inst.saved < 0)
            {
                inst.saved = Time.timeScale;
                Time.timeScale = inst.saved * 0.05f;
            }
            inst.until = Mathf.Max(inst.until, Time.unscaledTime + seconds);
        }

        void Update()
        {
            if (GamePause.Paused) return;   // 일시정지 중엔 배율을 건드리지 않는다 (풀린 뒤에 되돌림)
            if (saved >= 0 && Time.unscaledTime >= until) Restore();
        }

        void Restore()
        {
            Time.timeScale = saved;
            saved = -1;
        }

        void OnDestroy()
        {
            if (saved >= 0) Restore();
            if (inst == this) inst = null;
        }
    }
}
