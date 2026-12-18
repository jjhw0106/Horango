# Horango 4단계 리깅 1단계 보고서 (`survivor_male_v1`)

> 작성 시각: 2026-12-11 09:56 (브랜치 `ai3d-trellis`, 1단계 완료 후 사용자 확인 대기)

## 1. 산출물 경로 (Windows 전체 경로)
- 리깅 GLB: `C:\workspace\02. programming\00. my-project\Horango\.claude\worktrees\ai3d-trellis\art\ai3d\rigged\survivor_male_v1\survivor_male_v1_rigged.glb` (4,460,484 bytes)
- 8포즈 EEVEE 검수 렌더: `C:\workspace\02. programming\00. my-project\Horango\.claude\worktrees\ai3d-trellis\art\ai3d\rigged\survivor_male_v1\survivor_male_v1_poses.png` (1720x1900)
- 리깅·검증·렌더 스크립트:
  - `C:\workspace\02. programming\00. my-project\Horango\.claude\worktrees\ai3d-trellis\art\ai3d\tools\rig\rig_character.py`
  - `C:\workspace\02. programming\00. my-project\Horango\.claude\worktrees\ai3d-trellis\art\ai3d\tools\rig\verify_rig.py`
  - `C:\workspace\02. programming\00. my-project\Horango\.claude\worktrees\ai3d-trellis\art\ai3d\tools\rig\render_poses.py`
  - `C:\workspace\02. programming\00. my-project\Horango\.claude\worktrees\ai3d-trellis\art\ai3d\tools\rig\make_pose_sheet.py`

## 2. GLB 구조 자동 검증 결과 (`verify_rig.py`)
기준 파일 `Barbarian.glb` 및 원본 `survivor_male_v1.glb` 대비 전체 6개 항목 **PASS**:

| 항목 | 기준 (`Barbarian` / 원본) | 결과 (`survivor_male_v1_rigged`) | 판정 |
|---|---|---|---|
| 뼈 개수·이름·순서·부모 | 41개 | 41개 | PASS |
| 애니메이션 개수·이름 | 76개 | 76개 | PASS |
| `1H_Axe` 부모·메시 | `parent=handslot.r` | `parent=handslot.r` | PASS |
| KayKit 불필요 메시 제거 | 0개 잔존 | 0개 잔존 | PASS |
| 본체 삼각형 수 | 4,076 | 4,076 | PASS |
| 텍스처 이미지 수 | 1장 | 1장 | PASS |

- `1H_Axe` 로컬 변환 비교:
  - `translation`: Barbarian `[0, 0.03330930517626057, -1.2071546962033608e-07]` / Rigged `[1.694175999489289e-08, 0.033309318125247955, -1.77898797915077e-07]`
  - `rotation`: Barbarian `[-1.4007341064825596e-07, -1, 1.0331601174584648e-07, 9.11950781556925e-09]` / Rigged `[-1.4007341064825596e-07, -1, 8.429370268459024e-08, 9.11950781556925e-09]`

## 3. 삭제한 KayKit 메시 목록 (12종)
- 신체 메시 (6종): `Barbarian_ArmLeft`, `Barbarian_ArmRight`, `Barbarian_Body`, `Barbarian_Head`, `Barbarian_LegLeft`, `Barbarian_LegRight`
- 의상·소품 메시 (6종): `Barbarian_Hat`, `Barbarian_Cape`, `1H_Axe_Offhand`, `Barbarian_Round_Shield`, `2H_Axe`, `Mug`
- 무기 장착 기준점 `1H_Axe` 1개만 `handslot.r` 아래에 남기고, KayKit 텍스처 의존성을 없애기 위해 무텍스처 단순 머티리얼(`AxeMountMat`)로 교체해 출력 GLB 텍스처를 1장으로 유지함.

## 4. 리깅 구현 참고 및 수정 이력
- `survivor_male_v1.glb`는 GLB UV 심 정점 분리로 비다양체(non-manifold) 모서리가 존재해 Blender 기본 `ARMATURE_AUTO`가 해를 찾지 못함(`zero_weight_fallbacks=4464`). 이를 해결하기 위해 임시 `Rig_A`로 A자세→T자세 변환 후, 원본 `Rig`의 41개 뼈 방향·롤(`roll`)을 그대로 유지한 채 관절 위치만 맞추고 해부학적 구역 제한 기반 가우시안 캡슐 가중치 + 스무딩(`repeat=4`)을 적용함.
- Blender 5.3.1 `export_scene.gltf`가 내보내기 시 `skin[0].joints` 순서를 자체 탐색 순서로 재배열하는 동작을 확인하고, `reorder_glb_skin_joints()` 후처리로 `skin[0].joints`, `inverseBindMatrices`, `JOINTS_0`를 `Barbarian.glb`의 41개 순서와 100% 동일하게 재정렬함.
- 1차 시각 검수에서 `Running_B (Side)`·`PickUp (Side)` 오른쪽 소매 위쪽에 미세한 주름(뒤쪽 머리카락 `head` 고정 마스크가 `|X|<0.34`까지 넓어 어깨 정점 일부를 끌어당긴 현상)을 발견하고, 머리/목 경계를 `|X|<0.18, Z>1.42`로 좁히고 `|X|>0.20, Z<1.48`에서 `head` 가중치를 제거한 뒤 재렌더링하여 해결함.

