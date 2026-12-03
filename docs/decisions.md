# 결정 기록

| 날짜 | 결정 | 이유 |
|---|---|---|
| 2026-12-01 | 계획서 D1~D6 추천대로 진행 (새 유니티 프로젝트·싱글 먼저·사냥형·고정 섬·쿼터뷰·PC 먼저) | 사용자 "한바퀴 돌려보자" |
| 2026-12-01 | 3D는 CC0 한 계열로 통일: Quaternius 자연 MegaKit + Quaternius 공룡 + KayKit 캐릭터 | 이전 Plaza 화면이 구려 보인 큰 이유가 화풍 섞임(Kenney+Quaternius+기본 도형) |
| 2026-12-01 | 2D(아이콘·UI)는 안티그래비티가 제작 — 사용자의 `game-asset-pipeline` 스킬 + `art/asset_manifest.json` 계약 | 사용자가 에셋은 안티그래비티로 만들 계획. agy(image-generator)는 2D만, 3D 모델은 못 만듦 |
| 2026-12-01 | 콘셉트 아트는 화풍 기준 1장만, 더 주문하지 않음 | 사용자 지적: 게임에 안 쓰이는 "사진자료". 이미지 한도가 5시간에 3장 정도라 게임에 들어가는 것만 주문 |
| 2026-12-01 | 칸(1m)은 판정에만, 화면은 0.5m 높이 메시 + 4px/m 색 텍스처 | 칸이 보이는 체크무늬 바닥이 '구려 보임'의 주원인 |
| 2026-12-01 | Quaternius 자연 에셋은 실제보다 2~4배 커서 장식은 미터 기준 키로 맞춤(풀 0.3~0.5m 등) | 캐릭터(1.9m)보다 풀이 커 보였음 |
| 2026-12-01 | 꼬인 나무·덤불 잎(원래 빨간 단풍 텍스처)은 흰 텍스처 + 초록으로 칠함 | 숲이 빨갛게 보였음 |
| 2026-12-01 | 모닥불 불꽃은 입자 대신 빛나는 저폴리 메시 + 작은 불티 입자 | 에디터 캡처에서 입자가 안 보였고, 저폴리 화풍에도 맞음 |
| 2026-12-01 | Unity Hub가 4.0.2로 자동 업데이트됨 — 라이선스 토큰은 Hub를 띄워 갱신 | 배치 모드가 exit 198(라이선스 없음)로 실패 |
| 2026-12-01 | 게임 규칙 전부(가방·채집·제작·건축·전투·저장)를 `Horango.Core` 순수 C#에, 수치는 `Resources/Data/game_data.json` 한 파일에 | 유니티 없이 테스트, 밸런스는 표만 고침 |
| 2026-12-01 | 채집은 가방 속 가장 좋은 도구를 자동으로 씀(도끼=나무, 곡괭이=바위), 공격은 장착 무기 | 도구 바꿔 들기 조작을 없애 1차 한 바퀴를 단순하게 |
| 2026-12-01 | 쓰러지면 가방은 그대로, 가장 가까운 모닥불 옆에서 부활 | 1차는 벌칙보다 흐름 확인이 목적 (M6에서 재검토) |
| 2026-12-01 | 기지 건물 3D는 일단 Kenney Survival Kit(CC0) + 갈색 보정, 돌 화로는 코드로 | 화풍이 가장 안 맞는 부분 — Blender+agy 저폴리 모델링으로 교체 후보 |
| 2026-12-01 | 숲에서 캐릭터 앞쪽(카메라 쪽) 나무의 잎은 반투명으로 | 잎이 캐릭터를 완전히 가렸음 |
| 2026-12-01 | 실제 게임 확인은 PlayMode 자동 시연(`tools/unity.sh playtest`, DemoDirector) — 창 없이 배치 모드로 한 바퀴 + 사진 | 에디터를 손으로 열지 않고 Update·AI·UI까지 끝까지 확인 |
| 2026-12-02 | 모델 폴더를 묶음(팩)별 `nature/dinos/chars/gear/build`에서 쓰임별 `characters/creatures/environment/buildings/equipment/props`로 정리(`git mv`, .meta 같이 옮겨 GUID 유지). 자연은 `trees/rocks/plants/grass/ground`, 같이 쓰는 텍스처는 분류마다 `textures/` 하나에 두고 .gltf 그림 경로를 `../textures/…`로 고침. 술잔은 props로 옮기며 텍스처 한 장 복사 | 나중에 캐릭터·공룡·나무·건물·무기를 갈아 끼울 때 "어디에 넣나"가 바로 보이게. 맨 위 6개 이름은 고정(보드가 씀) |
| 2026-12-02 | 모델 목록 `Resources/Data/model_catalog.json` 하나가 기준 — 코드·데이터는 id로만 부르고 경로·맞출 크기(m)는 목록에만. 크기가 쓰임마다 다른 곳은 코드에 배수만(장식 ±흔들림, 검은 바위 1.07배, 화로 돌 0.28배 등). 경로를 코드에 적거나 없는 id를 쓰면 `ModelCatalogTests`가 실패 | 모델 바꾸기를 "파일 넣기 → 목록 한 항목 고치기 → 점검 한 번"으로. 크기가 코드 여러 곳에 흩어져 있었음 |
| 2026-12-02 | 안 쓰는 모델 32개(기사·장비 6·술잔·돌길·꽃잎·일부 자갈·풀·울타리·모닥불 구덩이)는 지우지 않고 제자리에, 목록에 `used_by: []` + notes `안 씀`으로 표시 (`_unused` 폴더로 옮기지 않음) | 나중에 쓸 후보(장비 모델로 무기 교체 등) — 쓰게 되면 used_by만 채우면 됨 |
| 2026-12-02 | 모델 점검 `tools/unity.sh check-models [--baseline]`: 목록의 모든 모델을 세워 보고 report.md(문제 먼저)·투명 썸네일(`asset_board/thumbs`)·분류별 모아 보기·기준 사진 대비 전/후 그림. 문제가 있으면 exit 1. 썸네일 촬영장(`ModelThumbnails`)은 나중 아이콘 찍기에 다시 쓰게 따로 둠. 모아 보기 그림은 Pillow 파이썬(crawler_venv) | 바꾼 모델이 크기·동작·재질이 맞는지 화면 없이 한 번에 확인 |
| 2026-12-02 | 프로젝트 이름 `PrimalIsle`(원시섬) → **Horango**. 폴더·제품/회사 이름·코드 네임스페이스와 어셈블리(`Horango.*`)·로그 꼬리표 `[horango]`·스킬 이름까지 모두 바꿈, 앱 ID `com.horango.game` | 사용자 지시. 제품 이름이 바뀌어 저장 파일 위치(persistentDataPath)도 바뀜 — 개발 중 저장은 새로 시작 |
| 2026-12-02 | 가방 아이콘: 그림 주문 중단, 3D 모델 촬영 방식도 하지 않음(보류) — 지금처럼 색 칸+글자. agy 규칙(`GEMINI.md`)은 "조사 담당"으로 개정 | 사용자 결정 |
| 2026-12-02 | **PC와 모바일을 함께 노린다** (SPEC D6 변경). 새 조작은 터치로도, UI는 손가락 크기·안전 영역, 모델·장식은 모바일 성능 기준으로 면 수를 아낀다 | 사용자 지시. 지금은 키보드·마우스·패드만, Android/iOS 빌드 모듈 미설치 |
| 2026-12-02 | **작업은 브랜치 폴더 → PR → 사용자 머지**. main 은 직접 고치지 않음. `tools/worktree.sh new/list/done/sync`(폴더 `.claude/worktrees/<이름>`, origin/main 에서 새 브랜치, 유니티 Library는 robocopy로 복사), `tools/pr.py create/edit/list/view/comments/comment/merged`(gh 없이 GitHub REST, 토큰은 `git credential fill`로 받아 출력하지 않음), PR 본문 양식 `.github/pull_request_template.md` | 사용자 지시: "소스코드를 직접 본다는 개념보다는 무슨 작업을 했는지 확인하기 위함이니까 상세하게". PR 머지는 사용자만 |
| 2026-12-02 | 개발 보드 `asset_board/board.json`을 git에서 뺌(.gitignore). 작업 폴더에서도 `boardlib`가 원본 폴더의 board.json을 쓰고, `worktree.sh sync`는 받기 전 `asset_board/backups/sync-board-*.json`으로 백업 → 받은 뒤 복원 | 보드는 사용자와 Claude가 같이 쓰는 살아 있는 메모라 브랜치마다 갈라지면 안 됨 |
| 2026-12-02 | 작업 폴더의 `.git`은 WSL 경로를 가리키는 파일이라 윈도우 GCM이 못 읽음("not a git repository") → push·로그인 조회는 원본 폴더에서(`pr.py`가 알아서) | 직접 겪음. 작업 폴더에서 `git push`를 그냥 치지 말 것 |
| 2026-12-02 | **v0.1.1 구조 정리 (동작 변화 0)** — `GameState`(456줄)는 데이터·알림만 남기고 규칙을 `Core/Systems/`의 Gear·Gathering·Crafting·Construction·Combat·Clock으로, 공룡 행동 판단을 `CreatureView`(화면)에서 Core `CreatureBrain`으로. `PlayerController`(371줄)는 조립만 + `Player/`의 Motor·Interaction·Combat·BuildMode, 연출은 `Fx/`. `Hud`(463줄)는 조립·창구만 + 창별 클래스 7개. 입력은 `GameAction` 행동 단위 + 장치별 `IInputSource` | 보드 w9(사용자 승인). v0.2~0.4(상자 모두 넣기·생산도구·구르기·원거리·Tab 타겟·터치)를 넣을 자리를 먼저 만든다 |
| 2026-12-02 | 공룡 행동을 Core로 옮기며 Mathf 대신 유니티 소스와 같은 식의 `UMath`를 씀 — `UMathTests`가 2만 개 입력에서 Mathf와 비트 단위로 같은지 확인. 시간 비교는 화면이 넘겨 주는 `Time.time` 그대로 | 옮기기 전과 움직임이 한 치도 달라지지 않게 |
| 2026-12-02 | 자동 시연 사진은 같은 코드끼리도 프레임 타이밍 때문에 동작 장면이 크게 다르다(기준 2회 비교: 사냥 장면 81~87%, 멈춘 장면 0~3.4%). 정리 전후 비교는 **점검 결과 글 + 멈춘 장면 사진**으로 하고, 동작 장면은 눈으로 본다 | 실측. 픽셀 일치를 기준으로 삼을 수 없음 |
| 2026-12-03 | 원화 보관함을 `my-project/ConceptArt`(git 밖)에서 저장소 안 `conceptArt/`로 옮기고 git에 넣음 — 확정 그림·메모·`manifest.json`·참고 자료만, `_inbox`·`drafts/`·`3d/`는 `.gitignore`. 보드 기본 원화 경로 `../conceptArt` | 사용자가 폴더를 옮기고 git 관리를 승인. 지금 33MB이고 확정 그림은 거의 안 바뀌어 일반 git으로 충분(GitHub 백업, 원화→3D→게임이 한 저장소에) — 수백 MB를 넘으면 Git LFS·분리를 다시 검토 |
| 2026-12-03 | 가방 아이콘 36종은 사용자가 제미나이 웹에서 그린다(12-02 보류를 다시 시작) — 규칙 프롬프트 `art/gemini_아이콘_작업규칙.md`, 받은 그림은 `art/_raw/` → Claude가 배경 빼기·256px·`Resources/Icons` | 사용자 결정. 안티그래비티 이미지 한도(약 5시간 3장) 대신 웹 사용, 화풍은 확정 돌도끼 아이콘을 기준 그림으로 |
| 2026-12-03 | 가방 아이콘 원본은 `conceptArt/ui/icons/<id>.png`(사용자가 옮겨 둔 자리, 그대로 씀) → `tools/make_icons.py`가 게임용 256 투명 PNG(`art/final/icons`) → `import_agy_art.py`가 `Resources/Icons`. 제미나이 ✦ 표시는 지우지 않고 **섞임을 거꾸로 풀어** 원래 색을 되살림: 별이 배경 위에만 있는 그림 31장으로 별의 투명도 지도(가장 진한 곳 0.30, 그림 사이 차이 0.02)를 재서 모든 그림에 적용 | 별이 창·망치 자루에 걸친 3장(stone_spear·lava_hammer·obsidian_spear)도 자루 무늬가 그대로 돌아옴. 배경 키는 마젠타 정도(min(R,B)−G) 20~190 사이를 반투명 + 색에서 마젠타를 빼 가장자리 분홍 테두리 0 |
