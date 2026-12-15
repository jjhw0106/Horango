# 배경·기수 9종 보정 + 31종 일괄 정리 보고서 (`ai3d-env-fix`)

- **작성 시각**: 2026-12-15
- **대상 저장소 / 브랜치**: `Horango` / `ai3d-env-fix` (`origin/main` `acd9b48` 분기, upstream 미설정)
- **진행 상태 요약**:
  - **비재생성 22종 일괄 정리(2-1)**: 완료 및 대표 6종 육안 렌더 검수 통과
  - **도구/베이커 수정**: 완료 (`commercial_safe_export.py`, `run_trellis2.py`, `cleanup_31_models.py`)
  - **재생성 대상 9종 BEFORE 4뷰 렌더 저장**: 완료 (외부 작업 폴더 `/mnt/c/workspace/00. tools/work/env_fix_before_9/` 저장, 추후 전·후 비교 시트 제작용)
  - **재생성 대상 9종 재생성(2-2)**: **GPU 대기로 보류** (GPU 1 `NVIDIA RTX 6000 Ada` 49,140 MiB 중 타 프로젝트 Docker `vllm` 서버가 46,298 MiB 점유, 여유 2,116 MiB — 사용자 지시로 `vllm` 중지 금지 및 9종 재생성 보류)

---

## 1. 원인 진단 (구멍·색 오류·떠 있는 조각)

### 1-1. 열린 구멍(경계 엣지) 잔존 원인
- 기존 `art/ai3d/tools/commercial_safe_export.py`에서 `remesh=False` 분기가 `fill_holes(max_hole_perimeter=3e-2)`로 지나치게 좁은 구멍만 메우도록 설정되어 있었고, `remesh=True` 분기는 단순화(simplify) 이후 재정리·구멍 메우기 단계가 없었으며 `remesh_project=0.0`(공식 `o_voxel/postprocess.py` 기본값은 `0.9`)으로 표면 투영이 꺼져 있었습니다.
- Blender `Decimate` 단계에서 생성된 1-삼각형 비다양체 핀(fin: 경계 엣지 ≥2개 + 비다양체 엣지 ≥1개)이 경계 루프에 붙어 있어 기본 `holes_fill`을 방해하고 있었습니다.
- **조치**: `commercial_safe_export.py` 및 `run_trellis2.py`의 `remesh_project`를 `0.9`로 교정하고 `max_hole_perimeter` 상향(`0.25`/`0.50`) 및 `remesh=True` 분기 후처리 구멍 메우기를 추가했습니다. 기존 22종 정리 스크립트(`cleanup_31_models.py`)에는 비다양체 핀 제거 + 격리 경계 루프 단위 캡(인접 정점 UV 유지) 알고리즘을 적용했습니다.

### 1-2. 색 오류 및 전반적 어두워짐 진단 (UV 베이커 vs 생성)
- `commercial_safe_export.py`의 텍스처 베이크 코드를 공식 `o_voxel/postprocess.py`와 대조하고 정상 모델(`survivor_male_v1` 등)의 매핑을 확인한 결과, **UV 베이커의 RGB 채널 순서나 UV 상하 반전 버그는 아니었습니다.**
- `ore_flint`(회색→크림/백색, `dRGB 56.1`), `bone_pile_giant`(상아색→복숭아빛), `merc_bear_rider`(갈색→암갈색, `dRGB 116.3`), `merc_wolf_rider`(피부색 붉은 변질, `dRGB 77.7`) 등 **문제 9종 중 7종은 3단계에서 `pipeline_type="512"` + `remesh=False`로 재실행되면서 512 텍스처 단계에서 색이 변질·붕괴된 것**이 주원인이었습니다.
- 또한 `1024_cascade` 생성물 다수(`tree_meadow` `dRGB 80.6`, `merc_healer` `dRGB 77.4`, `tree_dead_charred` `dRGB 73.8` 등)는 TRELLIS.2가 밑면·오목부에 짙은 음영을 텍스처에 구워 넣어 원화 평균 명도보다 뚜렷하게 어두웠습니다.
- **조치**: 22종 정리 시 명도가 원화 대비 88% 미만이거나 색 오차 `dRGB > 22`인 모델에 한해 툰 셰이더 친화적 보수적 음영 리프트(`gamma ∈ [0.76, 0.96]`) + 원화 전경 평균색 기준 완만한 채널 보정(`gain ∈ [0.80, 1.28]`, 55% 블렌드)을 적용해 과도한 그늘을 완화했습니다.

