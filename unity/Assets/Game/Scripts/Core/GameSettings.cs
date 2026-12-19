using System;
using System.Collections.Generic;

namespace Horango.Core
{
    /// <summary>설정 값을 읽고 쓰는 곳 — 게임에선 PlayerPrefs(<c>GameOptions</c>), 테스트에선 <see cref="MemorySettingsStore"/>.</summary>
    public interface ISettingsStore
    {
        bool Has(string key);
        float GetFloat(string key, float fallback);
        int GetInt(string key, int fallback);
        void SetFloat(string key, float value);
        void SetInt(string key, int value);
        /// <summary>디스크에 바로 쓰기.</summary>
        void Flush();
    }

    /// <summary>메모리에만 두는 설정 저장소 (테스트용).</summary>
    public sealed class MemorySettingsStore : ISettingsStore
    {
        public readonly Dictionary<string, float> Floats = new Dictionary<string, float>();
        public readonly Dictionary<string, int> Ints = new Dictionary<string, int>();
        public int Flushes;

        public bool Has(string key) => Floats.ContainsKey(key) || Ints.ContainsKey(key);
        public float GetFloat(string key, float fallback) => Floats.TryGetValue(key, out var v) ? v : fallback;
        public int GetInt(string key, int fallback) => Ints.TryGetValue(key, out var v) ? v : fallback;
        public void SetFloat(string key, float value) => Floats[key] = value;
        public void SetInt(string key, int value) => Ints[key] = value;
        public void Flush() => Flushes++;
    }

    /// <summary>
    /// 설정 화면의 값 한 벌 (전체 음량·효과음 음량·화면 품질·화면 흔들림·화면 모드·해상도)과 그 규칙 — 범위 맞추기, 한 칸씩 올리고 내리기, 읽기·쓰기.
    /// 유니티를 모른다. 실제 적용(소리·그림자·창 크기)은 <c>GameOptions</c>가 한다. 터치 모드는 Hud 가 따로 기억한다(<c>touch_mode</c>).
    /// </summary>
    public sealed class GameSettings
    {
        public const string KeyMaster = "opt_master", KeySfx = "opt_sfx", KeyQuality = "opt_quality", KeyShake = "opt_shake",
            KeyFullscreen = "opt_fullscreen", KeyWidth = "opt_width", KeyHeight = "opt_height";

        public const int QualityLow = 0, QualityHigh = 1;
        /// <summary>음량 한 칸 (10%).</summary>
        public const float VolumeStep = 0.1f;

        /// <summary>전체 음량 0~1.</summary>
        public float Master = 1f;
        /// <summary>효과음 음량 0~1 (기본 0.8 — 설정이 생기기 전 크기 그대로).</summary>
        public float Sfx = 0.8f;
        /// <summary>화면 품질: <see cref="QualityHigh"/>(그림자·부드러운 가장자리) / <see cref="QualityLow"/>(그림자 끔·가벼운 가장자리 처리).</summary>
        public int Quality = QualityHigh;
        /// <summary>맞을 때·잡을 때 화면 흔들림.</summary>
        public bool Shake = true;
        /// <summary>전체 화면인가 (PC). <see cref="HasScreen"/>이 false 면 아직 고른 적 없음.</summary>
        public bool Fullscreen;
        /// <summary>고른 해상도 (PC). 0 = 고른 적 없음 — 창을 건드리지 않는다.</summary>
        public int Width, Height;

        public bool HasScreen => Width > 0 && Height > 0;

        public static GameSettings Load(ISettingsStore s)
        {
            var d = new GameSettings();
            if (s == null) return d;
            return new GameSettings
            {
                Master = Clamp01(s.GetFloat(KeyMaster, d.Master), d.Master),
                Sfx = Clamp01(s.GetFloat(KeySfx, d.Sfx), d.Sfx),
                Quality = s.GetInt(KeyQuality, d.Quality) == QualityLow ? QualityLow : QualityHigh,
                Shake = s.GetInt(KeyShake, 1) != 0,
                Fullscreen = s.GetInt(KeyFullscreen, 0) != 0,
                Width = Math.Max(0, s.GetInt(KeyWidth, 0)),
                Height = Math.Max(0, s.GetInt(KeyHeight, 0)),
            };
        }