## 5. EEVEE 8포즈 시각 검수 결과 (`survivor_male_v1_poses.png` 직접 열람)
모든 동작의 중간 프레임(`frame_range` 중앙값)을 `BLENDER_EEVEE` 정면·우측면 2방향으로 렌더링해 직접 확인함.

| 동작 | 정면/측면 상태 | 판정 | 관찰 메모 |
|---|---|---|---|
| `Idle` | 팔·다리·몸통·머리 자연스러움, `1H_Axe` 오른손 파지 정상 | 양호 | 발바닥 접지 정상, 찢어짐·관통 없음 |
| `Walking_A` | 보행 팔·다리 교차·허리 균형 정상, `1H_Axe` 추종 정상 | 양호 | 소매·어깨·가랑이 늘어나거나 뾰족해지는 현상 없음 |
| `Running_B` | 큰 보폭·팔 스윙 정상, `1H_Axe` 우측 손잡이 유지 | 양호 | 1차 검수의 오른쪽 어깨 소매 주름 해소 확인 |
| `1H_Melee_Attack_Chop` | 오른팔 머리 위 타격 자세, `1H_Axe` 날 방향 정상 | 양호 | 겨드랑이·어깨 변형 매끄럽고 머리카락 관통 없음 |
| `Dodge_Forward` | 전방 회피 기울기·상하체 연결 자연스러움, `1H_Axe` 유지 | 양호 | 찢어짐·스파이크 정점 없음 |
| `Jump_Idle` | 양팔 벌린 공중 자세, 다리 비대칭 굽힘 정상 | 양호 | 겨드랑이·몸통 관통 없음 |
| `PickUp` | 상체 숙임·무릎 굽힘 자연스러움, 바닥 접지 양호 | 양호 | 1차 검수의 오른쪽 어깨 소매 주름 해소 확인 |
| `Death_A` | 중간 프레임(낙하 중) 상체·사지·`1H_Axe` 연결 정상 | 양호 | 메시 폭발·늘어남 없음 |

- **경미한 관찰 사항**: `survivor_male_v1` 원본 메시의 반바지 밑단 폭이 넓어 다리가 크게 벌어지는 포즈(`Idle`, `Running_B`, `Jump_Idle`)에서 바지 밑단이 좌우 허벅지를 따라 함께 넓게 펼쳐지나, 메시 찢어짐이나 관통은 없음.

## 6. 다음 단계
- 사용자 검수 후 승인 시 2단계(주인공 교체: `Survivor_Male_V1.glb` 복사, `model_catalog.json` 갱신, `tools/unity.sh check-models` / `test` / `playtest` 검증, `LICENSES.md`·`decisions.md` 기록 및 커밋) 진행.

## 7. 2026-12-14 고침 (Claude) — 사용자 영상 검수 후
사용자 지적: "달리는 자세가 좀비 같다", "무기가 손에서 떨어져 있다". 원인과 고친 곳(`tools/rig/rig_character.py`, 다시 돌리면 같은 결과):

| 문제 | 원인 | 고친 방법 |
|---|---|---|
| 반바지가 치마처럼 벌어짐 (손이 밑단을 잡은 모양) | A자세→T자세로 팔을 들 때, '팔 영역' 상자(\|x\|>0.26, z 0.72~1.44)에 반바지 옆쪽이 들어가 팔과 같이 들림 → T자세 메시에 벌어진 채 굳음 | `in_a_pose_arm()` — 어깨→손끝 선에서 0.14 m 안쪽만 팔로 봄 + 다듬기 뒤 팔 무게 다시 빼기 |
| 무기가 손에서 떠 보임 | 원화가 편 손이라 손가락이 펴져 있음, KayKit 뼈대엔 손가락 뼈 없음 | `curl_fingers_to_fist()` — 손가락을 손바닥 아래로 약 190° 말아 주먹, 말린 중심이 무기 자리(handslot) 근처 |
| 달리기가 좀비 같음 | KayKit 달리기는 둥근 꼬마 몸용이라 팔을 옆·앞으로 벌린 채 거의 안 흔듦 | `rework_run_arms()` — `Running_A`(걷기)·`Running_B`(달리기)의 팔 4개 뼈만 다시 키: 팔을 몸 옆에 내리고 같은 쪽 다리와 반대로 ±32°/±48° 흔들기, 팔꿈치 60°/85° |

