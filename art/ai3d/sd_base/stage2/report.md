# 5단계 2단계 보고서 — Tiby 메시를 Barbarian 41뼈에 입히기 (남·여)

> 작성 시각: 2026-12-15 09:55 (agy, 브랜치 `ai3d-sd-base`)  
> 입력 원본: CC0 `art/ai3d/sd_base/_src/tiby/TIBY.blend` (남자), `Tiby_Character_Female/TIBYF.blend` (여자), 기준 리그 `unity/Assets/Game/Resources/Models/characters/Barbarian.glb` (읽기 전용).  
> **범위**: 2단계(SD 베이스 바디 리깅·임시 단색/얼굴·동작 검증)만 완료. 3단계(투구·갑옷·무기 파츠) 및 Unity 파일 교체·push·PR 미실행.

---

## 1. 산출물 경로

### 남자 (`survivor_male_sd`) — 1순위 완료
- 리깅 GLB: `art/ai3d/sd_base/stage2/survivor_male_sd_rigged.glb` (`2,921,804 bytes`)
- 비교 시트 (원화 · 현재 `Survivor_Male_V1` · 신규 Tiby SD 정면/옆/50° 게임 카메라/35°): `art/ai3d/sd_base/stage2/survivor_male_sd_compare.png`
- 6동작 중간 프레임 검수 시트 (`1H_Axe` 표시): `art/ai3d/sd_base/stage2/survivor_male_sd_poses.png`
- 평면 단색 텍스처(그늘 0): `art/ai3d/sd_base/stage2/survivor_male_sd_body_tex.png` (`1024×1024`), `art/ai3d/sd_base/stage2/survivor_male_sd_face_tex.png` (`512×512`)
- 실측 JSON: `art/ai3d/sd_base/stage2/stats_male.json`

### 여자 (`survivor_female_sd`) — 남자 통과 후 동일 파이프라인으로 추가 완료
- 리깅 GLB: `art/ai3d/sd_base/stage2/survivor_female_sd_rigged.glb` (`2,922,696 bytes`)
- 비교 시트: `art/ai3d/sd_base/stage2/survivor_female_sd_compare.png`
- 6동작 중간 프레임 검수 시트: `art/ai3d/sd_base/stage2/survivor_female_sd_poses.png`
- 평면 단색 텍스처(그늘 0): `art/ai3d/sd_base/stage2/survivor_female_sd_body_tex.png` (`1024×1024`), `art/ai3d/sd_base/stage2/survivor_female_sd_face_tex.png` (`512×512`)
- 실측 JSON: `art/ai3d/sd_base/stage2/stats_female.json`

### 신규 재현 스크립트 (`art/ai3d/tools/sd_base/`, 기존 `rig_character.py` 무수정)
- `art/ai3d/tools/sd_base/rig_tiby_barbarian.py` — Tiby 메시만 추출(25뼈·IK 폐기), Barbarian 무이동 41뼈 맞춤·스킨, 앞머리 리프트, 원화 단색 몸/얼굴 텍스처 생성, GLB 내보내기·41본 인덱스 재정렬
- `art/ai3d/tools/sd_base/verify_sd_glb.py` — `Barbarian.glb` 대비 41뼈·76동작·관절 이동량·`1H_Axe`·`Hair`·예산·UV 이음매 법선 연속성 자동 검증
- `art/ai3d/tools/sd_base/render_stage2_checks.py` & `compose_stage2_sheets.py` — Blender 4.5.17 LTS EEVEE Next 비교/6동작 렌더 및 시트 조합

---

## 2. 실측 수치 및 자동 검증 결과 (`verify_sd_glb.py`)

