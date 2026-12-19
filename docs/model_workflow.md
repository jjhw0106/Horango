# 3D 모델 바꾸기·넣기

캐릭터·공룡·나무·건물·무기 모델을 더 좋은 것으로 바꾸거나 새로 넣을 때의 순서.
코드를 읽지 않고 **파일 넣기 → 모델 목록 한 항목 고치기 → 점검 명령 한 번**으로 끝나게 만들어 두었다.

- 모델 목록: `unity/Assets/Game/Resources/Data/model_catalog.json` (게임이 쓰는 모델은 전부 여기 **id**로 부른다)
- 모델 파일: `unity/Assets/Game/Resources/Models/<분류>/…`
- 점검 결과: `unity/Build/model_check/` (report.md · report.json · sheet_<분류>.png · compare/)
- 썸네일: `asset_board/thumbs/<id>.png` (보드가 보여 줌)

## 순서

1. **기준 사진 남기기** (바꾸기 전에 한 번): `tools/unity.sh check-models --baseline`
   - 지금 모델들의 썸네일을 `unity/Build/model_check/baseline/`에 저장한다. 나중에 무엇이 달라졌는지 비교하는 기준.
2. **파일을 맞는 폴더에 넣는다** (아래 '폴더 지도').
   - 같은 이름으로 덮어쓰면 옆의 `.meta` 파일은 그대로 둔다 (유니티가 같은 모델로 알아봄).
   - .gltf 는 `.gltf + .bin + 텍스처`가 한 묶음이다. 텍스처는 그 분류의 `textures/` 폴더에 두고 .gltf 안의 그림 경로(`"uri"`)를 `../textures/이름.png`로 맞춘다. .glb·.fbx 는 텍스처가 안에 들어 있으면 파일 하나로 끝.
   - **.glb 를 넣었으면 `python3 tools/shrink_textures.py`를 한 번 돌린다** — 안에 든 텍스처를 옆 `textures/` 폴더로 꺼내 빌드에서 압축되게 한다(아래 '텍스처 용량'). `tools/import_ai3d.py`로 들여오면 알아서 돈다.
3. **모델 목록 항목을 고친다** (`model_catalog.json`, 아래 '목록 칸 뜻').
   - 바꾸기: 그 항목의 `path`(파일 이름이 달라졌으면), `size_m`(크기를 바꾸려면), `anims`(동작 이름), `source`(출처·라이선스)를 고친다. **`id`는 그대로** 둔다 — 게임 코드와 보드 메모가 id로 묶여 있다.
   - 새로 넣기: 비슷한 항목을 복사해 `id`·`path`·`name_ko`부터 채운다. 게임에 아직 안 쓰면 `used_by: []`.
4. **점검**: `tools/unity.sh check-models`
   - 목록의 모든 모델을 실제로 세워 본다: 불러오기, 게임 크기, 삼각형 수, 뼈대·동작 이름, 텍스처 파일, 분홍 재질, 목록에 없는 파일.
   - 뼈대 있는 모델(`rigged: true`)은 이때 알아서 'Legacy 동작' 방식으로 다시 가져온다 (따로 설정할 것 없음).
5. **결과 보기**
   - `unity/Build/model_check/report.md` — 맨 위 **문제**부터. 문제가 있으면 명령이 실패(exit 1)로 끝난다.
   - `compare/<id>.png` — 기준 사진과 달라진 모델만, **왼쪽 전 · 오른쪽 후**.
   - `sheet_<분류>.png` — 분류별 모아 보기 (빨강 테두리 = 문제, 주황 = 경고, 파란 점 = 기준 사진과 달라짐).
6. **게임에서 확인**: `tools/unity.sh test` (목록이 파일·코드와 맞는지 포함) → `tools/unity.sh playtest` (실제 게임으로 한 바퀴, 사진 `unity/Build/demo/`). 화면 사진은 `tools/unity.sh shots`.
7. **보드에 체크** — `asset_board`에서 그 모델 칸을 체크한다. 바뀐 모습이 마음에 들면 다시 `check-models --baseline`으로 기준 사진을 새로 남긴다.

## 폴더 지도 (`unity/Assets/Game/Resources/Models/`)