- 검사: `verify_rig.py` 6항목 통과(뼈 41·동작 76·`1H_Axe`·삼각형 4,076·텍스처 1), 게임 `check-models` 문제 0, `test` 28/28, `playtest` 통과, `tools/highlight.sh --showcase` 영상으로 확인.
- 나머지 동작(공격·구르기·줍기 등)은 손대지 않음.

---

## 8. 4단계 3단계 완료 — 나머지 생존자 5종 리깅 (2026-12-15)

> 작성 시각: 2026-12-15 16:46 (agy, 브랜치 `ai3d-survivor-rig`, `origin/main` `acd9b48` 기준)  
> 도구: Blender 4.5.17 LTS (`BLENDER_EEVEE_NEXT`) · `art/ai3d/tools/rig/{rig_character.py, verify_rig.py, render_poses.py, make_pose_sheet.py}`  
> 범위: 생존자 5종 리깅·자동 검증·8포즈 시각 검수만 완료(게임 `Resources`·`model_catalog.json`·코드 미수정, push·PR 미실행).

### 8-1. 생존자 5종 실측 · 자동 검증 요약 (`verify_rig.py` 전수 6/6 PASS)

| 모델 | 원본 키 → 리깅 키 (`h_ref=2.186m`) | 원본 → 최종 삼각형 (떠 있는 조각 제거) | 뼈 41개 · 동작 76개 | `1H_Axe` 위치 (부모 · 로컬 T) | 텍스처 | 출력 GLB / 8포즈 렌더 |
| :--- | :---: | :---: | :---: | :--- | :---: | :--- |
| **`survivor_male_v2`** | `1.650m` → `2.203m` | `3,959` → **`3,952`** (**2개 조각 / 7 tris 제거**) | **41/41 · 76/76 PASS** | `handslot.r` (`T=[~0, 0.0333, ~0]`) | 1장 | `art/ai3d/rigged/survivor_male_v2/{survivor_male_v2_rigged.glb, survivor_male_v2_poses.png}` |
| **`survivor_male_v3`** | `1.650m` → `2.209m` | `4,104` → **`4,104`** (0개 제거) | **41/41 · 76/76 PASS** | `handslot.r` (`T=[~0, 0.0333, ~0]`) | 1장 | `art/ai3d/rigged/survivor_male_v3/{survivor_male_v3_rigged.glb, survivor_male_v3_poses.png}` |
| **`survivor_female_v1`** | `1.600m` → `2.181m` | `4,163` → **`4,163`** (0개 제거) | **41/41 · 76/76 PASS** | `handslot.r` (`T=[~0, 0.0333, ~0]`) | 1장 | `art/ai3d/rigged/survivor_female_v1/{survivor_female_v1_rigged.glb, survivor_female_v1_poses.png}` |
| **`survivor_female_v2`** | `1.600m` → `2.186m` | `4,138` → **`4,138`** (0개 제거) | **41/41 · 76/76 PASS** | `handslot.r` (`T=[~0, 0.0333, ~0]`) | 1장 | `art/ai3d/rigged/survivor_female_v2/{survivor_female_v2_rigged.glb, survivor_female_v2_poses.png}` |
| **`survivor_female_v3`** | `1.600m` → `2.176m` | `4,141` → **`4,141`** (0개 제거) | **41/41 · 76/76 PASS** | `handslot.r` (`T=[~0, 0.0333, ~0]`) | 1장 | `art/ai3d/rigged/survivor_female_v3/{survivor_female_v3_rigged.glb, survivor_female_v3_poses.png}` |

- **삭제한 KayKit 메시(5종 공통 12종 + `Icosphere` 미선택)**: `Barbarian_ArmLeft`, `Barbarian_ArmRight`, `Barbarian_Body`, `Barbarian_Head`, `Barbarian_LegLeft`, `Barbarian_LegRight`, `Barbarian_Hat`, `Barbarian_Cape`, `1H_Axe_Offhand`, `Barbarian_Round_Shield`, `2H_Axe`, `Mug` (잔존 0개).
- **떠 있는 조각(`remove_floating_fragments`) 판정 기준**: TRELLIS.2 GLB는 UV 이음매마다 정점이 분리돼 있으므로 임시 bmesh를 `1mm` 용접한 뒤 `BVHTree`로 본체 표면과의 최단 거리가 `> 8mm`이고 `<= 25면`인 진짜 부유 조각만 삭제(소매·땋은 머리·허리 주머니 등 본체에 닿은 부속은 보존). `survivor_male_v2` 머리 옆 부유 조각 **2개(6 tris + 1 tri = 7 tris)**를 제거했고, 나머지 4종은 `> 8mm` 부유 조각 **0개**.