### 1-3. 떠 있는 조각(Floater) 제거 기준
의도된 별도 부품(예: `stone_cairn`의 쌓인 돌, 인접한 잎/장비 파츠)을 지우지 않기 위해 아래 기준을 적용했습니다(`cleanup_31_models.py`):
1. UV 심으로 분리된 정점을 `dist=1e-4 m`로 3D 용접(loop UV 유지)한 뒤, 면 수가 가장 큰 연결 덩어리를 본체(Main)로 고정 유지합니다.
2. 보조 덩어리는 다음 중 하나를 만족할 때만 삭제합니다:
   - **미세 티끌(Speck)**: `면 수 ≤ 12` 이면서 본체 표면까지의 최단 거리 `min_dist > max(3mm, 0.002 × H)`
   - **소형 부유 파편(Floater)**: `면 수 < max(35, 전체 면의 3%)` 이면서 `min_dist > max(6mm, 0.004 × H)` 이면서 바운딩박스 부피 `< 본체 부피의 1.5%`
3. 본체와 맞닿은 부품(`min_dist ≤ 3mm`) 또는 일정 규모 이상 부품(`면 ≥ 3%` 또는 `부피 ≥ 1.5%`)은 보존합니다. (`stone_cairn`: 5단 돌 보존, 미세 티끌 2덩어리 9면만 제거)

### 1-4. 툰 셰이더 준비 상태 (정리 완료 22종)
- 22종 전부 `Shade Smooth` 적용, 커스텀 스플릿 법선 및 `sharp_edge`/`sharp_face` 속성 제거.
- 내보낸 GLB 바이너리를 직접 검사한 결과 **22/22종 UV 심 법선 갈라짐 = 0 (`min_dot = 1.00000`)**, **바닥 기준 `Z = 0.0000`**, 단일 `Principled BSDF`(Base Color 1장, `Metallic=0.0`, `Roughness=0.9`) 유지.
- 대표 6종(`rock_basalt`, `ore_obsidian`, `tree_forest_tall`, `stone_cairn`, `tree_meadow`, `merc_healer`)을 Blender Cycles 4뷰로 렌더링해 육안 검수 완료(구멍 메움 UV 늘어짐·검은 패치·부품 누락 없음 확인).

---

## 2. 전 31종 실측 표 (정리 22종 전·후 비교 / 보류 9종 BEFORE 실측)

