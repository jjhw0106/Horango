V1 기준(ai3d-survivor-rig 7359adc). 주인공 새 디자인 확정 후 간격·뚫림 재검사 예정

# 6단계 장비 19종(무기 13·방어구 6) 작업 보고서 (`ai3d-equipment`)

- **작성 시각**: 2026-12-17
- **대상 저장소 / 브랜치**: `Horango` / `ai3d-equipment` (`63a5964` 기반)
- **현재 단계**: **1차 멈춤 — 시험 2종(`stone_axe`, `hide_helmet`) 원화 시안 생성 + 검증/렌더 스크립트 선구축·셀프테스트 완료** (사용자 시안 확정 대기)

---

## 1. 기준 몸체 GLB 실측 (`v1_rigged.glb`, 커밋 `7359adc` 추출)

저장소 밖 `/mnt/c/workspace/00. tools/work/equip/v1_rigged.glb` (`4,457,596 bytes`, 저장소 미커밋)에서 직접 읽은 값:

- **뼈 개수**: `41개` (`root`, `hips`, `spine`, `chest`, `head`, `upperarm.l/r`, `lowerarm.l/r`, `wrist.l/r`, `hand.l/r`, `handslot.l/r`, `upperleg.l/r`, `lowerleg.l/r`, `foot.l/r`, `toes.l/r` 외 IK 보조뼈)
- **동작 개수**: `76개` (지시서 4-2 필수 12동작 `Idle`, `Walking_A`, `Running_A`, `Running_B`, `1H_Melee_Attack_Chop`, `1H_Melee_Attack_Slice_Horizontal`, `1H_Melee_Attack_Stab`, `1H_Ranged_Shoot`, `PickUp`, `Hit_A`, `Death_A`, `Jump_Idle` 전원 존재 확인)
- **모델 단위 크기 (Blender World, 앞 = `-Y` / glTF `+Z`)**:
  - 본체 `survivor_male_v1` 바운딩박스: `X=[-0.9658, 0.9666]`, `Y=[-0.3173, 0.3326]`, `Z=[0.0000, 2.1969]` (`h = 2.1969`, 게임 1.65m 기준 배율 `1.3315x`)
  - 머리 영역(`Z > 1.42`) 바운딩박스: `X=[-0.5723, 0.5620]`, `Y=[-0.3173, 0.3326]`, `Z=[1.4203, 2.1969]`
- **장비 부착 대상 뼈 좌표 (Blender World Rest)**:

| 파츠 이름 (고정) | 부착 뼈 (부모) | 뼈 Head (X, Y, Z) | 뼈 Tail (X, Y, Z) |
|---|---|---|---|
| `Helmet` | `head` (`chest`) | `(0.0000, -0.0292, 1.4200)` | `(0.0000, -0.0292, 1.6296)` |
| `Armor_Chest` | `chest` (`spine`) | `(0.0000, -0.0292, 1.2104)` | `(0.0000, -0.0292, 1.4200)` |
| `Armor_Shoulder.l` | `upperarm.l` (`chest`) | `(0.2500, 0.0008, 1.3451)` | `(0.5383, 0.0174, 1.3451)` |
| `Armor_Shoulder.r` | `upperarm.r` (`chest`) | `(-0.2500, 0.0008, 1.3451)` | `(-0.5383, 0.0174, 1.3451)` |
| `Armor_Waist` | `hips` (`root`) | `(0.0000, -0.0292, 0.8600)` | `(0.0000, -0.0292, 1.0200)` |
| 무기 기준점 | `handslot.r` (`hand.r`) | `(-0.9525, 0.0039, 1.3037)` | `(-0.9525, -0.0972, 1.3037)` |

- `1H_Axe` 기준 마운트: `parent=Rig(BONE: handslot.r)`, `loc=(0.0, -0.0678, 0.0)`, 로컬 `Z=[-0.273, +0.971]`(자루/날 `+Z`), 로컬 `X=[-0.589, +0.125]`(날 `-X`).

---

## 2. 시험 2종 원화 시안 (`stone_axe`, `hide_helmet`)

- **한눈에 보기 시트**: `art/ai3d/equipment/drafts_preview_stone_axe_hide_helmet.png` (`1436×566`)
- **스타일 준수**: SD 원시 소품, 단색 밝은 회색 배경(`#D9D9D9`), 글자·로고·✦·서명 없음, 타 게임 미참조, 단일 오브젝트 비잘림, 직접 육안 확인 완료.