| 폴더 | 무엇 | 지금 |
|---|---|---|
| `characters/` | 사람 캐릭터 (뼈대·동작 포함) | 바바리안(주인공), 기사(안 씀) |
| `creatures/` | 들짐승·공룡·몬스터 (뼈대·동작 포함) | 들짐승 5종(늑대·사슴·큰뿔사슴·들소·멧돼지), 티라노, `ai3d/` 드라우그 3종 |
| `environment/trees/` | 나무 (캐는 것) | 나무·소나무·굽은 나무·죽은 나무 각 5종 |
| `environment/rocks/` | 바위·자갈 | 바위 3, 둥근 자갈 5, 모난 자갈 6 |
| `environment/plants/` | 덤불·풀포기·꽃·고사리·버섯 | 15종 |
| `environment/grass/` | 풀 (가장 많이 깔림) | 4종 |
| `environment/ground/` | 바닥에 까는 것 (돌길·꽃잎) | 15종, 아직 안 씀 |
| `environment/textures/` | 위 자연 모델들이 같이 쓰는 텍스처 | |
| `buildings/` (+ `Textures/`) | 건물·설치물 (작업대·상자·울타리·모루) | 6종 |
| `equipment/weapons/` · `armor/` · `textures/` | 무기·방어구 | 도끼·검·단검·방패, 아직 안 씀 |
| `props/` (+ `textures/`) | 소품·재료 아이템 | 술잔(안 씀) |

분류 폴더 이름(맨 위 6개)은 바꾸지 않는다 — 목록·보드·점검이 이 이름을 쓴다. 하위 폴더는 필요하면 새로 만들어도 된다 (`sub` 칸에 같은 이름).

## 목록 칸 뜻 (`model_catalog.json`의 `models` 한 항목)

| 칸 | 뜻 | 예 |
|---|---|---|
| `id` | 고유 이름 `분류.소문자_밑줄`. **한 번 정하면 바꾸지 않는다** (코드·보드가 이걸로 찾음) | `creatures.wolf` |
| `category` | 분류 = 맨 위 폴더 이름 | `creatures` |
| `sub` | 하위 폴더·종류 (없으면 `""`) | `trees`, `weapons`, `station` |
| `group` | 변형끼리 묶는 이름 (나무 1~5 → 하나로 접어 보기, 없으면 `""`) | `pine_tree` |
| `name_ko` | 짧은 한글 이름 | `늑대` |
| `path` | `Models/` 아래 경로, **확장자 없이** | `creatures/Wolf` |
| `size_m` | 게임에서 맞추는 크기(m). `width` = 가장 긴 수평 길이, `height` = 키. 하나만. `{}`면 원래 크기 | `{"width": 2.6}` |
| `rigged` | 뼈대가 있나 (사람·공룡 `true`) | `true` |
| `anims` | 파일 안 동작 이름 그대로 (점검이 실제와 비교) | `["Idle", "Walk", …]` |
| `attach` | 장비가 붙는 뼈·부품 이름 (캐릭터는 자기 몸에 있어야 하고, 장비는 붙을 자리) | `["handslot.r"]` |
| `source` | 출처 + 라이선스 | `Quaternius Animated Dinosaurs — poly.pizza (CC0 1.0)` |
| `used_by` | 게임 어디에 쓰나 (`표:키` 또는 `스크립트:용도`), 안 쓰면 `[]` | `["Creatures:Velociraptor"]` (늑대 — 종 id는 옛 이름 그대로) |
| `notes` | 메모 (색 보정·크기 흔들림 등) | |

- 크기는 **목록이 기준**이다. 코드는 '배수'만 쓴다 (장식 풀은 ±25% 흔들기, 검은 바위는 1.07배, 화로 돌은 바위의 0.28배 등 — notes에 적어 둠). 그래서 `size_m`만 고치면 게임 속 크기가 바뀐다.
- 게임이 쓰는 동작(모델을 바꿔도 있어야 하는 이름): 공룡 = 이름에 `idle`·`walk`·`run`·`attack`·`death`가 들어간 동작 / 주인공 = `Idle`·`Running_A`·`Hit_A`·`Death_A`·`Lie_StandUp`·`Interact`·`PickUp`·`1H_Melee_Attack_Chop`·`1H_Melee_Attack_Stab`·`1H_Melee_Attack_Slice_Diagonal`·`2H_Melee_Attack_Chop`·`Unarmed_Melee_Attack_Punch_A`. 없으면 점검이 '문제'로 알려 준다.
- 주인공은 `attach`의 `1H_Axe`(무기 자리)·`Barbarian_Hat`(머리 방어구)·`Barbarian_Cape`(몸 방어구)가 있어야 장비가 보인다.

## 점검 결과 읽기

