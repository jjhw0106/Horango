namespace Horango.Input
{
    /// <summary>
    /// 게임 행동 이름. 키보드·마우스·게임패드·터치 화면 버튼이 모두 이 이름으로 들어온다 —
    /// 게임 코드는 어떤 키인지 모르고 행동만 묻는다. 새 행동(구르기·타겟 등)은 여기에 더하고 장치마다 묶는다.
    /// </summary>
    public enum GameAction
    {
        /// <summary>캐기(누르고 있으면 계속)·상자 열기 — E · 패드 서쪽 버튼</summary>
        Interact,
        /// <summary>공격, 건축 모드에서는 짓기 — Space · 왼쪽 클릭 · 패드 남쪽 버튼</summary>
        Attack,
        /// <summary>가방 — I · 패드 북쪽 버튼 (Tab 은 v0.4부터 타겟)</summary>
        Inventory,
        /// <summary>제작 — C · 패드 Select</summary>
        Craft,
        /// <summary>건축 모드 — B · 패드 오른쪽 어깨</summary>
        Build,
        /// <summary>창 닫기·건축 끝 — Esc · 패드 동쪽 버튼</summary>
        Cancel,
        /// <summary>저장 — F5</summary>
        Save,
        /// <summary>새 게임(두 번) — F9</summary>
        NewGame,
        /// <summary>건축: 다음 건물 — E · 휠 아래</summary>
        BuildNext,
        /// <summary>건축: 이전 건물 — Q · 휠 위</summary>
        BuildPrev,
        /// <summary>건축: 돌리기 — R</summary>
        BuildRotate,
        /// <summary>건축: 철거 — X</summary>
        Demolish,
        /// <summary>상자: 가방 물건 모두 넣기 (상자 창이 열려 있을 때) — Q · 패드 왼쪽 어깨</summary>
        DepositAll,
        /// <summary>구르기(누른 방향으로, 잠깐 무적, 기력 씀) — Shift 짧게 눌렀다 떼기 · Ctrl · 패드 오른쪽 트리거 · 터치 [구르기]</summary>
        Roll,
        /// <summary>달리기(누르고 있는 동안, 기력 안 씀) — Shift 길게 누르기 · 패드 왼쪽 스틱 누르기 · 터치 조이스틱 두 번 톡</summary>
        Run,
        /// <summary>터치 모드(화면 조이스틱·버튼) 켜기·끄기 — F2 (터치 화면이 있으면 처음부터 켜짐)</summary>
        TouchMode,
        /// <summary>화면 실험: 툰 셰이더(캐릭터·공룡·무기) 켜기·끄기 — F3</summary>
        ToonLook,
        /// <summary>화면 실험: 카메라 각도·거리 바꾸기(50°·40°·35°) — F4</summary>
        CameraView,
        /// <summary>화면 실험: 화면 방식(지금 화면 ↔ "그림 세상") 바꾸기 — F6. 바닥·조명은 다음에 지역을 세울 때(지역 이동·다시 시작) 바뀐다</summary>
        LookStyle,
        /// <summary>타겟: 화면에 보이는 적을 가까운 순서로 돌아가며 고름 — Tab · 패드 오른쪽 스틱 누르기 · 터치 [타겟] (Esc 취소)</summary>
        Target,
        /// <summary>용병 창 (고용·동행·무기·갑옷 등급) — M · 터치 [용병]</summary>
        Mercs,
        /// <summary>일시정지 메뉴 — Esc(닫을 창·건축·타겟이 없을 때) · 패드 Start · 터치 ☰ 버튼</summary>
        Pause,
        /// <summary>퀵슬롯 1~8 — 숫자 키 1~8 · 패드 십자키(위·오른쪽·아래·왼쪽 = 1~4). 반드시 Quick1~Quick8 순서로 붙여 둘 것 (Quick1 + i 로 씀)</summary>
        Quick1, Quick2, Quick3, Quick4, Quick5, Quick6, Quick7, Quick8,
        /// <summary>방패 막기 (누르는 동안, M9) — 오른쪽 마우스·F / 패드 왼쪽 트리거 / 터치 [막기].</summary>
        Block,
        /// <summary>장비 스킬 (M11a): 무기에 새긴 스킬 1·2, 방패에 새긴 스킬 — Q · R · G / 터치 스킬 버튼. 반드시 Skill1~Skill3 순서로 (Skill1 + i 로 씀)</summary>
        Skill1, Skill2, Skill3,
        /// <summary>버리기 (w20): 가방 창에서 마우스를 올려 둔 칸을 통째로 버림 — Delete. 터치·패드는 버리기 칸으로 끌어다 놓기.</summary>
        Discard,
    }
}
