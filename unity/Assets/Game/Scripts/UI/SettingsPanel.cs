using Horango.Core;

namespace Horango.UI
{
    /// <summary>
    /// 설정 화면 (타이틀·일시정지 메뉴에서 연다). 바꾸는 즉시 적용되고 PlayerPrefs에 저장된다 — 값·규칙은 <see cref="GameSettings"/>, 적용은 <see cref="GameOptions"/>.
    ///   전체 음량 · 효과음 음량(10%씩) · 화면 품질(높음/낮음: 그림자·가장자리 처리) · 화면 흔들림
    ///   PC만: 화면 모드(전체 화면/창 모드) · 해상도 · 터치 모드(F2와 같음 — 휴대폰에선 늘 켜져 있어 줄을 숨김)
    /// 배경음은 아직 없어서 줄을 두지 않았다.
    /// </summary>
    public static class SettingsPanel
    {
        public static MenuScreen Build(GameMenus m)
        {
            var s = m.NewScreen("Settings", 580, 640);
            s.AddHeading("설정");
            s.AddOption("master", "전체 음량", () => GameSettings.Percent(GameOptions.Current.Master) + "%",
                dir => GameOptions.SetMaster(GameSettings.StepVolume(GameOptions.Current.Master, dir)), () => GameOptions.Current.Master);
            s.AddOption("sfx", "효과음 음량", () => GameSettings.Percent(GameOptions.Current.Sfx) + "%",
                dir => GameOptions.SetSfx(GameSettings.StepVolume(GameOptions.Current.Sfx, dir)), () => GameOptions.Current.Sfx);
            s.AddOption("quality", "화면 품질", () => GameOptions.Current.Quality == GameSettings.QualityLow ? "낮음" : "높음",
                dir => GameOptions.SetQuality(GameOptions.Current.Quality == GameSettings.QualityLow ? GameSettings.QualityHigh : GameSettings.QualityLow));
            if (GameOptions.ScreenRows)
            {
                s.AddOption("fullscreen", "화면 모드", () => GameOptions.Fullscreen ? "전체 화면" : "창 모드",
                    dir => GameOptions.SetFullscreen(!GameOptions.Fullscreen));
                s.AddOption("resolution", "해상도", () => { var (w, h) = GameOptions.Resolution; return $"{w} × {h}"; },
                    dir =>
                    {
                        var (w, h) = GameOptions.Resolution;
                        var next = GameSettings.NextResolution(GameOptions.ResolutionChoices(), w, h, dir);
                        GameOptions.SetResolution(next.w, next.h);
                    });
                s.AddOption("touch", "터치 모드", () => m.TouchMode ? "켬" : "끔",
                    dir => { var hud = m.App.Hud; if (hud != null) hud.SetTouchMode(!hud.TouchMode, true); });
            }
            s.AddOption("shake", "화면 흔들림", () => GameOptions.Current.Shake ? "켬" : "끔",
                dir => GameOptions.SetShake(!GameOptions.Current.Shake));
            s.AddBack(m.Pop);   // PC: 맨 아래 한 줄 · 터치: 제목 줄 왼쪽
            return s.Finish();
        }
    }
}
