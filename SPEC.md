# Horango — 개발 스펙 v0.1

> 작성 2026-12-01 · 1인 개발 + Claude Code · 엔진 Unity 6.6 (URP) · 결정 기록은 `docs/decisions.md`

## 1. 한 줄 정의
공룡이 사는 원시 섬에서 **자원을 캐고 → 기지를 짓고 → 공룡을 사냥해 희귀 재료를 얻어 → 무기·방어구·기지를 업그레이드**하고, 더 위험한 지역으로 나아가는 3D 쿼터뷰 생존·건축 게임.

## 2. 게임 한 바퀴와 묶는 규칙
```
 채집 ──▶ 건축·제작 ──▶ 사냥 ──▶ 희귀 자원 ──▶ 장비·기지 업그레이드
  ▲                                                      │
  └────────────── 더 위험한 지역이 열림 ◀────────────────┘
```
- **희귀 자원은 사냥으로만** (지역 큰 짐승·우두머리).
- **좋은 장비는 기지 시설에서만** 만든다. 시설 등급 = 만들 수 있는 장비 등급의 상한.
- **기지를 키우면 사냥이 쉬워진다** (보관함 확장·회복·부활 지점·방어 시설).

## 3. 결정 (2026-12-01 사용자 승인: 추천대로)
| # | 결정 | 내용 |
|---|---|---|
| D1 | 어디에 | Plaza에서 갈라 나온 **새 유니티 프로젝트** (이 폴더). Plaza의 명령줄 빌드·캡처 방식을 이어받음 |
| D2 | 혼자/같이 | **혼자(싱글) 먼저**. 규칙은 엔진과 분리한 순수 C#(`Horango.Core`)으로 — 나중에 협동을 붙일 여지 |
| D3 | 전투 | **사냥형**: 큰 짐승 패턴을 보고 잡아 재료를 얻음 + 작은 무리 사냥 |
| D4 | 월드 | 시드로 만드는 **고정 섬 하나** (지역 4개). 무작위 생성 확장은 후순위 |
| D5 | 시점·조작 | 쿼터뷰 3D, WASD 이동, E/스페이스 상호작용, 마우스·키 공격 |
| D6 | 기기 | **PC(윈도우)와 모바일(Android/iOS)을 함께 노림** (2026-12-02 사용자 지시 — 조작·UI·성능·모델 면 수를 모바일 기준으로도 따짐). 빌드는 PC 먼저, 모바일 빌드 모듈은 설치 필요. 웹은 나중 |
| D7 | 그림 | 3D는 **CC0 에셋**(Quaternius 자연·공룡, KayKit 캐릭터)으로 화풍 통일, 2D(아이콘·UI·콘셉트)는 **안티그래비티가 제작** (`docs/agy_asset_brief.md`) — 2026-12-02 그림 주문 중단, 원화는 사용자가 제미나이로 → `conceptArt/`(12-03 저장소 안으로), 가방 아이콘도 사용자가 제미나이 웹으로(12-03, `art/gemini_아이콘_작업규칙.md`) |

## 4. 섬 구성 (`IslandField`)
| 지역 | 위치 | 바닥 | 사는 것 | 단계 |
|---|---|---|---|---|
| 야영지·초원 | 남쪽 | 풀·흙길 | 파라사우롤로푸스(온순), 연못가 아파토사우루스 | 1 |
| 숲 | 서북 | 짙은 숲바닥 | 벨로키랍토르 무리 | 2 |
| 바위 언덕 | 동쪽 | 돌 바닥 | 스테고사우루스·트리케라톱스 | 2 |
| 황무지 | 북쪽 | 잿빛 땅·죽은 나무 | 티라노사우루스 | 3 |

## 5. 개발 단계
| 단계 | 내용 | 완료 기준 |
|---|---|---|
| **M0** 준비 | 섬 생성·지형·조명·캐릭터·공룡 화면, 명령줄 테스트·캡처 | 섬에서 캐릭터가 걷는다, 화면이 예전 Plaza보다 확실히 낫다 |
| **M1** 채집 | 나무·바위 캐기, 인벤토리 화면, 다시 자라남 | 나무 10개를 캐면 가방에 보인다 |
| **M2** 제작·건축 | 작업대, 레시피, 건축 모드(벽·바닥·모닥불·상자) | 캔 나무로 울타리와 상자를 짓고 상자에 넣고 뺀다 |
| **M3** 저장 | 가방·건물·자원 상태 저장 | 껐다 켜도 기지가 그대로 |
| **M4** 사냥 | 근접 공격, 체력, 부활, 공룡 2종 | 공룡을 잡으면 가죽·뼈가 나온다 |
| **M5** 장비 | 무기·방어구 착용, 능력치, 장비 레시피 | 돌창 → 뼈창이면 사냥이 빨라진다 |
| ⭐ | **한 바퀴 완성 — 직접 해 보고 재미 확인** | 1차 완성 |
| M6 | 성장 단계 1~3, 강화, 기지 효과 | |
| M7 | 콘텐츠: 지역 4개, 사냥감 6종, 우두머리, 밸런스 표 | 처음부터 끝까지 한 번 깬다 |
| M8 | 다듬기: 안내·소리·효과·낮밤 | |
| M9 | (선택) 기지 습격·협동 | |