| 항목 | 기준 (`Barbarian.glb` / 지시서) | 남자 (`survivor_male_sd`) | 여자 (`survivor_female_sd`) | 판정 |
| :--- | :--- | :--- | :--- | :---: |
| **키 (월드, Rest / Idle)** | `1.60~1.70m`, 발바닥 `Z=0` | Rest **`1.650m`** (`Z: 0.000~1.650`) / Idle `1.619m` | Rest **`1.600m`** (`Z: 0.000~1.600`) / Idle `1.570m` | **PASS** |
| **등신 (실측)** | SD 약 3등신 | **2.72등신** | **2.73등신** | **PASS** |
| **삼각형 수 (몸 + Hair)** | `<= 8,000` (목표 `6,000`) | `1,784 + 616` = **`2,400 tris`** *(+`1H_Axe` 274)* | `1,784 + 616` = **`2,400 tris`** *(+`1H_Axe` 274)* | **PASS** |
| **재질 수** | `<= 3` (몸·머리카락·얼굴) | **3개** (`BodyMat`, `FaceMat`, `HairMat`; `1H_Axe`는 `HairMat` 공용) | **3개** (`BodyMat`, `FaceMat`, `HairMat`) | **PASS** |
| **텍스처 수·크기** | 몸 `<=1024`, 얼굴 `<=512` (그늘 0) | **2장** (몸 `1024×1024` + 얼굴 `512×512`) | **2장** (몸 `1024×1024` + 얼굴 `512×512`) | **PASS** |
| **뼈 개수·이름·순서·부모** | Barbarian 41개 100% 일치 (전 skin) | **41 / 41** 100% 일치 (`skins=1`) | **41 / 41** 100% 일치 (`skins=1`) | **PASS** |
| **옮긴 관절 (Rig-local)** | **0개 (0.0 cm)** 1순위 | **0개 이동 (`0.0 cm`)** *(Rig 루트 균일 스케일 `0.84095`만 적용)* | **0개 이동 (`0.0 cm`)** *(Rig 루트 균일 스케일 `0.81634`만 적용)* | **PASS** |
| **애니메이션 개수·이름** | Barbarian 76개 100% 일치 | **76 / 76** 100% 일치 | **76 / 76** 100% 일치 | **PASS** |
| **`1H_Axe` 위치** | `handslot.r` 아래 메시 유지 | `parent=handslot.r` (메시 274 tris) | `parent=handslot.r` (메시 274 tris) | **PASS** |
| **`Hair` 분리 오브젝트** | 별도 오브젝트 `Hair` (3단계 숨김용) | `name=Hair`, `parent=Rig`, `head` 100% 스킨 | `name=Hair`, `parent=Rig`, `head` 100% 스킨 | **PASS** |
| **KayKit 불필요 메시 제거** | 0개 잔존 (`Hat`/`Cape`/방패/`Icosphere` 등) | **0개 잔존** | **0개 잔존** | **PASS** |
| **UV 이음매 법선 연속성** | 갈라짐 0 (툰 외곽선용 Shade Smooth) | Body 공유정점 199개 `min_dot=1.00000` (갈라짐 **0**) / Hair 갈라짐 **0** | Body 공유정점 199개 `min_dot=1.00000` (갈라짐 **0**) / Hair 갈라짐 **0** | **PASS** |

---

## 3. 구현 방식 핵심 메모

1. **관절 0.0 cm 무이동 + `1.65m`/`1.60m` 키 동시 달성**:
   - Barbarian 41개 관절의 로컬 좌표와 76개 동작의 translation 키프레임을 **단 1개도 건드리지 않았습니다**.
   - 대신 Tiby 원본 메시(`Cube` + `Cube.001`)를 임시로 Tiby 자체 리그로 수평 T포즈로 편 뒤 Tiby 25뼈·IK를 완전 삭제하고, 머리와 `Hair`는 100% 균일 스케일 강체로 유지하면서 몸통·팔·다리 메시만 Barbarian 무이동 41뼈 위치에 매끄럽게 맞췄습니다.
   - 마지막에 `Rig` 루트 오브젝트에만 균일 스케일(`0.84095` 남 / `0.81634` 여)을 적용해 월드 키 `1.65m`/`1.60m`와 발바닥 `Z=0`을 맞추면서도 76개 전 동작의 위치 키가 100% 비율 일치하도록 했습니다.
2. **앞머리 정리 및 50° 카메라 눈 가독성 확보**:
   - Tiby 원본의 길고 앞으로 튀어나온 앞머리(`z=4.68~5.26`, `y=-1.45`)를 눈썹 위(`z≈6.02`)로 올리고 앞으로 돌출된 끝을 이마 쪽(`y=-1.16`)으로 당겼으며, 정수리·이마 셸 반경 여유를 확보해 두피 비침을 제거했습니다.
   - 머리카락은 몸과 완전히 분리된 오브젝트 `Hair`로 두고 `head` 뼈 100% 가중치를 부여해 3단계 투구 착용 시 `Show("Hair", false)`로 바로 숨길 수 있습니다.