| ID | 시안 파일 | 해상도 | 디자인 메모 | 상태 |
|---|---|---:|---|---|
| `stone_axe` | `conceptArt/equipment/stone_axe/drafts/stone_axe_front_a.png` | `864×1152` | 광폭 현무암 돌날 + 가죽 X자 결속 + 곡선 나무자루 + 뼈 손잡이 끝 | **생성 완료 (선택 대기)** |
| `stone_axe` | `conceptArt/equipment/stone_axe/drafts/stone_axe_front_b.png` | `864×1152` | 각진 부싯돌 날 + 땋은 가죽끈 + 이빨 장식 + 가죽 감은 손잡이 | **생성 완료 (선택 대기)** |
| `hide_helmet` | `conceptArt/equipment/hide_helmet/drafts/hide_helmet_front_a.png` | `1024×1024` | SD 둥근 가죽 돔 + 십자 바느질 + 스터드 이마띠 + 짧은 귀덮개(눈·입 개방, 목 위 마감) | **생성 완료 (선택 대기)** |

- **이미지 생성 쿼터 도달 안내**: `stone_axe` 2종(`a`, `b`)과 `hide_helmet` 1종(`a`) 생성 직후 이미지 생성 모델 쿼터 한도(`HTTP 429 ResourceExhausted`, 리셋 대기 `약 5시간`)에 도달해 `hide_helmet` 추가 시안(`b`, `c`)과 `stone_axe` 3번째 시안(`c`)은 생성 중단했습니다.
  - 현재 3개 시안 중 선택해 주시면 바로 3D 생성(시험 2종)으로 진행할 수 있으며, `hide_helmet` 추가 시안이 필요하면 쿼터 리셋 후 또는 사용자 원화 전달 후 진행합니다.
- **나머지 17종 원화 상태**: `stone_pickaxe`, `stone_spear`, `bone_club`, `wood_bow`, `arrow`, `bone_spear`, `fang_dagger`, `bone_bow`, `amber_staff`, `obsidian_axe`, `obsidian_spear`, `lava_hammer`, `bone_helmet`, `scale_helmet`, `hide_armor`, `bone_armor`, `scale_armor` — **원화 없음** (시험 2종 OK 후 진행 예정).

---

## 3. 검증·렌더 스크립트 선구축 및 V1 + 임시 파츠 셀프테스트 결과

GPU 없이 미리 준비해 둔 3종 스크립트(`art/ai3d/tools/`)를 `v1_rigged.glb` + 임시 프록시 GLB(`/mnt/c/workspace/00. tools/work/equip/proxy_test/`, 저장소 미커밋)로 전수 실행·육안 확인 완료:

1. **4-2 자동 뚫림 검사기** — `art/ai3d/tools/equip_clip_check.py`
   - 5개 파츠(`Helmet`, `Armor_Chest`, `Armor_Shoulder.l`, `Armor_Shoulder.r`, `Armor_Waist`) 자동 뼈 부착 + 76개 전체 동작 5프레임 간격 BVH 3-광선 다수결 홀짝 판정(몸→방어구 & 방어구→몸 양방향, 방어구끼리 겹침 제외).
   - 셀프테스트 실측: 5개 임시 파츠 × **76개 동작 / 531프레임**, **29.65초** 완주(의도적 겹침 프록시 2,655건 정상 검출, JSON + Markdown 표 출력 확인).
2. **무기 마운트·지표/머리 간섭 검사 렌더러** — `art/ai3d/tools/equip_weapon_render.py`
   - `handslot.r`에 `1H_Axe` 기준 변환(`matrix_parent_inverse` 포함)으로 무기(`+Z` 자루, `+X` 날) 부착 후 `Idle`·`Walking_A`·`1H_Melee_Attack_Chop` 정면·측면 6컷 EEVEE 렌더 + `Idle` 바닥 여유(`z_min`) 및 `Chop` 머리 간섭 프레임 자동 측정.
   - 셀프테스트 실측: 임시 도끼 오른주먹 정밀 파지·정방향 날 육안 확인(`idle_weapon_z_min_m=0.4762m`, `idle_drags_ground=false`, `chop_min_head_clearance_m=0.3149m`, `chop_head_overlap_frames=0`).
3. **4-3 16조합 쿼터뷰(45°) 렌더러** — `art/ai3d/tools/equip_combo16_render.py`
   - 머리 4(없음+3) × 몸 4(없음+3) = 16조합을 `Idle` 45° 쿼터뷰로 EEVEE 일괄 렌더 + manifest 출력.
   - 셀프테스트 실측: 임시 투구·갑옷 16타일 3초 완주 및 5개 뼈 부착 정위치 육안 확인.
