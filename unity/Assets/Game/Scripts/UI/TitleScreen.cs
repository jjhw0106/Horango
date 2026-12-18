using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 타이틀 화면: 게임 이름 + 이어하기(저장에서 이어 시작했을 때만) · 새 게임 · 설정 · 끝내기.
    /// 배경은 실제 게임 장면 — 이미 지어 둔 마을을 멈춘 채 어두운 막 너머로 카메라만 천천히 돌린다(<see cref="GameMenus.ShowTitle"/>).
    /// 저장이 있는데 [새 게임]을 고르면 "지금 저장을 지울까요?"를 묻는다.
    /// </summary>
    public static class TitleScreen
    {
        public static MenuScreen Build(GameMenus m)
        {
            var s = m.NewScreen("Title", 400, 460, panel: false);
            var name = s.AddText("Horango", s.Touch ? 112 : 104, s.Touch ? 136 : 128, UiKit.Gold, true);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            var sh = name.GetComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.75f);
            sh.effectDistance = new Vector2(3, -4);
            var sub = s.AddText("변경 땅의 화톳불 곁에서", s.Touch ? 24 : 20, s.Touch ? 36 : 30, new Color(0.92f, 0.86f, 0.74f));
            sub.horizontalOverflow = HorizontalWrapMode.Overflow;
            bool hasSave = m.App.LoadedSave;
            // 가운데 서 있는 캐릭터·화톳불을 가리지 않게: 가로 화면은 왼쪽에 몰고, 세로 화면은 이름은 위·단추는 아래로 벌린다
            if (m.Tall)
            {
                int n = hasSave ? 4 : 3;
                float rest = s.Pad * 2 + (s.Touch ? 136 + 36 : 128 + 30) + n * (s.Row + s.Gap);
                s.AddSpace(Mathf.Clamp(m.Safe.rect.height * 0.84f - rest, 30, 760));
            }
            else
            {
                s.Anchor = new Vector2(0.27f, 0.5f);
                s.AddSpace(s.Touch ? 26 : 30);
            }
            if (hasSave) s.AddButton("continue", "이어하기", m.Resume);
            s.AddButton("new", "새 게임", () =>
            {
                if (hasSave) { m.Push(GameMenus.Kind.Confirm); m.Top.Select("no"); }
                else m.Resume();
            });
            s.AddButton("settings", "설정", () => m.Push(GameMenus.Kind.Settings));
            s.AddButton("quit", "끝내기", m.Quit);
            return s.Finish();
        }

        /// <summary>새 게임 확인 (저장이 있을 때).</summary>
        public static MenuScreen BuildConfirm(GameMenus m)
        {
            var s = m.NewScreen("Confirm", 520, 600);
            s.AddHeading("지금 저장을 지울까요?");
            s.AddText("새 게임을 시작하면 지금까지의 저장은 사라지고\n처음부터 다시 시작해요.", s.Touch ? 22 : 18, s.Touch ? 72 : 60, UiKit.Dim);
            s.AddSpace(s.Touch ? 14 : 12);
            s.AddButton("yes", "지우고 새로 시작", m.App.StartNewGame);
            s.AddButton("no", "취소", m.Pop);
            s.Back = m.Pop;
            return s.Finish();
        }
    }
}
