# Horango Dev Board

게임에 들어가는 3D 에셋·할 일(Todo)·실행파일 배포 패치노트를 한 곳에서 관리하는 보드. 사용자가 메모나 할 일을 남기면 Claude가 같은 파일을 읽고 답을 달며, 배포 시 패치노트를 기록한다.

## 여는 법
`open_board.bat`을 더블클릭하면 작은 서버가 뜨고 브라우저에 `http://127.0.0.1:38417/`이 열린다.
- 이미 떠 있으면 브라우저만 연다. 창을 닫고 15분 동안 아무도 안 보면 서버는 스스로 꺼진다.
- `index.html`을 바로 열면 저장이 안 된다. 꼭 `open_board.bat`으로 연다.
- 포트 38417을 다른 프로그램이 쓰고 있으면 알림 창이 뜬다(`server.py --port 번호`로 바꿀 수 있음).
- 필요한 것: 윈도우 파이썬 3.12(`C:\Users\LG\AppData\Local\Programs\Python\Python312`). 추가 설치는 없다.

## 화면 (4개 탭)
- **맨 위**: Asset 상태/단계, Todo·패치노트 요약, Claude 새 답·새 모델 알림 띠.
- **Asset 탭**: 분류별로 접고 펼친다. 같은 모양 변형(나무 1~5 등)은 한 줄로 묶여 있고, 누르면 펼쳐진다.
  줄마다 미리보기 그림, 크기, 움직임(뼈대·동작 수), 출처, 단계 체크, 상태, 원화 위치, 내 메모, Claude 답이 있다.
  미리보기 그림은 `thumbs/<id>.png`가 있으면 나온다. 원화 앞모습이 있으면 미리보기 오른쪽 아래에 작은 그림으로 같이 보인다.
  분류마다 `+ 직접 추가`로 아직 없는 모델을 적어 둘 수 있다. 모델 목록에서 사라진 모델에 메모가 남아 있으면 맨 아래 "목록에서 빠진 모델"에 보존된다.