| 나오는 말 | 뜻 · 할 일 |
|---|---|
| 파일 없음 / 불러오기 실패 | `path`가 틀렸거나 파일이 아직 안 들어옴. 확장자 빼고 적었는지 확인 |
| 목록에 없는 모델 파일 | 폴더에 넣었는데 목록에 항목이 없음 → 항목 추가 (안 쓸 거면 `used_by: []`, notes `안 씀`) |
| 텍스처 파일 없음 | .gltf 안 그림 경로가 실제 파일과 다름 → `textures/` 폴더와 `"uri"` 확인 |
| 셰이더 오류·재질 빈 칸·썸네일에 분홍색 | 재질이 깨짐 (텍스처·재질을 못 찾음) |
| 목록의 동작이 파일에 없음 / 게임이 쓰는 동작이 없음 | `anims`를 실제 이름으로 고치거나, 필요한 동작이 있는 모델을 쓴다 |
| rigged 칸이 실제와 다름 | `rigged`를 실제에 맞게 |
| 맞춘 크기가 다름 · 원본 크기 단위가 이상함 (경고) | 모델 원점·단위가 특이함 — 썸네일과 게임 화면으로 확인 |
| 삼각형 … 기준 넘음 (경고) | 무거운 모델. 기준: 캐릭터 15,000 · 공룡 8,000 · 자연 12,000 · 건물 5,000 · 장비·소품 2,000 |
| 목록에 안 적힌 동작 (경고) | 파일에 동작이 더 있음 — `anims`에 적어 두면 사라짐 |

## 텍스처 용량 (`tools/shrink_textures.py`)

glb **안에 든** 텍스처는 유니티가 압축 없이 빌드에 넣는다(1024² 한 장이 5.6MB — 2026-12-18 빌드 562MB 중 390MB가 이것). glb **밖** PNG는 유니티가 플랫폼에 맞춰 압축한다(PC BC7·DXT, 모바일 ASTC — 같은 한 장이 0.3~1.4MB). 그래서 텍스처는 전부 밖에 둔다.

```bash
python3 tools/shrink_textures.py --dry    # 무엇이 바뀌는지 표만 (묶음별 전·후 어림 용량, 안 쓰는 텍스처)
python3 tools/shrink_textures.py          # 실제로 처리 — 이미 처리한 것은 건너뛴다
python3 tools/shrink_textures.py --list   # 텍스처 한 장씩: 원본 크기 → 빌드 크기·압축
```

- 하는 일: ① glb 안 그림을 `<그 폴더>/textures/<모델>_base.png`(금속·거칠기는 `_mr`)로 **바이트 그대로** 꺼내고 glb가 그 파일을 가리키게 한다. 뼈대·동작·메시 데이터는 그대로다(저장 전에 스스로 대조하고, 다르면 저장하지 않는다). ② 텍스처 `.meta`에 '빌드에 들어갈 최대 크기'와 '압축 품질'을 적는다.
- **원본 그림은 줄이지 않는다.** 크기는 유니티가 빌드할 때 줄인다. 그래서 흐려 보이는 모델이 있으면 도구 맨 위 `RULES` 표의 숫자만 올리고 다시 돌리면 된다(되돌릴 것이 없다).
- 지금 기준(게임 카메라에서 보이는 크기): 주인공·용병·보스·문·제단·나무 1024 / 일반 몬스터·장비·돌·풀·광석 512 / 금속·거칠기 맵 256 / 무료 팩 공용 텍스처 1024.
- 돌린 뒤: `tools/unity.sh setup`(유니티가 새 텍스처를 가져옴) → `test` → `playtest`. 새로 생긴 `textures/*.png`와 `.meta`, 바뀐 `.glb`를 같이 커밋한다.
- `tools/unity.sh build-win`은 처리 안 된 glb가 있으면 경고를 띄운다.
- 모델링PC에서 같은 glb를 다시 받으면(텍스처가 안에 든 원본) 그냥 덮어쓰고 도구를 다시 돌린다 — 같은 입력이면 같은 결과라 바뀐 것만 git에 잡힌다.

## 안 쓰는 모델
게임에 안 쓰는 모델(기사·장비·돌길·꽃잎 등 32개)은 지우지 않고 제자리에 두고, 목록에서 `used_by: []` + notes `안 씀`으로 표시한다 (`_unused` 같은 따로 폴더로 옮기지 않음 — 나중에 쓰게 되면 used_by만 채우면 됨).

## 코드 쪽 (참고)
- 모델은 `Horango.World.Models.Place("<id>", 부모, 위치, 방향, mul: 배수, pose: 첫 동작)`으로 세운다. 경로 문자열을 코드에 적으면 테스트(`ModelCatalogTests`)가 실패한다.
- 점검 도구: `unity/Assets/Game/Editor/ModelCheck.cs`, 썸네일 촬영장 `ModelThumbnails.cs`(아이콘 찍기에도 다시 쓸 수 있게 따로 둠), 모아 보기 `tools/model_sheets.py`.
- 원본 에셋에서 다시 복사: `python3 tools/import_assets.py` (새 폴더 구조로 넣고 .gltf 그림 경로도 고쳐 줌).