3. **툰 셰이더용 단색 텍스처·얼굴 512 텍스처·부드러운 법선**:
   - Head UV 아일랜드(224면)를 좌우 비대칭 해제(unmirror)해 전용 `512×512` `FaceMat` 텍스처로 분리하고, 크고 진한 눈·흰 하이라이트·눈썹·코·입을 명암 없이 선명하게 그렸습니다.
   - Body UV(`1024×1024`, `BodyMat`)는 동봉 `Tiby_Texture.png`를 쓰지 않고 `survivor_male_v1`/`survivor_female_v1` 원화 색상으로 영역별 평면 단색(조끼·반팔·벨트/버클·반바지/치마·피부/레깅스·손목보호대·부츠)을 칠했습니다(그늘·AO 0).
   - `Body`·`Hair` 모두 `Shade Smooth` 및 커스텀/샤프 법선 제거를 적용해 GLB 내보내기 후 UV 이음매 공유 정점 199개 전수 법선 내적 `1.00000`(갈라짐 0)을 검증했습니다.

---

## 4. 시각 검수 결과 (직접 열람 확인)

### 비교 시트 (`survivor_male_sd_compare.png`, `survivor_female_sd_compare.png`)
- **50° 게임 카메라**: 현재 TRELLIS.2 `Survivor_Male_V1` 대비 얼굴 윤곽·큰 눈·눈썹·표정과 조끼/벨트/버클/반바지/부츠 색 경계가 훨씬 선명하게 읽힘. 앞머리가 눈을 가리지 않고, 두피·정수리 비침 없음.
- **측면·35°**: 머리카락 높이가 과도하게 솟지 않아 스킨 메시 경계(구르기 회전 중심)가 안정적.
- **경미한 관찰 사항**:
  - `TIBYF.blend`(여자) 측면 스커트 옆 이음매(`z≈2.1` 부근)에 UV 경계 1면이 살구색으로 살짝 비치는 부분이 있음(임시 단색 단계에서는 무해, 추후 의상 파츠/텍스처 다듬기 시 정리 가능).
  - 현재 머리카락은 임시 앞머리 정리 상태이며, 원화 삐죽 머리·포니테일은 추후 별도 헤어 메시로 교체 예정.

### 6동작 중간 프레임 검수 (`survivor_male_sd_poses.png`, `survivor_female_sd_poses.png`)
| 동작 | 정면/측면 관찰 | 판정 |
| :--- | :--- | :---: |
| `Idle` (대기) | 발바닥 접지·비율 자연스럽고 `1H_Axe` 오른손 파지 정상 | 양호 |
| `Walking_A` (걷기) | 보폭·팔다리 교차·어깨·가랑이 변형 매끄러움, 찢어짐·늘어남 없음 | 양호 |
| `Running_B` (달리기) | 팔·다리 크게 벌어지는 프레임에서도 메시 찢어짐·반바지 치마 현상 없음 *(KayKit 원본 동작 그대로라 왼팔이 다소 옆으로 벌어지나 SD 체형에서는 자연스러움)* | 양호 |
| `1H_Melee_Attack_Chop` (공격) | 오른팔 머리 위 타격 시 겨드랑이·어깨 매끄럽고 `Hair` 관통 없음, `1H_Axe` 추종 정상 | 양호 |
| `Dodge_Forward` (대쉬) | 전방 기울기·허리·다리 연결 정상, 정점 튐 없음 | 양호 |
| `Jump_Idle` (구르기 자세) | 웅크린 자세에서 사지 찢어짐·관통 없음, `Hair` 머리 추종 정상 | 양호 |

---

## 5. 다음 단계 (사용자·Claude 검토 대기)
- 비교 시트와 6동작 시트 검토 후, 노트북 Claude 측 Unity 툰 셰이더·외곽선·카메라 점검(`tools/unity.sh look` 등) 또는 3단계(투구·갑옷·무기 파츠 분리) 진행 지시를 기다립니다.
