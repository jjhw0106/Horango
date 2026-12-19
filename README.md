# Horango

공룡 섬에서 자원을 캐고 기지를 지어, 사냥한 희귀 재료로 무기·방어구·기지를 키우는 3D 쿼터뷰 생존·건축 게임. 설계는 [SPEC.md](SPEC.md), 결정 기록은 [docs/decisions.md](docs/decisions.md).

## 명령 (WSL)
```bash
tools/unity.sh setup      # 프로젝트 설정·재질·씬
tools/unity.sh test       # EditMode 테스트 (규칙 22개 + 모델 목록 5개 + Mathf 일치 1개)
tools/unity.sh playtest   # 자동 시연: 실제 게임으로 한 바퀴 + 사진 → unity/Build/demo/
tools/unity.sh shots      # 화면 캡처 → unity/Build/shots/
tools/unity.sh regions    # 야외 지역마다 같은 구도 사진(지역 색·조명·안개 비교) → unity/Build/region_look/
tools/unity.sh look       # 화면 실험 비교: 카메라 A·B·C × 툰 끔·캐릭터·전부, PC·휴대폰 → unity/Build/look/sheet_*.png
tools/unity.sh pose-shots # 주인공 자세 사진: 서기·달리기·막기·휘두르기 × 네 방향 (장비 붙는 자리 확인) → unity/Build/pose/sheet_<이름>.png
tools/unity.sh check-models             # 3D 모델 점검 + 썸네일 → unity/Build/model_check/report.md, asset_board/thumbs/
tools/unity.sh check-models --baseline  # 지금 썸네일을 기준 사진으로 (모델 바꾸기 전에)
tools/unity.sh build-win  # PC 빌드 → unity/Build/Windows/Horango.exe
tools/highlight.sh        # 하이라이트 영상(티라노 치고 빠지기) → unity/Build/highlight/ mp4·GIF (build-win 먼저)
python3 tools/import_assets.py        # CC0 에셋 원본에서 필요한 것만 복사 (분류 폴더로)
python3 tools/make_asset_manifest.py  # 안티그래비티 2D 에셋 주문서(art/asset_manifest.json)
"/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/make_icons.py     # 가방 아이콘 원본(conceptArt/ui/icons) → art/final/icons (✦ 표시·배경 빼고 256)
"/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/import_agy_art.py  # art/final 아이콘·UI를 게임(Resources)으로
```
- 유니티 6.6(6000.6.8f1): `C:\workspace\00. tools\unity\Editor\6000.6.8f1` (다른 곳이면 `UNITY_EXE`).
- ⚠️ 라이선스 오류(exit 198, "No valid Unity Editor license")가 나면 Unity Hub를 한 번 띄워 로그인 토큰을 갱신할 것.
- 에디터에서 열 때: Unity Hub → Add → `unity` 폴더, 씬 `Assets/Game/Scenes/Main.unity`.

