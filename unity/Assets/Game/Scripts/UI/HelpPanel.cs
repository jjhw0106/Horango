using UnityEngine;
using UnityEngine.UI;

namespace Horango.UI
{
    /// <summary>
    /// 조작 안내 (일시정지 메뉴에서 연다). 터치 모드면 화면 버튼 설명, 아니면 키보드·마우스와 게임패드 키 목록.
    /// 키를 바꾸면(Input/KeyboardMouseInput·GamepadInput·TouchControls) 여기도 같이 고친다.
    /// </summary>
    public static class HelpPanel
    {
        static readonly (string what, string how)[] Keys =
        {
            ("이동", "WASD · 방향키"),
            ("달리기", "Shift 길게 누른 채 이동"),
            ("구르기", "Shift 짧게 톡 · Ctrl"),
            ("캐기 · 열기", "E"),
            ("공격", "Space · 마우스 왼쪽"),
            ("막기 (방패)", "F · 마우스 오른쪽"),
            ("장비 스킬", "Q · R  (무기에 새긴 스킬) · G  (방패에 새긴 스킬)"),
            ("타겟", "Tab  (Esc 취소)"),
            ("퀵슬롯", "1 ~ 8  (가방에서 무기·먹을 것을 아래 칸에 끌어다 놓으면 등록)"),
            ("미니맵", "오른쪽 위 — 누르면 넓게 / 가깝게"),
            ("가방 · 제작 · 용병", "I · C · M"),
            ("건축", "B  (짓기 Space · 돌리기 R · 고르기 Q/E · 철거 X)"),
            ("상자에 모두 넣기 · 꺼내기", "Q · 상자 창의 [모두 꺼내기]"),
            ("버리기 · 가방 스크롤", "[버리기] 칸으로 끌기 / 마우스 올리고 Delete · 마우스 휠 / 스크롤 막대"),
            ("저장 · 메뉴", "F5 · Esc"),
            ("화면", "F2 터치 모드 · F3 툰 · F4 카메라 · F6 화면 방식(그림 세상 ↔ 예전)"),
        };

        static readonly (string what, string how)[] Pad =
        {
            ("이동", "왼쪽 스틱  (스틱 누르기: 달리기)"),
            ("공격 · 캐기/열기", "A(아래) · X(왼쪽)"),
            ("구르기 · 막기", "오른쪽 트리거 · 왼쪽 트리거"),
            ("가방 · 제작 · 건축", "Y(위) · Select · 오른쪽 어깨"),
            ("타겟 · 퀵슬롯", "오른쪽 스틱 누르기 · 십자키"),
            ("닫기 · 메뉴", "B(오른쪽) · Start"),
        };

        static readonly (string what, string how)[] Touch =
        {
            ("이동", "왼쪽 아래 아무 데나 대고 끌기  (두 번 톡: 달리기)"),
            ("공격 · 캐기/열기", "오른쪽 아래 큰 버튼"),
            ("구르기 · 막기", "공격 버튼 왼쪽 (막기는 방패를 들었을 때)"),
            ("가방 · 제작 · 건축", "공격 버튼 위"),
            ("용병 · 타겟", "오른쪽 위쪽 작은 버튼"),
            ("장비 스킬", "버튼 무리 바깥 줄의 둥근 스킬 칸 (새긴 스킬이 있을 때)"),
            ("퀵슬롯", "위쪽 칸 누르기 — 가방에서 끌어다 놓아 등록"),
            ("아이템 설명 · 버리기", "칸을 길게 누르기 · [버리기] 칸으로 끌어다 놓기"),
            ("창 닫기 · 메뉴", "오른쪽 위 [닫기] · 줄 세 개 버튼"),
        };

        public static MenuScreen Build(GameMenus m)
        {
            var s = m.NewScreen("Help", 760, 640);
            s.AddHeading("조작 안내");
            if (s.Touch) Table(s, null, Touch);
            else
            {
                Table(s, "키보드 · 마우스", Keys);
                s.AddSpace(10);
                Table(s, "게임패드", Pad);
                s.AddSpace(12);
            }
            s.AddBack(m.Pop);
            return s.Finish();
        }

        /// <summary>두 칸 표: 왼쪽 무엇(금색), 오른쪽 어떻게. 터치(세로 화면에서도 읽히게)는 두 줄로 쌓는다.</summary>
        static void Table(MenuScreen s, string title, (string what, string how)[] rows)
        {
            if (title != null) s.AddText(title, 16, 26, UiKit.Dim, true, TextAnchor.MiddleLeft);
            foreach (var (what, how) in rows)
            {
                if (s.Touch)
                {
                    var t = s.AddText($"<color=#FFD27A><b>{what}</b></color>\n{how}", 21, 56, null, false, TextAnchor.MiddleLeft);
                }
                else
                {
                    var t = s.AddText($"<color=#FFD27A>{what}</color>", 17, 27, null, true, TextAnchor.MiddleLeft);
                    var r = UiKit.Label("How", t.transform, how, 17, TextAnchor.MiddleLeft);
                    r.horizontalOverflow = HorizontalWrapMode.Overflow;
                    r.rectTransform.anchorMin = Vector2.zero;
                    r.rectTransform.anchorMax = Vector2.one;
                    r.rectTransform.offsetMin = new Vector2(200, 0);
                    r.rectTransform.offsetMax = Vector2.zero;
                }
            }
        }
    }
}