### 8-2. 반바지·치마 가랑이 가중치 개선 전·후 비교 (`art/ai3d/rigged/crotch_fix_compare.png`)
- **원인**: 기존 `clean_t_pose_weights`는 `z < 0.64`만 좌·우 다리를 분리하고, 반바지 상단·가랑이(`z = 0.64~0.82`)에는 `hips`와 반대쪽 `upperleg` 가중치가 스무딩(`repeat=4`)으로 번져 다리를 벌릴 때 반바지 밑단이 가운데로 당겨지며 치마처럼 벌어졌다.
- **개선 (`rig_character.py` `--outfit shorts|skirt`)**:
  - **반바지 (`shorts`: `male_v2/v3`, `female_v2/v3`)**: 가랑이 높이(`z_crotch`)부터 골반 상단(`z_hip + 0.06`)까지 `x > +0.006` / `x < -0.006`으로 좌·우 다리 뼈를 엄격히 분리하고, 가랑이 아래(`z < z_crotch - 0.01`)에서 `hips` 가중치를 제거(스무딩 `repeat=2` 뒤 재차 강제)해 양쪽 바짓단이 각 허벅지를 독립적으로 따라가도록 수정.
  - **치마 (`skirt`: `female_v1`)**: 치마 영역(`z = 0.64 ~ z_hip + 0.14`)에 골반 `hips` 가중치를 높게(`0.58~0.90`) 배정하고 밑단에는 같은 쪽 `upperleg`를 부드럽게 섞어(`0.42` 이하, 좌우 중앙 연속 블렌드) 치마 중앙 찢어짐과 보행/달리기 시 허벅지 관통을 모두 방지.
- **개선 전·후 비교 결과 (`crotch_fix_compare.png` 직접 열람)**:
  - `Idle (Front)` · `Walking_A (Front)` · `Running_B (Front)` · `PickUp (Front)` 4개 동작 모두에서 기존 `survivor_male_v1`(1단계)의 치마형 벌어짐과 `--legacy-crotch`(`z<0.64`만 분리)의 가랑이 안쪽 당김이 사라지고, 좌·우 바짓단이 깔끔한 V자 형태로 분리됨을 확인. `survivor_female_v1` 치마 역시 `Running_B`·`PickUp`에서도 다리 관통 0.

### 8-3. 체형 적응형 리깅 · 포니테일/땋은 머리 보호 및 검수 중 수정 이력
- **적응형 관절 측정**: 기존 `male_v1` 고정 좌표 대신 모델별 목(`z_neck`)·어깨·손끝(`ft_l`)·가랑이(`z_crotch`)·골반 폭(`x_hip`)을 직접 측정해 슬림한 여성 체형(팔 폭 `0.55~0.60m`, 좁은 보폭)에도 정확히 맞도록 개선.
- **포니테일·긴 머리 보호 (`--hair-mode`)**:
  - `survivor_female_v1` (`ponytail_r`): 오른쪽 뒤로 길게 내려온 큰 포니테일(`x < -0.12`, `y > 0.105`)을 `head` 100%로 고정하고 T자세 오른팔(`y <= 0.06`)과 Y 경계로 분리해 팔 움직임에 머리카락이 끌리거나 몸을 뚫지 않게 처리.
  - `survivor_male_v3`·`survivor_female_v2` (`braids`): 머리 위·옆 땋은 머리는 `head` 100%, 앞가슴에 닿는 끝부분은 `head`/`chest` 부드러운 블렌드로 몸 관통 방지.
- **시각 검수 중 발견·수정 3건 (전수 재검수 통과)**:
  1. 1차 검수에서 `survivor_male_v2`·`survivor_male_v3` 팔꿈치/손목보호대 하단 2~3정점이 A→T `clean_a_pose_weights`의 비팔 제거 마스크에 걸려 스파이크 발생 → 비팔 제거 범위를 반바지/허리 영역(`z < z_hip + 0.30` & `|x| < x_torso_max + 0.03`)으로 한정해 완전 해소.
  2. 1차 검수에서 `survivor_female_v1` T자세 오른팔 뒷면 일부가 `ponytail_r` 마스크(`y > 0.03`)에 겹쳐 팔↔포니테일 리본 발생 → 포니테일 경계를 `y > 0.105`·`z > z_neck + 0.06`으로 분리해 완전 해소.
  3. `survivor_male_v3` 가중치 정리 후 무가중치 정점이 남아 `reorder_glb_skin_joints`에서 `JOINTS_0` 범위 초과 발생 → `clean_a_pose_weights`/`clean_t_pose_weights` 끝에 `ensure_all_vertices_weighted` 재호출 추가해 해소.