| ID | 분류 | 상태 | 삼각형 (전→후) | 경계 엣지 (전→후) | 제거 조각 (덩어리/면) | 크기 W×D×H (m) | Z=0 | 색 오차 dRGB (전→후) | 법선 갈라짐 |
|---|---|---|---:|---:|---:|---|---:|---:|---:|
| `survivor_male_v1` | `characters` | 정리 완료 | 4076 → 4033 | 33 → 19 | -2 (36f) | 1.15×0.49×1.65 | OK (0.0000) | 36.6 → 13.6 | 0 |
| `survivor_male_v2` | `characters` | 정리 완료 | 3959 → 3949 | 25 → 16 | -2 (7f) | 1.09×0.51×1.65 | OK (0.0000) | 49.6 → 17.0 | 0 |
| `survivor_male_v3` | `characters` | 정리 완료 | 4104 → 4081 | 17 → 15 | -3 (22f) | 0.99×0.38×1.65 | OK (0.0000) | 42.8 → 13.9 | 0 |
| `survivor_female_v1` | `characters` | 정리 완료 | 4163 → 4162 | 10 → 8 | -0 (0f) | 0.81×0.42×1.60 | OK (0.0000) | 58.1 → 20.9 | 0 |
| `survivor_female_v2` | `characters` | 정리 완료 | 4137 → 4129 | 30 → 14 | -0 (0f) | 0.88×0.33×1.60 | OK (0.0000) | 72.0 → 26.3 | 0 |
| `survivor_female_v3` | `characters` | 정리 완료 | 4141 → 4133 | 16 → 8 | -1 (4f) | 0.86×0.38×1.60 | OK (0.0000) | 69.4 → 24.8 | 0 |
| `merc_warrior` | `characters/mercenaries` | 정리 완료 | 3868 → 3849 | 48 → 27 | -2 (10f) | 1.23×0.94×1.65 | OK (0.0000) | 39.3 → 13.5 | 0 |
| `merc_archer` | `characters/mercenaries` | 정리 완료 | 3910 → 3863 | 69 → 22 | -3 (29f) | 1.06×0.44×1.60 | OK (0.0000) | 47.9 → 15.8 | 0 |
| `merc_healer` | `characters/mercenaries` | 정리 완료 | 3914 → 3892 | 159 → 102 | -0 (0f) | 1.01×0.64×1.60 | OK (0.0000) | 77.2 → 26.5 | 0 |
| `merc_mage` | `characters/mercenaries` | 정리 완료 | 3959 → 3947 | 91 → 67 | -0 (0f) | 0.98×0.46×1.60 | OK (0.0000) | 56.5 → 19.6 | 0 |
| `merc_tank` | `characters/mercenaries` | 정리 완료 | 4071 → 4055 | 75 → 33 | -4 (16f) | 1.25×0.87×1.70 | OK (0.0000) | 53.5 → 19.9 | 0 |
| `merc_wolf_rider` | `characters/mercenaries` | **GPU 대기로 보류** | 2339 (보류) | 771 (보류) | - (det>5mm: 0) | 1.11×2.18×2.00 | OK (0.0000) | 77.7 (보류) | 미검사 |
| `merc_bear_rider` | `characters/mercenaries` | **GPU 대기로 보류** | 4041 (보류) | 1615 (보류) | - (det>5mm: 20) | 1.22×2.42×2.30 | OK (0.0000) | 116.3 (보류) | 미검사 |
| `tree_palm` | `environment` | 정리 완료 | 2079 → 2078 | 14 → 12 | -0 (0f) | 3.78×3.53×5.50 | OK (0.0000) | 41.7 → 13.1 | 0 |
| `tree_meadow` | `environment` | 정리 완료 | 2079 → 2073 | 23 → 11 | -0 (0f) | 4.34×4.13×4.50 | OK (0.0000) | 80.6 → 29.8 | 0 |
| `bush_berry` | `environment` | **GPU 대기로 보류** | 750 (보류) | 150 (보류) | - (det>5mm: 10) | 1.17×1.13×0.90 | OK (0.0000) | 81.6 (보류) | 미검사 |
| `grass_tuft` | `environment` | 정리 완료 | 361 → 350 | 113 → 62 | -5 (10f) | 1.16×1.18×0.60 | OK (0.0000) | 74.5 → 34.1 | 0 |
| `rock_beach` | `environment` | **GPU 대기로 보류** | 933 (보류) | 319 (보류) | - (det>5mm: 3) | 1.32×1.25×1.00 | OK (0.0000) | 15.2 (보류) | 미검사 |
| `tree_forest_tall` | `environment` | 정리 완료 | 2637 → 2829 | 984 → 290 | -41 (243f) | 4.14×4.22×6.50 | OK (0.0000) | 42.6 → 10.2 | 0 |
| `fern_prehistoric` | `environment` | 정리 완료 | 658 → 637 | 66 → 4 | -0 (0f) | 1.41×1.64×1.00 | OK (0.0000) | 18.2 → 18.2 | 0 |
| `log_fallen_moss` | `environment` | **GPU 대기로 보류** | 2054 (보류) | 53 (보류) | - (det>5mm: 0) | 2.75×2.66×1.00 | OK (0.0000) | 16.2 (보류) | 미검사 |
| `node_amber_tree` | `environment` | **GPU 대기로 보류** | 1919 (보류) | 103 (보류) | - (det>5mm: 5) | 3.82×2.77×4.50 | OK (0.0000) | 35.8 (보류) | 미검사 |
| `cliff_rock_module` | `environment` | 정리 완료 | 604 → 612 | 26 → 2 | -0 (0f) | 4.10×3.52×4.00 | OK (0.0000) | 56.5 → 16.9 | 0 |
| `boulder_grey` | `environment` | **GPU 대기로 보류** | 886 (보류) | 213 (보류) | - (det>5mm: 3) | 2.61×2.65×2.20 | OK (0.0000) | 19.4 (보류) | 미검사 |
| `ore_flint` | `environment` | **GPU 대기로 보류** | 872 (보류) | 155 (보류) | - (det>5mm: 0) | 1.00×0.99×1.20 | OK (0.0000) | 56.1 (보류) | 미검사 |
| `stone_cairn` | `environment` | 정리 완료 | 616 → 607 | 17 → 15 | -2 (9f) | 1.47×1.46×1.80 | OK (0.0000) | 30.2 → 9.2 | 0 |
| `tree_dead_charred` | `environment` | 정리 완료 | 2016 → 1990 | 84 → 31 | -11 (28f) | 3.62×2.20×4.50 | OK (0.0000) | 73.9 → 17.9 | 0 |
| `rock_basalt` | `environment` | 정리 완료 | 856 → 980 | 390 → 0 | -22 (121f) | 2.46×2.51×2.50 | OK (0.0000) | 53.4 → 10.9 | 0 |
| `ore_obsidian` | `environment` | 정리 완료 | 939 → 1106 | 247 → 0 | -2 (38f) | 1.13×1.14×1.30 | OK (0.0000) | 66.0 → 15.6 | 0 |
| `vent_lava_crack` | `environment` | 정리 완료 | 898 → 940 | 44 → 0 | -0 (0f) | 2.05×2.08×0.80 | OK (0.0000) | 23.3 → 5.4 | 0 |
| `bone_pile_giant` | `environment` | **GPU 대기로 보류** | 910 (보류) | 61 (보류) | - (det>5mm: 1) | 2.29×2.47×1.80 | OK (0.0000) | 16.9 (보류) | 미검사 |

