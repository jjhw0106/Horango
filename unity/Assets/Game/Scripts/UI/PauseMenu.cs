namespace Horango.UI
{
    /// <summary>
    /// 일시정지 메뉴: 계속하기 · 설정 · 조작 안내 · 저장 · 타이틀로 · 끝내기. 열려 있는 동안 게임(시간·게임 시계·입력)이 멈춘다.
    /// 여는 법: 다른 창이 없을 때 Esc · 패드 Start · 터치 모드의 ☰ 버튼 (<see cref="GameMenus.OpenPause"/>).
    /// [타이틀로]·[끝내기]는 먼저 저장한다.
    /// </summary>
    public static class PauseMenu
    {
        public static MenuScreen Build(GameMenus m)
        {
            var s = m.NewScreen("Pause", 380, 460);
            s.AddHeading("일시정지");
            s.AddButton("resume", "계속하기", m.Resume);
            s.AddButton("settings", "설정", () => m.Push(GameMenus.Kind.Settings));
            s.AddButton("help", "조작 안내", () => m.Push(GameMenus.Kind.Help));
            s.AddButton("save", () => m.SaveNote ?? "저장", m.SaveNow);
            s.AddButton("title", "타이틀로", m.ToTitle);
            s.AddButton("quit", "끝내기", m.Quit);
            s.Back = m.Resume;
            return s.Finish();
        }
    }
}