### 8-4. 5종 EEVEE 8포즈 최종 시각 검수 (전 5장 직접 열람)

| 모델 | 8포즈 (`Idle`, `Walking_A`, `Running_B`, `1H_Melee_Attack_Chop`, `Dodge_Forward`, `Jump_Idle`, `PickUp`, `Death_A`) 관찰 | 판정 |
| :--- | :--- | :---: |
| **`survivor_male_v2`** | 반바지 좌·우 분리 깔끔, 팔·어깨 스파이크 0, `1H_Axe` 오른주먹 파지·`Running_B` 팔 흔들기 자연스러움, 부유 조각 제거 확인 | **양호** |
| **`survivor_male_v3`** | 레게/땋은 머리·깃털 머리띠 `head` 추종 정상(관통 0), 십자 조끼·반바지·팔꿈치 변형 매끄러움, `1H_Axe` 정상 | **양호** |
| **`survivor_female_v1`** | 큰 사이드 포니테일 `head` 추종 정상(팔 끌림·몸 관통 0), 치마 골반 가중치로 `Running_B`·`PickUp` 다리 관통 0, `1H_Axe` 정상 | **양호** |
| **`survivor_female_v2`** | 양갈래 땋은 머리·청록 숄·반바지·니삭스 8포즈 전수 찢어짐/관통 0, `1H_Axe` 정상 | **양호** |
| **`survivor_female_v3`** | 단발 머리·어깨 망토·허리 주머니·반바지·털부츠 8포즈 전수 찢어짐/관통 0, `1H_Axe` 정상 | **양호** |

---

## 9. `survivor_male_v1` 재리깅 — 가랑이 가중치 개선 적용 (2026-12-16)

> 작성 시각: 2026-12-16 13:08 (agy, 브랜치 `ai3d-survivor-rig`)  
> 입력: 이 브랜치 원본 `art/ai3d/characters/survivor_male_v1/survivor_male_v1.glb` (`ai3d-env-fix` 색 보정본 미사용, 게임 현행 V1과 겉모습·텍스처 동일)  
> 도구·옵션: `art/ai3d/tools/rig/rig_character.py --outfit shorts --hair-mode short --floater-dist-mm 0` (Blender 4.5.17 LTS)  
> 범위: `art/ai3d/rigged/survivor_male_v1/` 갱신·비교 시트·보고서만 완료(`unity/` 미수정, push·PR 미실행).

### 9-1. 실측 · 자동 검증 결과 (`verify_rig.py` 6/6 PASS)

| 항목 | 기준 (`Barbarian` / 원본 V1) | 결과 (`survivor_male_v1_rigged`) | 판정 |
|---|---|---|---|
| 뼈 개수·이름·순서·부모 | 41개 | 41개 | **PASS** |
| 애니메이션 개수·이름 | 76개 | 76개 | **PASS** |
| `1H_Axe` 부모·메시 | `parent=handslot.r` | `parent=handslot.r` | **PASS** |
| KayKit 불필요 메시 제거 | 0개 잔존 | 0개 잔존 (12종 삭제) | **PASS** |
| 본체 삼각형 수 | 4,076 | 4,076 (원본 그대로) | **PASS** |
| 텍스처 이미지 수 | 1장 | 1장 (원본 그대로) | **PASS** |
| 키 · 발바닥 `Z=0` · 앞 방향 | 원본 `1.650m` → 게임 현행 `h=2.204m`, `Z=0.0` | 원본 `1.650m` → `h=2.197m`, `Z=0.0000`, 앞 방향 동일 | **PASS** |

- 산출물:
  - `art/ai3d/rigged/survivor_male_v1/survivor_male_v1_rigged.glb` (4,457,596 bytes)
  - `art/ai3d/rigged/survivor_male_v1/survivor_male_v1_poses.png` (1720×1900, 8포즈 정면·우측면)
  - `art/ai3d/rigged/survivor_male_v1/v1_crotch_fix_compare.png` (1730×1040, 게임 현행 이전 V1 vs 재리깅 후 `Idle`·`Walking_A`·`Running_B`·`PickUp` 정면 비교)