        public void Save(ISettingsStore s)
        {
            if (s == null) return;
            s.SetFloat(KeyMaster, Master);
            s.SetFloat(KeySfx, Sfx);
            s.SetInt(KeyQuality, Quality);
            s.SetInt(KeyShake, Shake ? 1 : 0);
            if (HasScreen)
            {
                s.SetInt(KeyFullscreen, Fullscreen ? 1 : 0);
                s.SetInt(KeyWidth, Width);
                s.SetInt(KeyHeight, Height);
            }
            s.Flush();
        }

        /// <summary>0~1로 맞춤. 숫자가 아니면(NaN) fallback.</summary>
        public static float Clamp01(float v, float fallback = 0f)
        {
            if (float.IsNaN(v)) return fallback;
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }

        /// <summary>음량을 한 칸(10%) 올리거나 내린다 — 0~1 안에서, 10% 눈금에 맞춰서.</summary>
        public static float StepVolume(float v, int dir)
        {
            int ticks = (int)Math.Round(Clamp01(v) / VolumeStep) + Math.Sign(dir);
            int max = (int)Math.Round(1f / VolumeStep);
            if (ticks < 0) ticks = 0;
            if (ticks > max) ticks = max;
            return ticks * VolumeStep;
        }

        /// <summary>화면에 적는 퍼센트 (0.7 → 70).</summary>
        public static int Percent(float v) => (int)Math.Round(Clamp01(v) * 100f);

        // ───────────────────────── 해상도 (PC)

        static readonly (int w, int h)[] Common = { (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1440), (3840, 2160) };

        /// <summary>
        /// 고를 수 있는 해상도: 흔한 16:9 크기 중 모니터에 들어가는 것 + 모니터 크기 + 지금 크기 (작은 것부터, 겹치지 않게).
        /// </summary>
        public static List<(int w, int h)> ResolutionChoices(int displayW, int displayH, int currentW = 0, int currentH = 0)
        {
            var list = new List<(int w, int h)>();
            void Add(int w, int h)
            {
                if (w <= 0 || h <= 0 || list.Contains((w, h))) return;
                list.Add((w, h));
            }
            foreach (var (w, h) in Common)
                if (displayW <= 0 || displayH <= 0 || (w <= displayW && h <= displayH)) Add(w, h);
            Add(displayW, displayH);
            Add(currentW, currentH);
            list.Sort((a, b) => a.w != b.w ? a.w.CompareTo(b.w) : a.h.CompareTo(b.h));
            return list;
        }

        /// <summary>목록에서 지금 크기의 다음(dir +1)·이전(-1) 것 — 끝에서 처음으로 돈다. 지금 크기가 목록에 없으면 가장 가까운 것부터.</summary>
        public static (int w, int h) NextResolution(List<(int w, int h)> list, int w, int h, int dir)
        {
            if (list == null || list.Count == 0) return (w, h);
            int at = list.IndexOf((w, h));
            if (at < 0)
            {
                long best = long.MaxValue;
                for (int i = 0; i < list.Count; i++)
                {
                    long d = Math.Abs((long)list[i].w * list[i].h - (long)w * h);
                    if (d < best) { best = d; at = i; }
                }
                return list[at];
            }
            int n = list.Count;
            return list[((at + Math.Sign(dir)) % n + n) % n];
        }

        /// <summary>창 모드로 돌아올 때의 크기: 모니터보다 작은 것 중 가장 큰 흔한 크기 (없으면 가장 작은 것).</summary>
        public static (int w, int h) WindowedDefault(int displayW, int displayH)
        {
            var pick = Common[0];
            foreach (var c in Common)
                if (c.w < displayW && c.h < displayH) pick = c;
            return pick;
        }
    }

    /// <summary>켤 때 규칙.</summary>
    public static class StartRules
    {
        /// <summary>
        /// 타이틀 화면부터 시작하나. 자동 시연(-demo)·하이라이트(-highlight)·배치 실행·저장을 안 쓰는 실행(테스트)·-notitle 은 바로 게임으로.
        /// </summary>
        public static bool ShowTitle(string[] args, bool batchMode, bool useSave)
        {
            if (batchMode || !useSave) return false;
            if (args != null)
                foreach (var a in args)
                    if (a == "-demo" || a == "-highlight" || a == "-notitle") return false;
            return true;
        }
    }
}
