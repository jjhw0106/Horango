# Horango Dev Board

게임에 들어가는 3D 에셋·할 일(Todo)·실행파일 배포 패치노트를 한 곳에서 관리하는 보드. 사용자가 메모나 할 일을 남기면 Claude가 같은 파일을 읽고 답을 달며, 배포 시 패치노트를 기록한다.

## 여는 법
`open_board.bat`을 더블클릭하면 작은 서버가 뜨고 브라우저에 `http://127.0.0.1:38417/`이 열린다.
- 이미 떠 있으면 브라우저만 연다. 창을 닫고 15분 동안 아무도 안 보면 서버는 스스로 꺼진다.
- `index.html`을 바로 열면 저장이 안 된다. 꼭 `open_board.bat`으로 연다.
- 포트 38417을 다른 프로그램이 쓰고 있으면 알림 창이 뜬다(`server.py --port 번호`로 바꿀 수 있음).
- 필요한 것: 윈도우 파이썬 3.12(`C:\Users\LG\AppData\Local\Programs\Python\Python312`). 추가 설치는 없다.

## 화면 (5개 탭)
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
- **3D 모델 탭** (12-18~): 게임을 빌드하지 않고 모델이 게임 안에서 어떻게 보이고 움직이는지 본다 — 아래 '3D 모델 탭'.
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
| `viewer.js`, `modelview.py`, `vendor/three/` | 3D 모델 탭: 화면 코드, 게임 파일에서 값을 읽는 서버 쪽, three.js r170(MIT, 인터넷 없이 동작) |

## 3D 모델 탭
모델 파일(glb·gltf)을 브라우저가 바로 읽어, **게임이 모델을 세우는 방식 그대로** 그린다. 유니티를 켜거나 빌드할 필요가 없다.
- **보는 법**: 왼쪽에서 모델을 고른다(Asset 탭의 미리보기 그림에 마우스를 올리면 나오는 `3D` 단추로도 온다. 주소 `#models/creatures.trex`).
  - `게임 화면` = 게임과 같은 카메라(A·B·C, 기본 B 40°·17m). 끌면 모델이 돈다. `가까이` = 끌어서 돌리고 휠로 당겨 자세히.
  - 화면 비율(PC·휴대폰 가로·세로), 툰(끔·게임 기본·전부), 지역(야외 지역은 해·주변광·안개·땅색과 풀·나무·돌 색까지, 던전은 밝기·안개색), `주인공 옆에 세우기`(크기 비교), `1m 눈금`.
- **동작**: `게임 동작` 단추는 게임이 그 상황에 트는 동작을 같은 빠르기로 튼다(공격은 든 무기 계열에 맞는 동작을 이어서). `전체 동작`에서 아무 동작이나 골라 볼 수 있고 ●는 게임 코드가 부르는 동작이다.
  `직접 조종`을 켜면 WASD·Shift·Space·J 로 게임과 같은 속도로 움직여 본다(공룡은 종의 걷는·달리는 속도).
- **장비**: 사람형 몸을 고르면 오른손·왼손·머리·몸 장비를 골라 한꺼번에 입혀 본다. 장비를 고르면 주인공이 들거나 입은 모습으로 뜬다(`장비만 보기`로 따로, `입는 몸`으로 다른 몸에).
- **목록에 없는 파일**: `art/ai3d/` 의 납품 파일과 `Resources/Models` 에서 목록이 안 가리키는 파일이 맨 아래에 나온다. 방금 뽑은 `.glb` 는 화면에 끌어다 놓으면 목록에 넣기 전에 볼 수 있다(종류·크기를 오른쪽에서 정함).
- **모델을 읽는 폴더**: 원본 폴더와 작업 브랜치 폴더(`.claude/worktrees/*`) 중에서 고른다 → 머지 전인 브랜치의 모델도 볼 수 있다. 탭을 다시 열 때 파일이 바뀌었으면 스스로 다시 읽는다(`↻`로 바로).
- **오른쪽 칸**: 게임 속 크기(맞춤 규칙·배율), 삼각형·텍스처·뼈·동작 수, 그리고 게임에 넣어도 되는지 점검 — 무기 자리(`1H_Axe`)·왼손 자리, 게임이 부르는 동작이 다 있는지, 뼈 이름이 주인공 뼈대와 같은지(방어구는 이름으로 몸에 묶임).