### 9-2. 검수 중 발견·보정 및 전·후 시각 검수 결과
- **1차 검수 발견·수정 (`rig_character.py` `measure_a_pose_landmarks`)**: 적응형 목 높이 탐색 상한이 `1.62`까지 열려 있어 V1의 좁은 윗얼굴 구간으로 `z_neck`이 `1.540`까지 올라가고, 그 여파로 어깨 중심 `sh_l.z`가 실제(`1.30m`)보다 높은 `1.427m`로 측정되어 `Idle`/`Walking_A`에서 팔이 과하게 벌어지고 `PickUp` 오른쪽 소매에 미세한 접힘이 생겼다. 목 탐색 상한을 `1.52`로 조정하고 어깨 중심을 실제 팔 뿌리 구간(`1.18~min(z_neck-0.02, 1.43)`)에서 직접 측정하도록 보정(`z_neck=1.420`, `sh_l=(0.250, 1.296)`, `ft_l=(0.743, 0.887)`)한 뒤 재리깅·재렌더하여 완전 해소했다.
- **전·후 비교 시트 (`v1_crotch_fix_compare.png`) 직접 열람 결과**:
  - `Idle` · `Walking_A` · `Running_B` · `PickUp` 정면 4동작 모두에서 이전 게임 현행 V1의 가랑이 안쪽 늘어남·치마형 벌어짐이 해소되어 좌·우 바짓단이 각 허벅지를 독립적으로 따라가며 깔끔한 V자 분리를 유지함.
  - 팔 휴식 각도·오른주먹 `1H_Axe` 파지·`Running_B` 팔 흔들기·소매/어깨 변형 모두 기존 V1과 동등 이상으로 자연스러움.
- **8포즈 전체 (`survivor_male_v1_poses.png`) 직접 열람 결과**: `Idle`, `Walking_A`, `Running_B`, `1H_Melee_Attack_Chop`, `Dodge_Forward`, `Jump_Idle`, `PickUp`, `Death_A` 전 16컷 찢어짐·관통·스파이크 0, **양호**.

---

## 10. A3 주인공 기본 몸 (`hero_base_v1`, 지시서 9절) (2026-12-18)

> 작성 시각: 2026-12-18 11:20 (agy, 브랜치 `ai3d-hero-base`, `ai3d-equipment-a2` `80bf7c5` 기준 분기)  
> 원화: `conceptArt/characters/hero_base_body/hero_base_body_sheet16.webp` (1600×1600, 4×4칸; 원화 미수정) → 6칸 추출·1024×1024 저장(`art/ai3d/characters/hero_base/input/`)  
> 도구: TRELLIS.2 `1024_cascade` (상업 안전, 16시드 0~15, 2048px·6000 tris, `peak_vram=21,640 MiB`) · `texfix.py` (`--project 1.0 --delight 1.0 --palette 0.6`) · Blender 4.5.17 LTS · `art/ai3d/tools/rig/rig_hero_base.py` (`rig_character.py` V1 공정 재사용) · `verify_rig.py` · `forge.py`

### 10-1. 후보 선정 및 텍스처 보정 (`art/ai3d/characters/hero_base/selection.json`)
- **후보 16종 중 4종(`s9`, `s0`, `s2`, `s1`)이 정상 입체 생성**(`Y/Z = 0.221~0.246`), 나머지 12종은 평면화(`Y/Z <= 0.05`) 탈락.
- **최종 선정: `hero_base_1024_s9`** (자동 1위 `score=0.7780`, `iou=0.938`, `pal_de=8.0`, `dL=-3.6`, `Y/Z=0.221`).
  - 선정 이유: 정면·측면(배 돌출/납작함 없이 원화 옆모습 두께와 일치)·후면(등·뒤통수 얼룩 없음) 모두 원화 3면과 가장 일치함(`s0` 등 직사각 얼룩, `s2` 등 줄무늬, `s1` 등 암화).
- **`texfix` (`--project 1.0 --delight 1.0 --palette 0.6`) 리깅 전 적용**: `align_iou=0.945`, 적용 후 `measure/analyze` 수치 **`iou=0.938, pal_de=4.6, dL=+0.8, shade_corr=0.131, sharp_ratio=0.81`** (전 항목 합격; 옆·뒤 투영 늘어남 없어 `--project 1.0` 채택).

### 10-2. 모델·리깅 실측 및 `verify_rig.py` 6항목 결과
- 산출물:
  - 리깅 GLB: `art/ai3d/rigged/hero_base_v1.glb` (`4,584,704 bytes`)
  - 원화 대 모델 4뷰 비교: `art/ai3d/characters/hero_base/hero_base_compare.png` (`1658×822`, 정면·좌향 측면·후면·35° 내려다보기)
  - 8포즈 검수 시트: `art/ai3d/characters/hero_base/hero_base_poses.png` (`1720×1900`, `Idle`·`Running_A`·`Running_B`·`1H_Melee_Attack_Chop`·`Dodge_Forward`·`Hit_A`·`Death_A`·`Walking_A` 정면·우측면)