## 6. 성장 단계
| 단계 | 지역 | 희귀 재료 | 필요 시설 | 장비 |
|---|---|---|---|---|
| 1 | 초원 | 가죽·뼈 | 작업대 1 | 돌도끼·돌곡괭이·돌창, 가죽옷 |
| 2 | 숲·바위 | 랩터 이빨·스테고 등판·트리케 뿔 | 작업대 2, 돌 화로 | 뼈창·이빨 단검·흑요석 도끼, 뼈·비늘 갑옷 |
| 3 | 황무지 | 용암 핵·티렉스 이빨 | 뼈 모루 | 흑요석 창·용암 망치 |

## 6-1. 진행 상태 (2026-12-01)
| 단계 | 상태 | 확인 방법 |
|---|---|---|
| M0 화면 | ✅ | `tools/unity.sh shots` |
| M1 채집 | ✅ 나무·바위·검은 바위·덤불, 손/도구 힘, 다시 자람 | EditMode 테스트 + 자동 시연 |
| M2 제작·건축 | ✅ 레시피 22개, 작업대·화로·모루 근처 조건, 건축 모드(미리보기·회전·철거), 보관 상자 | 〃 |
| M3 저장 | ✅ 30초마다·F5·종료 시 자동 저장, 켤 때 이어하기, F9 두 번 = 새 게임 | 〃 (저장→불러오기 비교) |
| M4 사냥 | ✅ 공룡 6종 행동(도망·반격·선제공격), 체력·피해·방어, 드랍, 부활 | 〃 |
| M5 장비 | ✅ 무기·머리·몸 장착, 손에 든 무기·투구·망토 모습 | 〃 |
| 가방 아이콘 | ✅ 37/37 — 사용자가 제미나이 웹으로 그림(2026-12-03, 원본 `conceptArt/ui/icons`), `tools/make_icons.py`로 ✦ 표시·마젠타 배경을 빼 256 투명 → `Resources/Icons`. 창 테두리·칸·버튼 UI 그림은 지금처럼 코드로 | `tools/unity.sh playtest` 04·09 사진 |
| v0.2 편의 (가방·상자·도구) | ✅ 생산도구 칸 4개(도끼·곡괭이·삽·낚싯대 — 삽·낚싯대는 칸만), 캘 때 맞는 도구 자동으로 들고 피해 = 도구 공격력 ×4(없으면 맨손), 만든 도구는 빈 칸에 바로 끼움 / 상자 모두 넣기(Q·버튼, 같은 종류 합침, 장착 안 한 장비 포함) / 가방 탭 전체·장비·재료·식량 + 정렬 / 작업대·화로·모루·모닥불 근처에서 "C 제작" 안내 (보드 w1·w2·w3·w7) | EditMode 테스트 25개 + 자동 시연 05·07·09b 사진 |
| v0.2.1 터치 조작 | ✅ 터치 모드: 왼쪽 아래 떠다니는 조이스틱, 오른쪽 아래 공격(큰 버튼)·캐기/열기·가방·제작·건축, 창이 열리면 오른쪽 위 닫기, 건축 모드에선 짓기·돌리기·◀▶·끝·철거로 바뀜. 휴대폰·터치 화면이면 자동으로 켜지고 PC는 F2로 켜고 끔(다음 실행에도 기억). 안전 영역 안에 배치, 터치 모드에선 UI 1.18배·키 안내 글자 뺌 (보드 w8) | 자동 시연 13·14·15 사진(휴대폰 비율 20:9) + 터치 점검 5개 |
| 모델 손보기 준비 | ✅ 모델 목록·폴더 정리, `check-models`, 에셋 보드(`asset_board/`), 원화 보관함(`conceptArt/`), 무료 3D 조사(`docs/research/`) | `asset_board/open_board.bat` · `python3 asset_board/board.py summary` |

**조작**: WASD 이동 · E 캐기/상자 열기(누르고 있으면 계속, 생산도구는 자동으로 손에) · Space/왼쪽 클릭 공격 · Tab 가방(누르면 장착·끼우기·먹기, 탭·정렬) · C 제작(어디서나, 작업대 근처면 안내) · Q 상자에 모두 넣기(상자 창이 열려 있을 때) · F2 터치 모드(화면 조이스틱·버튼) · B 건축(Q/E 바꾸기·R 돌리기·Space 짓기·X 철거) · F5 저장 · F9 두 번 새 게임 · Esc 닫기

