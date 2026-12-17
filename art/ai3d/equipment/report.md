V1 기준(ai3d-survivor-rig 7359adc). 주인공 새 디자인 확정 후 간격·뚫림 재검사 예정

# 6단계 장비 19종(무기 13·방어구 6) 작업 보고서 (`ai3d-equipment`)

- **작성 시각**: 2026-12-17
- **대상 저장소 / 브랜치**: `Horango` / `ai3d-equipment` (`63a5964` 기반)
- **진행 상태**: **시험 2종(`stone_axe`, `hide_helmet`) 3D 생성·후처리·V1 착용/76동작 뚫림 검증·육안 검수 완료 (2/19)** — 나머지 17종 원화 생성 대기(이미지 생성 쿼터 확인 예정)

---

## 1. 기준 몸체 GLB 실측 (`v1_rigged.glb`, 커밋 `7359adc` 추출)

저장소 밖 `/mnt/c/workspace/00. tools/work/equip/v1_rigged.glb` (`4,457,596 bytes`, 저장소 미커밋)에서 직접 읽은 값:

- **뼈 개수**: `41개` (`root`, `hips`, `spine`, `chest`, `head`, `upperarm.l/r`, `lowerarm.l/r`, `wrist.l/r`, `hand.l/r`, `handslot.l/r`, `upperleg.l/r`, `lowerleg.l/r`, `foot.l/r`, `toes.l/r` 외 IK 보조뼈)
- **동작 개수**: `76개` (지시서 4-2 필수 12동작 `Idle`, `Walking_A`, `Running_A`, `Running_B`, `1H_Melee_Attack_Chop`, `1H_Melee_Attack_Slice_Horizontal`, `1H_Melee_Attack_Stab`, `1H_Ranged_Shoot`, `PickUp`, `Hit_A`, `Death_A`, `Jump_Idle` 전원 존재 확인)
- **모델 단위 크기 (Blender World, 앞 = `-Y` / glTF `+Z`)**:
  - 본체 `survivor_male_v1` 바운딩박스: `X=[-0.9658, 0.9666]`, `Y=[-0.3173, 0.3326]`, `Z=[0.0000, 2.1969]` (`h = 2.1969`, 게임 1.65m 기준 배율 `1.3315x`)
  - 머리 영역(`Z > 1.47`, 목 위) 바운딩박스: `X=[-0.310, 0.314]`, `Y=[-0.317, 0.333]`, `Z=[1.472, 2.197]`
- **장비 부착 대상 뼈 좌표 (Blender World Rest)**:

| 파츠 이름 (고정) | 부착 뼈 (부모) | 뼈 Head (X, Y, Z) | 뼈 Tail (X, Y, Z) |
|---|---|---|---|
| `Helmet` | `head` (`chest`) | `(0.0000, -0.0292, 1.4200)` | `(0.0000, -0.0292, 1.6296)` |
| `Armor_Chest` | `chest` (`spine`) | `(0.0000, -0.0292, 1.2104)` | `(0.0000, -0.0292, 1.4200)` |
| `Armor_Shoulder.l` | `upperarm.l` (`chest`) | `(0.2500, 0.0008, 1.3451)` | `(0.5383, 0.0174, 1.3451)` |
| `Armor_Shoulder.r` | `upperarm.r` (`chest`) | `(-0.2500, 0.0008, 1.3451)` | `(-0.5383, 0.0174, 1.3451)` |
| `Armor_Waist` | `hips` (`root`) | `(0.0000, -0.0292, 0.8600)` | `(0.0000, -0.0292, 1.0200)` |
| 무기 기준점 | `handslot.r` (`hand.r`) | `(-0.9525, 0.0039, 1.3037)` | `(-0.9525, -0.0972, 1.3037)` |

- `1H_Axe` 기준 마운트: `parent=Rig(BONE: handslot.r)`, `loc=(0.0, -0.0678, 0.0)`, 로컬 `Z=[-0.273, +0.971]`(자루/날 `+Z`), 로컬 `X=[-0.589, +0.125]`(날 `-X`, 따라서 Stage 6 `+X` 날 무기는 `180° Z` 회전 정렬).

---

## 2. 장비 19종 완료 현황표 (2/19 완료)