- 집계: 총 31종 (정리 완료 **22종**, GPU 대기로 보류 **9종**)
- 참고: 정리 완료 22종 중 주요 바위/광석/용암류(`rock_basalt` `390→0`, `ore_obsidian` `247→0`, `vent_lava_crack` `44→0`, `cliff_rock_module` `26→2`)는 경계 엣지가 0 또는 2 이하로 수렴했습니다. `tree_forest_tall`(`984→290`)·`merc_healer`(`159→102`) 등에 남은 경계 엣지는 기존 3단계 단순화 과정에서 생긴 복합 비다양체 겹침 부위로, 강제 가교 시 비다양체가 폭증하는 것을 피하기 위해 격리 루프만 안전하게 마감했습니다.

---

## 3. 재생성 대상 9종 보류 현황 (GPU 대기로 보류)

RTX 6000 Ada GPU 1의 VRAM(`46,298 / 49,140 MiB`)을 타 프로젝트 Docker `vllm` 서버가 사용 중이어서 사용자 지시에 따라 **9종 TRELLIS.2 재생성은 보류**했습니다. 기존 GLB 9종은 원본 그대로 유지하며, 추후 GPU 확보 시 즉시 전·후 비교 시트를 만들 수 있도록 **9종 전원의 BEFORE 4뷰 렌더**를 동일 조명/카메라 기준(`512×512`, Cycles 16 samples)으로 저장해 두었습니다.