## 7. 기술 구조
- `unity/Assets/Game/Scripts/Core` — **Horango.Core** (유니티 없는 순수 C#, EditMode 테스트 대상): 섬 생성(`IslandField`·`IslandGenerator`), 칸 지도(`WorldMap`), 이동(`Movement`), 데이터(`GameData`·`Inventory`·`SaveData`·`ModelCatalog`), 유니티 Mathf와 같은 계산(`UMath`).
  - `GameState` — **데이터와 알림(이벤트)만**: 가방·장비·생산도구 칸(`Tools`)·자원·건물·공룡 상태, 체력·위치·시간, `NodeChanged`·`PlayerHurt` 등. `Inventory`는 넣기·빼기 외에 모두 넣기(`MoveAllTo`)·정렬(`Sort`)·탭 거르기(`SlotsIn`).
  - `Core/Systems/` — **규칙은 시스템별로** (`state.Gear.Equip(…)`처럼 부름): 장비·도구·능력치 `GearSystem`(Gear) · 채집 `GatheringSystem`(Gathering) · 제작 `CraftingSystem`(Crafting) · 건축 `ConstructionSystem`(Construction) · 전투·부활 `CombatSystem`(Combat) · 시간(회복·다시 나타남) `ClockSystem`(Clock) · 공룡 행동 판단(배회·도망·추격·공격 타이밍) `CreatureBrain`.
- `unity/Assets/Game/Scripts` — **Horango.Runtime** (화면·입력·UI):
  - `World/` 화면 — 지형·장식·건물·캐릭터·공룡(`CreatureView`는 모델·애니메이션만, 판단은 `CreatureBrain`)·카메라·조명.
  - `Player/` 내 캐릭터 — `PlayerController`(조립·순서·쓰러짐) + 부품: 이동 `PlayerMotor`(나중 구르기·달리기) · 캐기·상자·작업대 안내 `PlayerInteraction`(캘 때 생산도구 자동 바꿔 들기 = `CharacterView.HoldFor`) · 공격 `PlayerCombat`(나중 원거리·Tab 타겟) · 건축 모드 `PlayerBuildMode`.
  - `Input/` — 입력은 **행동 단위**(`GameAction`: Interact·Attack·Inventory·Craft·Build·…). 장치마다 `IInputSource`(`KeyboardMouseInput`·`GamepadInput`·화면 터치 `TouchInput`·자동 시연 `ScriptedInput`)를 두고 `InputReader.Held/Pressed(행동)`로 모아 읽는다 — 게임 코드는 키를 모른다. 새 행동은 `GameAction`에 더하고 장치마다 묶는다.
  - `UI/` — `Hud`(조립·창구, 체력·안내·쓰러짐) + 창별: 가방 `InventoryPanel` · 제작 `CraftPanel` · 상자 `ChestPanel` · 건축 막대 `BuildBar` · 알림 `Toasts` · 떠오르는 숫자 `FloatingTexts` · 공룡 체력 막대 `WorldBars` · 터치 조이스틱·버튼 `TouchControls`(+`TouchStick`·`TouchButton`, 버튼이 `TouchInput`에 행동을 넣음 — 새 행동 버튼은 여기 한 줄). `Hud.Build()`의 만드는 순서 = 겹치는 순서(터치 버튼은 창보다 아래).
  - `Fx/` — 연출: 화면 흔들림 `CameraShake` · 파편 `Chips` · 톡 튀어나오기 `PopIn` · 흔들기 `Shaker`.
  - `GameApp`(시작점·저장) · `DemoDirector`(자동 시연).
- `unity/Assets/Game/Editor` — 설정·캡처·빌드·모델 점검 (`tools/unity.sh setup|test|playtest|shots|check-models|build-win`).
- 칸(1m)은 판정에만 쓰고 화면은 0.5m 높이·4px/m 색으로 그려 칸이 드러나지 않게 한다.
- 데이터(아이템·레시피·몬스터·드랍)는 M1부터 표 파일로 분리해 밸런스 조정 시 코드를 건드리지 않는다.
- **3D 모델 목록** `Resources/Data/model_catalog.json` — 게임이 쓰는 모델은 전부 여기 id(`분류.이름`, 예: `creatures.velociraptor`)로 부른다. 파일 경로·맞출 크기(m)·뼈대·동작 이름·출처·쓰는 곳은 목록에만 적고, 코드는 `Models.Place(id, …, mul: 배수)`만 쓴다 (경로를 코드에 적으면 `ModelCatalogTests`가 실패). 모델 바꾸기 = 파일 넣기 → 목록 한 항목 고치기 → `check-models` (순서는 `docs/model_workflow.md`).
- **모델 폴더** `Resources/Models/`: `characters/` 사람 · `creatures/` 공룡 · `environment/{trees,rocks,plants,grass,ground,textures}/` 자연 · `buildings/` 건물·설치물 · `equipment/{weapons,armor,textures}/` 무기·방어구 · `props/` 소품. 맨 위 6개 이름은 고정(보드·점검이 씀). 안 쓰는 모델은 지우지 않고 목록에 `used_by: []`로 표시.
- **모델 점검** `tools/unity.sh check-models [--baseline]` (`Editor/ModelCheck.cs`) — 목록의 모든 모델을 세워 불러오기·게임 크기·삼각형 수·뼈대·동작·텍스처·분홍 재질·목록에 없는 파일을 확인하고 투명 배경 썸네일(`asset_board/thumbs/<id>.png`, 촬영장 `ModelThumbnails.cs`)을 찍는다. 결과 `unity/Build/model_check/report.md`·`report.json`·분류별 모아 보기·기준 사진과 달라진 모델의 전·후 그림(`compare/`).