| ID | 분류 | 확정 원화 / 선정 이유 | 3D 후보 선정 | 삼각형 | 크기 (게임 m / 모델 u) | 원점·축 / 부착 뼈 | 텍스처·노멀 | 착용·뚫림 검증 | 비교 시트 | 상태 |
|---|---|---|---|---:|---|---|---|---|---|---|
| `stone_axe` | 무기(한손) | `stone_axe_front.png` (시안 B 확정: 각진 부싯돌 날·가죽 감은 손잡이 실루엣 뚜렷) | TRELLIS.2 5후보 중 `c3_1024_rem0_s202` | `680` (규격 300~800) | `0.307×0.104×0.650m` (`Z=0.65m`) | 원점=손잡이(`grip_z=0.23`), `+Z` 자루, `+X` 날 / `handslot.r` | `512px` Base Color 1장, `normal_splits=0`, `Shade Smooth` | `Idle` 바닥여유 `0.4275m`(안 끌림), `Chop` 머리여유 `0.2815m`(간섭 0프레임), 오른주먹 정밀 파지 육안 PASS | `art/ai3d/equipment/stone_axe/stone_axe_compare.png` | **완료** |
| `hide_helmet` | 방어구(투구) | `hide_helmet_front.png` (시안 A 확정: 둥근 가죽 돔·십자 바느질·짧은 귀덮개, 얼굴 개방) | TRELLIS.2 5후보 중 `c2_1024_rem0_s101` (속 빈 돔) → Voxel Remesh + EMIT 베이크 | `900` (규격 500~1,200) | `0.682×0.671×0.614m` (`0.908×0.893×0.818u`) | 오브젝트 `Helmet`, 원점=`head` 뼈 머리 `(0,-0.0292,1.42)` / `head` | `512px` Base Color 1장, `bnd=0`, `nonman=0`, `normal_splits=0`, `Shade Smooth` | **필수 12동작 12/12 PASS (0 뚫림)**; 76동작 531프레임 전수 몸→투구 0, 극단 비필수 8동작 11프레임만 귀덮개 끝 1~2정점 스침 | `art/ai3d/equipment/hide_helmet/hide_helmet_compare.png` | **완료** |

- **미생성 17종**: 무기 12종(`stone_pickaxe`, `stone_spear`, `bone_club`, `wood_bow`, `arrow`, `bone_spear`, `fang_dagger`, `bone_bow`, `amber_staff`, `obsidian_axe`, `obsidian_spear`, `lava_hammer`), 방어구 5종(`bone_helmet`, `scale_helmet`, `hide_armor`, `bone_armor`, `scale_armor`) — 이미지 생성 쿼터 확인 후 이어서 진행.

---

## 3. 시험 2종 상세 검증 기록

### 3-1. `stone_axe` (`art/ai3d/equipment/stone_axe/stone_axe.glb`, `554,352 bytes`)
- **후보 탐색**: TRELLIS.2 `1024_cascade` + `512` 총 5후보 생성(`peak VRAM 44,118 MiB`, 4뷰 그리드 육안 비교) → `c3_1024_rem0_s202.glb` 선정(각진 부싯돌 날·결속 끈·손잡이 비율 최우수).
- **후처리 (`art/ai3d/tools/equip_postprocess_weapon.py`)**:
  - `tris=680`, `bnd=12`, `dims=[0.3074, 0.1042, 0.6500]m`, `bbox=[-0.1066,-0.0521,-0.1495] ~ [0.2008,0.0521,0.5005]` (원점=가죽 손잡이 중앙 `grip_z_frac=0.23`), `512px` Base Color 1장(`gamma=0.93, gain=[1.03,1.08,1.12]`), `Shade Smooth`, `normal_splits=0`.
- **V1 착용 검증 (`art/ai3d/tools/equip_weapon_render.py`)**:
  - `Idle` 정·측면: `idle_weapon_z_min_m = 0.4275m` (`idle_drags_ground = false`), 오른주먹이 가죽 손잡이 정중앙을 감싸며 돌날이 앞/아래 정방향 향함.
  - `Walking_A` 정·측면: 팔 흔들림 추종 정상, 몸통 관통 없음.
  - `1H_Melee_Attack_Chop` 정·측면: `chop_min_head_clearance_m = 0.2815m`, `chop_head_overlap_frames = 0`.