- **Todo 탭**: 게임 기능·수정·개선 사항(기존 `wishes`)을 적는 곳. 검색·상태(열림 / 반영함 / 보류)·중요도(높음 / 보통 / 낮음)로 거를 수 있고, 패치노트에 반영되면 버전 배지가 붙는다.
- **패치노트 탭**: 실행파일(`Horango.exe`) 배포 단위로 버전·날짜·빌드 경로·변경 내역·연결된 Todo·관련 에셋을 기록한다. 등록 시 선택한 Todo를 자동으로 '반영함'으로 바꿀 수 있다.
- **데이터 탭** (12-15~, 보드 w12): 게임 수치(아이템·공룡·캘 것·레시피·플레이어)를 표로 보고 고친다.
  - 칸을 고치고 Enter → 검사(없는 아이템·음수·정수 칸·확률 0~1 등)를 통과하면 저장. 걸리면 저장하지 않고 이유를 보여 준다.
  - 고친 칸만 **게임 저장 폴더**의 `data_overrides.json`(`C:\Users\<나>\AppData\LocalLow\Horango\Horango\`)에 적힌다. 원본 `game_data.json`·git은 그대로.
  - 게임은 **켤 때(F9 새 게임 포함)** 이 파일을 원본 위에 얹어 읽는다(`GameData.ApplyOverrides`) — exe를 다시 빌드할 필요가 없다. 문제가 있는 파일이면 원래 값으로 시작한다. 자동 시연(-demo)은 늘 원본.
  - 고친 칸은 노란색 + "원래 값", 줄마다 `되돌리기`, 칸을 비우면 원래 값. 드랍은 `생고기 2-3, 뼈 1 50%`, 재료는 `나무 4, 부싯돌 2` 모양.
  - 아래 '바꾼 기록'에 누가(보드/Claude) 무엇을 바꿨는지 남는다(최근 200줄).
  - 확정: Claude에게 "데이터 확정해 줘" → 작업 폴더에서 `board.py data apply`(고친 값을 `game_data.json`에 같은 줄 모양으로 합치고 덮어쓰기는 비움) → PR.
  - 주소로 바로 열기: `#data/Creatures`, `#data/Items/Weapon`.
- 고친 내용은 자동 저장된다. Claude가 파일을 고치면 3초 안에 화면에 반영되고, 바뀐 줄이 잠깐 보라색으로 빛난다.
  새 답은 "새 답" 표시가 붙고, 누르면 읽음 처리된다(읽음 기록은 이 브라우저에만 남음).

## 파일
| 파일 | 내용 |
|---|---|
| `board.json` | 보드 내용 전부(에셋·직접 추가·할 일 `wishes`·패치노트 `releases`). 쓸 때마다 `rev`가 1씩 오른다. **git 밖**(2026-12-02~) — 작업 폴더(`.claude/worktrees/<이름>/asset_board`)에서 `board.py`·`server.py`를 돌려도 원본 Horango 폴더의 이 파일을 쓴다 |
| `../unity/Assets/Game/Resources/Data/model_catalog.json` | 모델 목록(다른 작업이 만듦). 보드는 읽기만 한다 |
| `thumbs/<id>.png` | 모델 미리보기(있을 때만) |
| `gamedata.py` | 데이터 탭 규칙(덮어쓰기 합치기·검사·기록·확정) — server.py·board.py가 같이 씀. 게임 쪽 같은 규칙은 `GameData.ApplyOverrides` |
| (게임 저장 폴더) `data_overrides.json` | 데이터 탭에서 고친 칸 + 바꾼 기록. git 밖 |
| `backups/` | 이전 판 최근 20개(2분에 한 번, 그리고 페이지↔Claude가 번갈아 쓸 때마다) |
| `server.py`, `boardlib.py`, `index.html`, `open_board.bat` | 서버·공통 함수·화면·실행 파일 |

## 원화 폴더
원화는 Horango 저장소 안 `conceptArt\`에 둔다(2026-12-03 `my-project\ConceptArt`에서 옮김 — 보드 설정 `concept_dir` = `../conceptArt`).
모양은 `<분류>/<이름>/<이름>_front.png`(+ `_side`, `_back`, `_top`, `<이름>.txt`, `drafts/`), 분류 이름은 모델 목록과 같다
(characters, creatures, environment, buildings, equipment, props). `<이름>`은 모델 id의 점 뒤 부분이다(예: `creatures.velociraptor`의 원화는 `creatures/velociraptor/`).
- 보드는 이 폴더를 읽기만 한다. `_front.png`가 있으면 목록에 작은 그림으로 보여 준다.
- 원화 칸에 그림 경로를 적으면 그 그림이 우선이다. 상대 경로는 Horango 폴더, 원화 폴더 순서로 찾는다.
- `board.py sync`는 원화 칸이 비어 있고 폴더가 있으면 `conceptArt/<분류>/<이름>/<이름>_front.png`(앞모습이 없으면 폴더)를 채운다.

## Claude가 쓰는 법 (WSL)
```bash
B="/mnt/c/workspace/02. programming/00. my-project/Horango/asset_board/board.py"
python3 "$B" summary            # 전체 숫자 3줄
python3 "$B" inbox              # 사용자가 쓴 뒤 아직 답 안 한 것 ← 먼저 이것
python3 "$B" list --changed     # 메모·상태가 있는 줄만 (--cat creatures, --status 바꿀, --q 글자)
python3 "$B" wishes --open      # 할 일(Todo) 열린 것 (별칭: todo --open)
python3 "$B" show trex          # 한 줄 자세히 (id는 끝부분·이름·버전만 써도 찾음)
python3 "$B" reply trex "답"    # Claude 답 달기 (w3, u2 도 됨, "" 이면 지움)
python3 "$B" set trex --status 진행 --step 원화=1 --art conceptArt/creatures/trex/trex_front.png
python3 "$B" set w3 --state 반영함 --prio 낮음
python3 "$B" add-wish "글" --asset 랩터 --prio 높음   # 별칭: add-todo
python3 "$B" add-asset --cat creatures "익룡" --sub 하늘
python3 "$B" releases           # 패치노트 목록 (별칭: release list)
python3 "$B" release add v0.1.0 --title "1차 배포" --build "unity/Build/Windows/Horango.exe" --change "상자 모두 넣기" --wish w1,w2 --close-wishes
python3 "$B" set r1 --summary "요약 수정"
python3 "$B" rm u2               # 직접 추가한 줄·할 일·패치노트(r1)·빠진 메모 지우기
python3 "$B" data               # 데이터 탭에서 고친 게임 수치·검사·최근 기록
python3 "$B" data set Items.stone_spear.Damage 14   # 대신 고치기 (Player.CritChance 0.15, 공룡.Trex.Hp 400 …)
python3 "$B" data reset [Items.stone_spear]          # 되돌리기 (빈 칸이면 전부)
python3 "$B" data apply          # 확정: 작업 폴더의 game_data.json 에 합치고 덮어쓰기 비움 → PR (--keep 이면 안 비움)
python3 "$B" sync                # 모델 목록이 바뀐 뒤: 새로/빠짐 보고 + 원화 칸 채우기 (메모는 그대로)
```
- 출력은 한 줄에 하나. `!답필요`는 사용자가 마지막 답 뒤에 메모를 고쳤다는 뜻이다.
- 페이지가 열려 있어도 그냥 쓰면 된다. 쓰기는 잠금 파일(`board.json.lock`) 안에서 하므로 서로 덮어쓰지 않는다.
  페이지는 저장할 때 자기가 본 `rev`를 같이 보내고, 그사이 Claude가 먼저 썼으면 새 판 위에 자기 고침을 다시 얹어 저장한다.
- 상태 값: 그대로 둠(keep) · 바꿀 예정(plan) · 진행 중(doing) · 끝(done). 바람: 열림 · 반영함 · 보류, 중요도: 높음 · 보통 · 낮음.
- 시험할 때는 `--board`, `--catalog`, `--concepts`로 다른 파일을 쓴다(진짜 `board.json`을 건드리지 않게).