| ID | 상태 | 보유 원화 (원화 미수정) | BEFORE 주요 문제 및 실측 | BEFORE 4뷰 저장 |
|---|---|---|---|---|
| `ore_flint` | **GPU 대기로 보류** | _front.png 1장 | 색 오류 (회색 바위→크림/백색, 512+remesh=False) (`tris=872`, `bnd=155`, `comps=11`, `dRGB=56.1`) | 완료 (`work/env_fix_before_9/ore_flint/`) |
| `node_amber_tree` | **GPU 대기로 보류** | _front.png 1장 | 호박 수액이 뒷면에 생성됨, 수관 구멍(bnd 103) (`tris=1919`, `bnd=103`, `comps=16`, `dRGB=35.8`) | 완료 (`work/env_fix_before_9/node_amber_tree/`) |
| `bush_berry` | **GPU 대기로 보류** | _front.png 1장 | 열매 붕괴·형태 불량·구멍(bnd 150, 512+remesh=False) (`tris=750`, `bnd=150`, `comps=21`, `dRGB=81.6`) | 완료 (`work/env_fix_before_9/bush_berry/`) |
| `log_fallen_moss` | **GPU 대기로 보류** | _front.png 1장 | 판 모양 납작함(2.75×2.66×1.00m), 3q 원화 필요 가능성 (`tris=2054`, `bnd=53`, `comps=5`, `dRGB=16.2`) | 완료 (`work/env_fix_before_9/log_fallen_moss/`) |
| `rock_beach` | **GPU 대기로 보류** | _front.png 1장 | 열린 구멍 다수(bnd 319)·형태(512+remesh=False) (`tris=933`, `bnd=319`, `comps=16`, `dRGB=15.2`) | 완료 (`work/env_fix_before_9/rock_beach/`) |
| `boulder_grey` | **GPU 대기로 보류** | _front.png 1장 | 열린 구멍 다수(bnd 213)·형태(512+remesh=False) (`tris=886`, `bnd=213`, `comps=9`, `dRGB=19.4`) | 완료 (`work/env_fix_before_9/boulder_grey/`) |
| `bone_pile_giant` | **GPU 대기로 보류** | _front.png 1장 | 색 오류 (상아색→복숭아빛, bnd 61, 512+remesh=False) (`tris=910`, `bnd=61`, `comps=5`, `dRGB=16.9`) | 완료 (`work/env_fix_before_9/bone_pile_giant/`) |
| `merc_wolf_rider` | **GPU 대기로 보류** | _concept_3q + 4면 원화 | 구멍 다수(bnd 771)·피부색 붉게 변질(dRGB 77.7, 512+remesh=False) (`tris=2339`, `bnd=771`, `comps=1`, `dRGB=77.7`) | 완료 (`work/env_fix_before_9/merc_wolf_rider/`) |
| `merc_bear_rider` | **GPU 대기로 보류** | _concept_3q + 4면 원화 | 구멍(bnd 1615)·떠 있는 조각(detached 20, comps 105)·암갈색 붕괴(dRGB 116.3, 512+remesh=False) (`tris=4041`, `bnd=1615`, `comps=105`, `dRGB=116.3`) | 완료 (`work/env_fix_before_9/merc_bear_rider/`) |

### 재개 시 바로 실행할 항목
1. RTX 6000 Ada 여유 VRAM 확보 시 수정 완료된 `commercial_safe_export.py` + `run_trellis2.py` (`remesh_project=0.9`, 구멍 메우기 강화) 기반으로 9종을 시드 4개 이상·해상도(`1024_cascade` vs `512`+`remesh=False`) 조합으로 재생성.
2. 기수 2종(`merc_wolf_rider`, `merc_bear_rider`)은 보유 중인 `_concept_3q.png` 및 4면 원화 활용; 환경 7종은 `_front.png` 그대로 다중 시드 시도 후 형태 개선이 불가한 항목(특히 `log_fallen_moss`)은 `3q 원화 필요` 판정 기록.
3. 선정본 9종에 `cleanup_31_models.py` 일괄 적용 후, 저장해 둔 BEFORE 4뷰와 AFTER 4뷰·원화를 합친 9종 비교 시트 생성 및 육안 검수.

---

## 4. 이번 브랜치(`ai3d-env-fix`) 변경 파일 목록
- **수정된 도구**: `art/ai3d/tools/commercial_safe_export.py`, `art/ai3d/tools/run_trellis2.py`
- **신규 정리 도구**: `art/ai3d/tools/cleanup_31_models.py`
- **일괄 정리된 GLB (22종)**: 생존자 6종(`art/ai3d/characters/survivor_*/`), 용병 5종(`merc_warrior`, `merc_archer`, `merc_healer`, `merc_mage`, `merc_tank`), 환경 11종(`tree_palm`, `tree_meadow`, `grass_tuft`, `tree_forest_tall`, `fern_prehistoric`, `cliff_rock_module`, `stone_cairn`, `tree_dead_charred`, `rock_basalt`, `ore_obsidian`, `vent_lava_crack`)
- **미변경 유지 (보류 9종)**: `ore_flint`, `node_amber_tree`, `bush_berry`, `log_fallen_moss`, `rock_beach`, `boulder_grey`, `bone_pile_giant`, `merc_wolf_rider`, `merc_bear_rider`
- **보고서/진행 기록**: `art/ai3d/env_fix_report.md`, `art/ai3d/progress.md`
- **저장소 외부 작업 산출물 (커밋 제외)**: `/mnt/c/workspace/00. tools/work/env_fix_before_9/` (9종 BEFORE 4뷰), `/mnt/c/workspace/00. tools/work/verify_clean6/` (대표 6종 검수 렌더), `audit_31_before.json`, `cleanup_22_after.json`