### 3-2. `hide_helmet` (`art/ai3d/equipment/hide_helmet/hide_helmet.glb`, `228,024 bytes`)
- **후보 탐색**: TRELLIS.2 5후보 생성 및 4뷰 그리드 육안 비교 → `c2_1024_rem0_s101.glb` 선정(원본부터 속이 빈 오픈페이스 가죽 돔, 좌우 대칭, 검정 얼룩 없음).
- **후처리 및 뚫림 개선 (`art/ai3d/tools/equip_fit_helmet.py --already-hollow`)**:
  - 1차(원본 메시 직접 맞춤): 원본 TRELLIS.2 단순화 메시에 비다양체 모서리(`nonman=26`)·열린 모서리(`bnd=20`)가 남아 뚫림 검사에서 허위 홀짝 판정(매 프레임 7정점) 및 내벽 돌출 발생.
  - 2차(`Voxel Remesh(0.012)` + `Decimate(900)` + `Cycles EMIT` 텍스처 베이크 + 양방향 BVH 강체 확장): 완전 폐곡면(`tris=900, bnd=0, nonman=0, normal_splits=0`)으로 정리해 텍스처 손실 없이 내벽 돌출 완전 제거.
  - 최종 규격: 오브젝트 `Helmet`, `head` 뼈 로컬 원점(`(0, -0.0292, 1.42)`), `bbox_local=[-0.4521,-0.3867,0.1300] ~ [0.4558,0.5063,0.9477]`, `512px` Base Color 1장(`gamma=0.81, gain=[1.14,1.18,1.25]`), `Shade Smooth`.
  - 육안 검수(`hide_helmet_compare.png`): 눈썹·눈·코·입 완전 개방, 머리카락 전방향 비돌출, 목 위·어깨 위 여유 확보.

#### `hide_helmet` 4-2 자동 뚫림 검사 결과 (`equip_clip_check.py`, 76동작 × 5프레임 = 531프레임, 30.07초)

- **필수 12동작 판정**: **12/12 PASS (최대 뚫림 정점 0)**

| 필수 동작 | 검사 프레임 | 최대 뚫림 정점 | 판정 |
|---|---:|---:|:---:|
| `Idle` | 6 | 0 | PASS |
| `Walking_A` | 6 | 0 | PASS |
| `Running_A` | 5 | 0 | PASS |
| `Running_B` | 7 | 0 | PASS |
| `1H_Melee_Attack_Chop` | 6 | 0 | PASS |
| `1H_Melee_Attack_Slice_Horizontal` | 6 | 0 | PASS |
| `1H_Melee_Attack_Stab` | 9 | 0 | PASS |
| `1H_Ranged_Shoot` | 6 | 0 | PASS |
| `PickUp` | 8 | 0 | PASS |
| `Hit_A` | 5 | 0 | PASS |
| `Death_A` | 5 | 0 | PASS |
| `Jump_Idle` | 6 | 0 | PASS |

- **전체 76동작(531프레임) 상세**:
  - `몸→방어구`(머리카락·머리 튀어나옴): **531/531 프레임 전수 0**.
  - `방어구→몸`: 68/76 동작(520/531 프레임) 0. 비필수 극단 자세 8동작 11프레임에서만 귀덮개 끝 1~2정점이 어깨/목깃 부근을 미세 스침(`Death_B` f45:2/f60:1/f63:1, `Death_B_Pose` f0:1, `Jump_Full_Long` f45:1, `Jump_Land` f5:1, `Lie_Down` f10:1, `Lie_StandUp` f35:2/f40:1, `Running_Strafe_Left` f5:1, `Sit_Chair_Down` f10:1).

---

## 4. 구축·보강된 도구 스크립트 (`art/ai3d/tools/`)

1. `art/ai3d/tools/commercial_safe_export.py` — 단색 배경 내부 마스킹(`diff<=5, chroma<=3, area>=40`) 및 열린 구멍 봉합(`max_hole_perimeter`) 보강.
2. `art/ai3d/tools/equip_postprocess_weapon.py` — 무기 축 정렬(`+Z` 자루, `+X` 날), 손잡이 원점(`grip_z_frac`), 규격 길이·삼각형·512px Base Color·`Shade Smooth`(노멀 쪼개짐 0) 자동화.
3. `art/ai3d/tools/equip_fit_helmet.py` — V1 `head` 뼈 기준 투구 맞춤, `--already-hollow` 시 Voxel Remesh + EMIT 베이크로 완전 폐곡면(`bnd=0, nonman=0`)화 및 양방향 BVH 강체 여유 확장, 단독·착용·근접 9컷 렌더.
4. `art/ai3d/tools/equip_clip_check.py` — 5개 방어구 파츠 × 76동작 5프레임 간격 BVH 3-광선 양방향 자동 뚫림 검사.
5. `art/ai3d/tools/equip_weapon_render.py` — `handslot.r` 무기 부착(`1H_Axe` 기준 `matrix_parent_inverse` + `180° Z` 정렬), `Idle`/`Walking_A`/`Chop` 6컷 렌더 + 바닥·머리 간섭 수치화.
6. `art/ai3d/tools/equip_combo16_render.py` — 머리 4 × 몸 4 = 16조합 45° 쿼터뷰 일괄 렌더러.