## 작업 흐름 (브랜치 → PR → 사용자 머지)
main 은 직접 고치지 않는다. 일마다 작업 폴더를 따로 만들어 고치고, PR 로 올려 사용자가 GitHub 에서 검토·머지한다.
```bash
tools/worktree.sh new v0.1.1-refactor   # origin/main 에서 새 브랜치 + 폴더 .claude/worktrees/v0.1.1-refactor (유니티 Library 복사 포함)
#   … 그 폴더에서 고치고 test·playtest·커밋 …
python3 tools/pr.py template > /tmp/pr.md            # PR 본문 양식 → 채워서
python3 tools/pr.py create --title "…" --body-file /tmp/pr.md   # push + PR 열기
python3 tools/pr.py view | comments                  # 상태·머지 여부 / 사용자가 남긴 댓글·리뷰
tools/worktree.sh done v0.1.1-refactor  # 머지 확인 → 원본 main 갱신 → 작업 폴더·브랜치 정리
tools/worktree.sh sync                  # 원본 폴더 main 만 갱신 (board.json 백업 → 복원)
tools/worktree.sh list                  # 작업 폴더·PR 목록
```
- PR 본문은 코드 설명이 아니라 **무슨 작업을 했는지** 사용자가 확인하는 글 — 양식 `.github/pull_request_template.md`의 칸(한 줄 요약 · 왜 · 눈에 보이는 변화 · 한 일 · 바뀐 것 묶음 · 확인한 것 · 모바일 영향 · 확인·결정할 것 · 남은 일)을 빠짐없이 자세히.
- GitHub 로그인은 윈도우 Git 로그인 관리자(GCM)를 쓴다. 작업 폴더의 `.git` 은 WSL 경로라 GCM 이 못 읽으므로, push·로그인 조회는 도구가 원본 폴더에서 한다(작업 폴더에서 `git push` 를 직접 치면 실패할 수 있음 → `pr.py create` 사용).
- 앞 PR 이 머지되기 전에 그 위에 이어서 작업하면 `worktree.sh new <이름> --base <앞 브랜치>` → `pr.py create --base <앞 브랜치>` (쌓은 PR). 앞 PR 이 머지되면 `done` 이 브랜치를 지우기 전에 쌓은 PR 의 기준을 main 으로 옮긴다(`pr.py retarget`).
- 개발 보드 `asset_board/board.json` 은 git 밖이다(브랜치마다 갈라지면 안 됨). 작업 폴더에서 `board.py` 를 돌려도 원본 폴더의 board.json 을 쓴다.

## 해 보기
`unity\Build\Windows\Horango.exe` 더블클릭. 조작은 SPEC.md 6-1. 저장 파일: `%USERPROFILE%\AppData\LocalLow\Horango\Horango\save.json`
- 켜면 타이틀 화면(이어하기·새 게임·설정·끝내기). 게임 중 Esc(닫을 창이 없을 때)·패드 Start·터치 ☰ = 일시정지 메뉴(계속하기·설정·조작 안내·저장·타이틀로·끝내기). 타이틀 없이 바로 시작하려면 `Horango.exe -notitle`. 설정은 PlayerPrefs(레지스트리 `HKCU\Software\Horango\Horango`)에 저장.

## 구조
- `unity/Assets/Game/Scripts/Core` — 규칙(순수 C#, 테스트 대상): 섬 생성, 칸 지도, 이동, `GameState`(데이터·알림) + `Systems/`(장비·채집·제작·건축·전투·시간·공룡 행동)
- `unity/Assets/Game/Scripts` — 화면 `World/` · 내 캐릭터 `Player/` · 입력 `Input/`(행동 단위) · UI `UI/`(창별) · 연출 `Fx/` — 자세히는 SPEC §7
- `unity/Assets/Game/Editor` — 설정·캡처·빌드·모델 점검
- `unity/Assets/Game/Resources/Models` — 3D 모델 (`characters` `creatures` `environment` `buildings` `equipment` `props`), 목록은 `Resources/Data/model_catalog.json`. 모델 바꾸기·넣기 순서: [docs/model_workflow.md](docs/model_workflow.md)
- `asset_board/` — 에셋 체크리스트 보드(`open_board.bat` 더블클릭). Claude는 `python3 asset_board/board.py summary|inbox|reply …`로 읽고 답한다. 사용법은 그 안 README
- `conceptArt/` — 원화(3D용 설계 그림) 보관함. 확정 그림·메모만 git에 들어가고 `_inbox`·`drafts/`·`3d/`는 빠진다(규칙은 그 안 README). 제미나이용 규칙 프롬프트는 `art/gemini_원화_작업규칙.md`(원화)·`art/gemini_아이콘_작업규칙.md`(가방 아이콘)
- `docs/research/` — 무료 3D 모델·그림→3D 변환 조사 (agy 작성, 맨 위 Claude 검증 결과부터 볼 것)
- `art/` — 2D 기준(`style_brief.md`)·게임용 아이콘 결과(`final/icons`, 256 투명). 가방 아이콘 원본은 사용자가 제미나이 웹으로 그린 `conceptArt/ui/icons/<id>.png`(12-03, 37/37). `asset_manifest.json`은 예전 안티그래비티 주문서
