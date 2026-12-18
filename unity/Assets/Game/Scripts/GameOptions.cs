using System.Collections.Generic;
using Horango.Core;
using Horango.Fx;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Horango
{
    /// <summary>
    /// 설정을 실제 게임에 적용하고 PlayerPrefs에 저장한다 (값과 규칙은 <see cref="GameSettings"/>).
    ///   전체 음량 → AudioListener.volume · 효과음 음량 → Sfx.Volume · 화면 흔들림 → CameraShake.Enabled
    ///   화면 품질 → 해 그림자·카메라 가장자리 처리(지역을 옮기면 해·카메라가 새로 생기므로 GameApp 이 <see cref="ApplyScene"/>을 다시 부른다)
    ///   화면 모드·해상도 → Screen.SetResolution (PC 빌드에서만 — 에디터·배치·휴대폰에선 건드리지 않음)
    /// </summary>
    public static class GameOptions
    {
        sealed class PrefsStore : ISettingsStore
        {
            public bool Has(string key) => PlayerPrefs.HasKey(key);
            public float GetFloat(string key, float fallback) => PlayerPrefs.GetFloat(key, fallback);
            public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);
            public void SetFloat(string key, float value) => PlayerPrefs.SetFloat(key, value);
            public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
            public void Flush() => PlayerPrefs.Save();
        }

        static readonly ISettingsStore prefs = new PrefsStore();
        static Light sun;
        static Camera cam;

        public static GameSettings Current { get; private set; } = new GameSettings();

        /// <summary>창 크기·전체 화면을 실제로 바꿀 수 있는 실행인가 (PC 빌드).</summary>
        public static bool ScreenAdjustable => !Application.isEditor && !Application.isBatchMode && !Application.isMobilePlatform;
        /// <summary>설정 화면에 화면 모드·해상도 줄을 보일까 (휴대폰엔 없음).</summary>
        public static bool ScreenRows => !Application.isMobilePlatform;

        /// <summary>
        /// 켤 때 한 번. useStored 가 false(자동 시연·테스트)면 저장된 값을 읽지 않고 기본값으로 시작한다 — 사용자가 바꿔 둔 설정에 따라 시연 화면이 달라지지 않게.
        /// </summary>
        public static void Load(bool useStored)
        {
            Current = useStored ? GameSettings.Load(prefs) : new GameSettings();
            ApplyAudio();
            CameraShake.Enabled = Current.Shake;
            if (useStored) ApplyScreen();
        }

        /// <summary>새로 만든 해·카메라에 화면 품질을 맞춘다 (GameApp.BuildScene 끝).</summary>
        public static void ApplyScene(Light sunLight, Camera camera)
        {
            sun = sunLight;
            cam = camera;
            ApplyQuality();
        }

        // 바꾼 칸만 적는다 — 기본값으로 시작한 실행(자동 시연)이 다른 칸의 저장 값을 덮어쓰지 않게
        public static void SetMaster(float v) { Current.Master = GameSettings.Clamp01(v, Current.Master); ApplyAudio(); prefs.SetFloat(GameSettings.KeyMaster, Current.Master); prefs.Flush(); }
        public static void SetSfx(float v) { Current.Sfx = GameSettings.Clamp01(v, Current.Sfx); ApplyAudio(); prefs.SetFloat(GameSettings.KeySfx, Current.Sfx); prefs.Flush(); }
        public static void SetQuality(int q)
        {
            Current.Quality = q == GameSettings.QualityLow ? GameSettings.QualityLow : GameSettings.QualityHigh;
            ApplyQuality();
            prefs.SetInt(GameSettings.KeyQuality, Current.Quality);
            prefs.Flush();
        }
        public static void SetShake(bool on)
        {
            Current.Shake = on;
            CameraShake.Enabled = on;
            if (!on) CameraShake.Amount = 0;
            prefs.SetInt(GameSettings.KeyShake, on ? 1 : 0);
            prefs.Flush();
        }

        /// <summary>전체 화면 ↔ 창 모드. 전체 화면은 모니터 크기로, 창 모드는 모니터보다 작은 크기로 돌아온다.</summary>
        public static void SetFullscreen(bool on)
        {
            var (dw, dh) = DisplaySize;
            Current.Fullscreen = on;
            (Current.Width, Current.Height) = on ? (dw, dh) : GameSettings.WindowedDefault(dw, dh);
            ApplyScreen();
            SaveScreen();
        }

        public static void SetResolution(int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            Current.Fullscreen = Fullscreen;
            Current.Width = w;
            Current.Height = h;
            ApplyScreen();
            SaveScreen();
        }

        /// <summary>지금 전체 화면인가 (고른 적이 없으면 실제 창 상태).</summary>
        public static bool Fullscreen => Current.HasScreen ? Current.Fullscreen : Screen.fullScreen;
        /// <summary>지금 해상도 (고른 적이 없으면 실제 화면 크기).</summary>
        public static (int w, int h) Resolution => Current.HasScreen ? (Current.Width, Current.Height) : (Screen.width, Screen.height);
        public static (int w, int h) DisplaySize => (Display.main.systemWidth, Display.main.systemHeight);

        public static List<(int w, int h)> ResolutionChoices()
        {
            var (dw, dh) = DisplaySize;
            var (w, h) = Resolution;
            return GameSettings.ResolutionChoices(dw, dh, w, h);
        }

        static void SaveScreen()
        {
            prefs.SetInt(GameSettings.KeyFullscreen, Current.Fullscreen ? 1 : 0);
            prefs.SetInt(GameSettings.KeyWidth, Current.Width);
            prefs.SetInt(GameSettings.KeyHeight, Current.Height);
            prefs.Flush();
        }

        static void ApplyAudio()
        {
            AudioListener.volume = Current.Master;
            Sfx.Volume = Current.Sfx;
        }

        static void ApplyQuality()
        {
            bool high = Current.Quality != GameSettings.QualityLow;
            if (sun != null) sun.shadows = high ? LightShadows.Soft : LightShadows.None;
            if (cam != null)
            {
                cam.allowMSAA = high;
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderShadows = high;
                data.antialiasing = high ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.FastApproximateAntialiasing;
            }
        }

        static void ApplyScreen()
        {
            if (!Current.HasScreen || !ScreenAdjustable) return;
            var mode = Current.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.width == Current.Width && Screen.height == Current.Height && Screen.fullScreenMode == mode) return;
            Screen.SetResolution(Current.Width, Current.Height, mode);
        }
    }
}