- 메시 구성 (3메시, 모두 `Rig` 단일 Armature 스킨, `Shade Smooth`):
  - `Body`: **`3,126 tris`** (목 아래 전부, 목 절단면 `z=1.6626` 상단 안쪽 숨김 턱 + `head`/`chest` 부드러운 목 가중치 전환, 반바지 좌·우 다리 분리, 주먹 쥐기, `Running_A/B` 팔 재키잉 적용)
  - `Head`: **`1,014 tris`** (목 위 민머리 얼굴, 하단 절단면 목 안쪽 숨김, `head` 뼈 100%)
  - **`Body + Head` 합계: `4,140 tris`** (기준 `3,000~4,500` 충족)
  - `Hair`: **`520 tris`** (기준 `300~800` 충족; 두피 위 `min=0.74cm, p50=1.03cm, max=1.37cm` 간격, 이마선·귀 위 컷 + 뒷머리 목덜미 덮음, `#5A3A22` 정점색 `COLOR_0` 사용으로 추가 이미지 텍스처 0장, `head` 뼈 100%)
- 키·바닥: `h_ref=2.1863` 기준 `Body+Head` 키 `2.2190` / `Hair` 포함 `2.2353` (게임 스케일 `1.65m`, `1cm = 0.013547` 리그 단위), 발바닥 `Z = 0.00000`.
- 유지 마운트: `1H_Axe` (`parent=handslot.r`, `AxeMountMat`), `Barbarian_Hat` (`parent=head`, 빈 노드), `Barbarian_Cape` (`parent=chest`, 빈 노드).

| 항목 | 기준 (`Barbarian` / A3 지시서) | 결과 (`hero_base_v1`) | 판정 |
|---|---|---|---|
| 뼈 개수·이름·순서·부모 | 41개 | 41개 (`Skin[0]` 완전 일치) | **PASS** |
| 애니메이션 개수·이름 | 76개 (Legacy) | 76개 | **PASS** |
| `1H_Axe` 부모·메시 | `parent=handslot.r` | `parent=handslot.r` (로컬 T·R 일치) | **PASS** |
| KayKit 불필요 메시 제거 | 0개 잔존 (유지: `Barbarian_Hat`, `Barbarian_Cape`) | 0개 잔존 (`Barbarian_Hat`/`Barbarian_Cape` 빈 노드 유지) | **PASS** |
| 본체 삼각형 수 | `Body+Head` 3,000~4,500 / `Hair` 300~800 | `4,660` (`Body:3126 + Head:1014 + Hair:520`) | **PASS** |
| 텍스처 이미지 수 | 1장 (1024px) | 1장 (`1024×1024` Base Color) | **PASS** |

### 10-3. 8포즈 시각 검수 (`hero_base_poses.png` 직접 열람)
- `Idle`, `Running_A`, `Running_B`, `1H_Melee_Attack_Chop`, `Dodge_Forward`, `Hit_A`, `Death_A`, `Walking_A` 전 16컷 확인:
  - 겨드랑이·가랑이 찢어짐 **0**, 반바지 좌·우 깔끔 분리, 주먹 쥐기·`1H_Axe` 파지 정상, 목 경계(`Body`↔`Head`) 전 포즈 벌어짐 **0**, `Hair` 이마·귀 위 깔끔 정착.

### 10-4. `forge` 장비 뚫림 비교 (`hero_base_v1` vs `V1`)
`forge.py`에 다중 스킨 메시(`Body`+`Head`+`Hair`) 지원 추가 후 A2 묶음 1 `stone_axe.glb` (12동작)와 `wood_shield.glb` (12동작 + 막기 3동작 = 15동작) 장착 검사 결과:

