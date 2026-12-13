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
