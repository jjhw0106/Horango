# 외부 에셋 출처·라이선스

외부에서 받은 파일은 합치기 전에 바이러스 검사(Windows Defender)를 하고 여기에 적는다.
받은 원본 전체는 `C:\workspace\00. tools\unity\_assets_download`에 있고, 쓰는 것만 `tools/import_assets.py`로 골라 복사한다.
모델마다의 출처는 모델 목록(`unity/Assets/Game/Resources/Data/model_catalog.json`)의 `source` 칸에도 적는다.

| 프로젝트 안 위치 | 출처 | 라이선스 | 받은 날 · 검사 |
|---|---|---|---|
| `unity/Assets/Game/Resources/Models/environment/*` (나무·바위·풀·꽃 등 68종 + `textures/`) | Quaternius **Stylized Nature MegaKit** 무료판 — quaternius.com (OpenGameArt 배포본) | CC0 1.0 | 2026-12-01 · Defender 이상 없음 |
| `unity/Assets/Game/Resources/Models/characters/*.glb` (동작 76개 포함) | KayKit **Character Pack: Adventurers 1.0** — Kay Lousberg (GitHub KayKit-Game-Assets) | CC0 1.0 | 2026-12-01 · Defender 이상 없음 |
| `unity/Assets/Game/Resources/Models/equipment/*`, `props/*` (도끼·검·방패·술잔) | 위와 같은 KayKit Adventurers | CC0 1.0 | 2026-12-01 · Defender 이상 없음 |
| `unity/Assets/Game/Resources/Models/creatures/Trex.glb` (티라노 — 공룡 6종 중 남은 1종, 동작 포함) | Quaternius **Animated Dinosaurs** — poly.pizza (개별 주소는 원본 폴더 `SOURCES.txt`) | CC0 1.0 | 2026-11-12 · Defender 이상 없음 (Plaza에서 받음) |
| `unity/Assets/Game/Resources/Models/creatures/{Wolf,Deer,Stag,Bison}.glb` (늑대·사슴·큰뿔사슴·들소, 동작 5개씩) | Quaternius **Ultimate Animated Animals** — poly.pizza 개별 모델(Wolf `m/P1gU3Qkr9r` · Deer `m/T6Cs7tmMHJ` · Stag `m/tQdzbZ1Cmw` · Bull `m/a8PIIYwF7r`), 묶음 소개 quaternius.com/packs/ultimateanimatedanimals.html. `tools/convert_animals.py`(Blender)로 쓰는 동작만 남기고 황소 색을 갈색으로 바꿈. 원본 `00. tools\unity\_assets_download\quaternius-animals_20261219\` | CC0 1.0 (모델 쪽마다 "Public Domain (CC0)" 표시 확인) | 2026-12-19 · Defender 이상 없음 |
| `unity/Assets/Game/Resources/Models/creatures/Boar.glb` (멧돼지) | OpenGameArt **Boar** — Teh_Bucket (opengameart.org/content/boar, `boar_0.blend`). `tools/convert_animals.py`로 텍스처를 단색에 가깝게 뭉개고, 원본에 없는 Idle·Run·Death 동작을 만들어 넣음. 원본 `00. tools\unity\_assets_download\oga-boar_20261219\` | CC0 1.0 (쪽의 License 칸 확인) | 2026-12-19 · Defender 이상 없음, blend 안에 스크립트 없음(자동 실행 끄고 엶) |
| `unity/Assets/Game/Resources/Audio/*.ogg` (효과음 39개: 채집·때림·발소리·쏘기·제작·강화·창 등, 이름 = 쓰는 곳 `Fx/Sfx.cs`) | Kenney **Impact Sounds** · **RPG Audio** · **Interface Sounds** — kenney.nl (원본 zip `00. tools\unity\_assets_download\kenney_audio_20261217\`) | CC0 1.0 (`Audio/LICENSE_Kenney_CC0.txt`) | 2026-12-17 · Defender 이상 없음, 안에 든 것 ogg·txt·url뿐(url은 안 씀) |
| `unity/Assets/Game/Resources/Models/buildings/*` (작업대·모루·상자·울타리·모닥불 구덩이 + `Textures/colormap.png`) | Kenney **Survival Kit** — kenney.nl | CC0 1.0 | 2026-11-12 (Plaza에서 받음) · 2026-12-02 Models 폴더 전체 Defender 재검사 이상 없음 |
| `asset_board/vendor/three/*` (보드 '3D 모델' 탭이 쓰는 그리기 라이브러리 6개 파일: `three.module.min.js`, `loaders/GLTFLoader.js`, `utils/BufferGeometryUtils.js`·`SkeletonUtils.js`, `controls/OrbitControls.js`, `LICENSE`) | **three.js r170** (npm `three@0.170.0`, jsDelivr에서 받음) — threejs.org | MIT (`vendor/three/LICENSE` 동봉) | 2026-12-18 · Defender 이상 없음. 게임 빌드에는 안 들어감(개발 보드 전용) |
| `unity/Assets/Game/Resources/Models/environment/dungeon/*` (던전 벽·바닥·기둥·횃불·통 등 조각 + `dungeon_texture.png` 한 장) | KayKit **Dungeon Remastered 1.0** — Kay Lousberg (GitHub `KayKit-Game-Assets/KayKit-Dungeon-Remastered-1.0`, main `b0ca9bd`) — glb에 조각마다 들어 있던 같은 텍스처를 빼고 바깥 파일 한 장을 같이 쓰게 고침, 그 텍스처의 검정 칸은 어두운 회청색으로 올림 | CC0 1.0 (`dungeon/LICENSE_KayKit_CC0.txt`, 저장소 `LICENSE.txt` 확인) | 2026-12-18 · Defender 이상 없음(zip·푼 파일 둘 다), 쓴 것은 glb·png·txt뿐 |
| `unity/Assets/Game/Resources/Textures/ground/{grass,forest,rock,dirt,ash}.jpg` (화면 방식 "그림 세상"의 바닥 질감 5장, 1K 색 지도만) | **Poly Haven** 텍스처 — polyhaven.com/a/ 뒤에 `forrest_ground_01`(→grass) · `mud_forest`(→forest) · `rock_ground`(→rock) · `grass_path_2`(→dirt) · `burned_ground_01`(→ash). 파일 이름만 바꿈. 원본(후보 10장) `00. tools\unity\_assets_download\polyhaven_ground_20261219\` | CC0 1.0 (Poly Haven 의 모든 에셋은 CC0 — polyhaven.com/license) | 2026-12-19 · Defender 이상 없음(`_defender_scan.txt`), jpg 그림 파일뿐 |
| `unity/Assets/Game/Resources/Fonts/NanumGothic-*.ttf` | Google Fonts `ofl/nanumgothic` (NAVER 나눔고딕) | SIL OFL 1.1 (`NanumGothic-OFL.txt` 동봉) | 2026-11-12 · Plaza에서 복사 |
| `unity/Assets/Game/Resources/Models/characters/Survivor_Male_V1.glb` (주인공) | 몸: 사용자 원화(`conceptArt/characters/survivor_male_v1`, 제미나이) → **TRELLIS.2** 로컬 생성(코드 MIT, `art/ai3d/report.md`) / 뼈대·동작 76개: KayKit **Adventurers** `Barbarian.glb` | MIT(생성 도구) · CC0 1.0(뼈대·동작) | 2026-12-14 · 저장소 안에서 만든 파일(외부 다운로드 없음) |

직접 만든 것: 섬 지형·색 텍스처·모닥불(코드 생성). `art/`의 2D(콘셉트·아이콘·UI)는 안티그래비티 생성물.
| 3D(원화→TRELLIS.2) 생존자 리깅 5종·환경 18종 | 모델링PC 생성(TRELLIS.2 MIT, 원화는 자체), 뼈대·동작 KayKit Adventurers(CC0) | 2026-12-17 |
| 장비 아이콘 27종 (`Resources/Icons/<장비 id>.png`) | 사용자가 제미나이로 만든 장비 원화(`conceptArt/equipment`, 12-17)에서 `tools/make_equipment_icons.py`로 잘라 만듦 | 자체 제작 | — |