게임과 얼마나 같은가:
- 같게 옮긴 것: 크기 맞춤·바닥 붙이기·재질 손질(`Models.cs`), 툰 명암·외곽선 공식(`HorangoToon.shader`), 카메라(`CameraRig.cs`), 해·주변광·안개(`Look.cs`), 야외 지역별 화면 값(`RegionLook.cs` — 떠다니는 입자·채도·색온도는 빼고), 무기 자리·팔뚝에 붙는 방패(막는 동작에서는 주먹 앞으로)와 방어구 묶기·구르기·주인공 팔 내리기(`CharacterView.cs`), 공룡 동작 고르기(`CreatureView.cs`).
  카메라 각도·툰 값·종별 속도·무기·동작 이름·지역 화면 값·팔 내리는 각도는 뷰어에 다시 적지 않고 서버(`modelview.py`)가 **게임 파일에서 읽어** 보낸다. 주인공 살색·머리색은 실제 게임 화면 사진과 거의 같게 나온다(12-18 대조).
- 다른 것: 빛 번짐·색 보정 같은 후처리는 톤 매핑과 가장자리 어둡게만 흉내 낸다. 땅은 풀밭 색 한 가지(지형 셰이더·풀·장식 없음). 3D 모델이 없는 장비의 임시 도형, 타격 효과·소리·공룡 판단(AI)은 없다.
- 게임 코드에서 위 파일들의 **식**을 바꾸면 `viewer.js`의 짝이 되는 곳도 고친다(파일 맨 위에 짝 목록). 값만 바꾸면 저절로 따라온다.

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

## 웹 판 — 다른 PC·휴대폰에서 보기 (2026-12-19)

주소 **https://horango-board.pages.dev** — 암호를 한 번 넣으면 그 기기에서는 1년 동안 다시 묻지 않는다. 화면은 이 PC의 보드와 같고, **메모·Todo·패치노트는 양쪽이 서로 맞춰진다.**

| 무엇 | 어디에 | 언제 바뀌나 |
|---|---|---|
| 메모·Todo·패치노트(`board.json` 내용) | Cloudflare D1 표 한 줄 | 수시로 — 이 PC의 보드가 켜져 있으면 20초마다, `board.py` 는 실행 앞뒤로 (`remote.py`) |
| 화면·모델 목록·썸네일·원화 정면 그림·3D 모델 파일 | Cloudflare Pages 정적 사본 | **`webpub.py deploy` 를 돌릴 때만** — 모델·원화가 바뀌면 다시 올린다 |
| 데이터 탭(수치 편집) | — | 웹에서는 안 됨(이 PC의 게임 저장 폴더에 쓰는 기능이라) |

```bash
"/mnt/c/workspace/00. tools/crawler_venv/bin/python" asset_board/webpub.py deploy   # 사본을 새로 묶어 올림 (원화를 줄여 넣으려고 PIL 있는 파이썬으로)
python3 asset_board/remote.py            # 지금 한 번 맞추기      python3 asset_board/remote.py status
```

- **돈**: Cloudflare 무료 요금제 안(Pages 정적 파일 + Functions 하루 10만 요청 + D1). 결제수단 등록 없음 — 한도를 넘으면 그날 멈출 뿐 과금되지 않는다. 웹 화면은 15초마다, 이 PC는 20초마다 한 번 묻는다.
- **암호·토큰**: 원본 폴더 `asset_board/remote.json`(git 밖) `{url, pass, token, cookie_key}`. 같은 값이 Pages secret `BOARD_PASS`·`SYNC_TOKEN`·`COOKIE_KEY` 에 있다. 암호를 바꾸려면 이 파일의 `pass` 를 고치고 `wrangler pages secret put BOARD_PASS --project-name horango-board` 후 다시 deploy. 모든 기기를 한꺼번에 내보내려면 `COOKIE_KEY` 를 바꾼다. 이 파일이 없는 폴더(다른 PC의 저장소 사본 등)에서는 맞추기가 꺼진다.
- **양쪽이 같이 바뀌었을 때**: 항목별로 합친다(`remote.merge3`) — 서로 다른 칸은 둘 다 살고, 같은 칸을 둘 다 고쳤으면 Claude 답 칸만 이 PC 것, 나머지는 웹(사용자가 쓴 글)이 이긴다. 양쪽이 같은 번호로 새 Todo 를 만들면 웹 것에 새 번호를 준다. 마지막으로 맞춘 판은 `remote_state.json`(git 밖).
- **공개 범위**: 메모·Todo·패치노트·모델 목록·수치는 암호 뒤에 있다. 썸네일·원화·모델 파일 주소(`/thumbs /art /mv/file /_file /vendor`)는 암호 없이 열린다 — 공개 저장소에 이미 있는 파일이고, 이렇게 해야 그림 한 장마다 함수를 부르지 않는다.
- 구성: `web/functions/[[path]].js`(서버 — 이 PC의 `server.py` 와 같은 주소), `web/wrangler.toml`(프로젝트 `horango-board`, D1 `horango-board`), `web/schema.sql`, `web/_routes.json`, `webpub.py`(묶어 올리기), `remote.py`(맞추기).