| 동작 | `stone_axe` V1 (뚫림 점@프레임) | `stone_axe` `hero_base_v1` | `wood_shield` V1 | `wood_shield` `hero_base_v1` |
|---|---:|---:|---:|---:|
| `Idle` | 0 | **0** | 0 | **0** |
| `Walking_A` | 0 | **0** | 0 | **0** |
| `Running_A` | 4@5 | **4@10** | 0 | **0** |
| `Running_B` | 41@15 | **28@15** | 0 | **0** |
| `1H_Melee_Attack_Chop` | 2@15 | **0** | 0 | **0** |
| `1H_Melee_Attack_Slice_Horizontal` | 6@15 | **0** | 0 | **0** |
| `1H_Melee_Attack_Stab` | 7@20 | **0** | 0 | **0** |
| `1H_Ranged_Shoot` | 1@0 | **0** | 0 | **0** |
| `PickUp` | 0 | **0** | 0 | **0** |
| `Hit_A` | 0 | **0** | 0 | **0** |
| `Death_A` | 0 | **0** | 0 | **0** |
| `Jump_Idle` | 6@0 | **0** | 0 | **0** |
| `Block` / `Blocking` / `Block_Hit` | - | - | 0 / 0 / 0 | **0 / 0 / 0** |
| **뚫림 동작 수 (경고 수)** | **7개 (경고 1)** | **2개 (경고 1)** | **0개 (경고 0)** | **0개 (경고 0)** |

- `stone_axe`: 4.5등신 체형 전환으로 공격 3종(`Chop`/`Slice_Horizontal`/`Stab`)·`1H_Ranged_Shoot`·`Jump_Idle` 뚫림이 모두 `0`으로 해소되었고, `Running_B` 최악 뚫림도 `41점 → 28점`으로 크게 감소함.
- `wood_shield`: 15동작 전체 뚫림 `0`, 경고 `0` 유지.

### 10-5. 남은 문제 및 참고
1. **측면 얇은 외곽선 자국**: TRELLIS.2 원본(`hero_base_1024_s9`)에 2D 원화 외곽선에서 유래한 얇은 세로 갈색 선이 팔·다리 측면에 일부 남아 있음(정면·후면·35° 게임 시점에서는 눈에 잘 띄지 않으나, 필요 시 측면 텍스처 인페인팅으로 추가 정돈 가능).
2. **`Running_A/B` 무기 스침**: `stone_axe`는 `Running_B` 15프레임(28점: `head` 18, `chest` 10)과 `Running_A` 10프레임(4점)에서만 스침. 향후 KayKit 원 도끼 기준선(`weapon_clip_baseline`)과 비교해 허용 기준 확정 예정.
3. **방패 왼손 거리**: `SHIELD_LOCAL`(KayKit 방패 행렬) 기준이라 `Blocking` 시 왼주먹과 방패 손잡이 사이에 수 cm 여유가 보임(뚫림 0). 향후 새 몸 기준 `SHIELD_LOCAL` 미세 조정 검토 가능.
4. **뼈 관절 위치 안내**: `rig_character.py`(V1 공정)의 `fit_barbarian_rig_to_tpose`로 41뼈 이름·부모·순서·방향·롤을 보존한 채 4.5등신 관절 위치에 맞춤(KayKit 원본 0.40m 골반 위치 그대로 두면 4.5등신 76동작이 깨지므로 V1과 동일한 `h_ref`+관절 맞춤 방식 유지).

### 10-6. `v1.1` 개선 — 측면 외곽선 제거(`texfix --deline`) 및 목 경계 법선 정합 (2026-12-18)
- **`texfix.py` `--deline` 옵션 추가**: 정면(`N.z > 0.5`, 눈·눈썹·입·반바지 허리선 등 의도한 선)은 보호하고, 측면 실루엣 윤곽선 리본(`|N.z| < 0.42`)·턱/목 밑 접힘선(`N.y < -0.35 & N.z < 0.45`) 및 가는 어두운 선(주변 대비 `L` 강하)을 검출해 같은 UV 섬 안의 깨끗한 이웃 색으로 보간(`texels_detected=279,971`, `texels_filled=279,921`).
- **목 경계 법선 정합 (`rig_hero_base.py`)**: `Body`/`Head` 분리 직후 절단선(`z_cut ± 3.5cm`) 정점 법선을 분리 전 단일 메시의 매끄러운 정점 법선으로 고정(`normals_split_custom_set_from_vertices`)해 목 안쪽 숨김 턱으로 인한 어두운 음영선 제거.
- **검증 및 전후 비교**:
  - `art/ai3d/rigged/hero_base_v1.glb` 덮어쓰기 (`4,531,768 bytes`, 뼈 41/41·동작 76/76·`Body:3126 + Head:1014 + Hair:520 = 4,660 tris`·텍스처 1장 1024×1024 — `verify_rig.py` 6/6 **PASS**).
  - 전후 비교 시트 [hero_base_deline_compare.png](../characters/hero_base/hero_base_deline_compare.png) (`1678×820`) 및 갱신된 `hero_base_compare.png`·`hero_base_poses.png` 직접 열람: 측면 갈색 세로줄(머리·목·팔·반바지·다리)·뒤통수 목선·목 경계 어두운 선 해소 확인, 정면 이목구비·허리선 유지 확인.




