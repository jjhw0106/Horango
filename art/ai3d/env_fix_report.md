# 배경·기수 9종 보정 + 31종 일괄 정리 최종 보고서 (`ai3d-env-fix`)

- **작성 시각**: 2026-12-17
- **대상 저장소 / 브랜치**: `Horango` / `ai3d-env-fix` (`origin/main` `acd9b48` 분기, upstream 미설정)
- **최종 완료 요약**:
  - **2-1 전 31종 일괄 정리**: 비재생성 22종 + 재생성 9종 모두 `cleanup_31_models.py` 동일 기준으로 정리 완료 (**31/31종 `Shade Smooth` · `UV 심 법선 갈라짐 = 0` · `Z = 0.0000` · 단일 Base Color 텍스처**).
  - **2-2 문제 9종 TRELLIS.2 다중 시드 재생성**: RTX 6000 Ada(GPU 1, `peak VRAM = 36,311 MiB`, 비상업 모듈 0)에서 총 **62개 후보**(에셋당 5~11후보, 최소 4시드 + `1024_cascade`/`512` + `remesh` 조합) 생성·전수 그리드 육안 검수 후 최적본 9종 선정·정리 완료.
  - **전·후 4뷰 비교 시트 (원화 병기)**: 9종 전원 기존 위치(`art/ai3d/<cat>/<id>/<id>_compare.png`) 덮어쓰기 및 9장 전수 육안 검수 완료.
  - **`3q 원화 필요` 판정**: 환경 7종 중 **`bush_berry` 1종** (10후보 시도에도 단일 정면 평면 원화 한계로 빨간 열매 도넛 번짐·상단 틈 잔존 → 사용자 3q 원화 추가 시 재시도 권장). 나머지 8종(`ore_flint`, `node_amber_tree`, `log_fallen_moss`, `rock_beach`, `boulder_grey`, `bone_pile_giant`, `merc_wolf_rider`, `merc_bear_rider`)은 재생성·정리로 핵심 결함 해소 확인.

---

## 1. 원인 진단 및 도구·파이프라인 개선

### 1-1. 열린 구멍(경계 엣지) 및 표면 결함 원인·조치
- 기존 `commercial_safe_export.py`는 `remesh=False` 분기의 `fill_holes(max_hole_perimeter=3e-2)`가 너무 작아 단순화 후 구멍이 대량 잔존했고, `remesh=True` 분기에는 단순화 후 구멍 메우기·중복면 제거 단계가 빠져 있었습니다.
- 또한 Blender `Decimate`에서 발생한 1-삼각형 비다양체 핀(fin)이 경계 루프에 붙어 `holes_fill`을 방해하고 있었습니다.
- **조치**: `commercial_safe_export.py`의 `max_hole_perimeter`를 `0.25`/`0.50`으로 확대하고 `remesh=True` 분기에도 후처리 구멍 메우기를 추가했으며, 저폴리곤 사전 단순화(`700~4,400 tris`)에서 이중 셸 붕괴를 피하도록 `run_trellis2.py`에 `--remesh-project`(기본 `0.0`, 선택 `0.9`) 옵션을 추가했습니다. `cleanup_31_models.py`에서는 비다양체 핀 제거 + 격리 경계 루프 단위 캡(인접 정점 UV 유지 + 법선 뒤집힘 보정)을 적용했습니다.

### 1-2. 색 오류 및 마스크 결함 원인·조치 (UV 베이커 vs 생성)
- `commercial_safe_export.py`의 UV 베이커는 공식 `o_voxel/postprocess.py`와 채널 순서(RGB)·UV 방향이 일치하며, **베이커의 BGR/UV 반전 버그는 아니었습니다.**
- `ore_flint`(회색→백색, `dRGB 56.1`), `bone_pile_giant`(상아색→분홍빛), `merc_bear_rider`(암갈색 붕괴, `dRGB 116.3`), `merc_wolf_rider`(붉은 변질, `dRGB 77.7`) 등 문제 9종 중 7종은 기존 3단계에서 `512` + `remesh=False` 단일 시드 생성 시 텍스처가 변질된 것이 주원인이었고, `1024_cascade` 다수 모델은 밑면·오목부에 짙은 음영이 구워져 원화보다 어두웠습니다.
- **전처리 마스크 버그 추가 발견·수정**: 9종 전처리 RGBA 검수 중 `remove_solid_bg()`의 내부 배경 제거 조건(`diff<=12, chroma<=8`)이 `merc_wolf_rider_concept_3q.png`의 밝은 회색 늑대 털·후드와 `merc_bear_rider_concept_3q.png`의 돌망치 하이라이트에 구멍을 뚫던 문제를 발견해, 균일 배경색 엄격 매칭(`diff<=5, chroma<=3, area>=40`)으로 수정해 늑대 얼굴 흰 구멍을 완전 제거했습니다.
- **툰 셰이더 색 보정**: `cleanup_31_models.py`에서 원화 전경 평균색 대비 어둡거나(`luma < 0.88`) 색 오차가 큰 모델에 보수적 음영 리프트(`gamma ∈ [0.76, 0.96]`) 및 완만한 채널 보정(`gain ∈ [0.80, 1.28]`, 55% 블렌드)을 적용해 과도한 베이크 음영을 완화했습니다(`bone_pile_giant`는 `--color-thresh 15.0`으로 상아색 톤 `dRGB 19.9→9.0` 정합).

### 1-3. 떠 있는 조각(Floater) 제거 기준
의도된 별도 부품(예: `stone_cairn`의 쌓인 돌, 인접한 잎/장비 파츠)을 보존하면서 부유 잡티만 제거하기 위해 아래 기준을 적용했습니다(`cleanup_31_models.py`):
1. UV 심 분리 정점을 `dist=1e-4 m`로 3D 용접(loop UV 유지)한 뒤 최대 면 수 연결 덩어리를 본체(Main)로 고정 유지.
2. 보조 덩어리는 다음 조건 중 하나를 만족할 때만 삭제:
   - **미세 티끌(Speck)**: `면 수 ≤ 12` 이면서 본체 표면까지 최단 거리 `min_dist > max(3mm, 0.002 × H)`
   - **소형 부유 파편(Floater)**: `면 수 < max(35, 전체 면의 3%)` 이면서 `min_dist > max(6mm, 0.004 × H)` 이면서 바운딩박스 부피 `< 본체 부피의 1.5%`
3. 본체와 맞닿은 부품(`min_dist ≤ 3mm`) 또는 일정 규모 이상 부품(`면 ≥ 3%` 또는 `부피 ≥ 1.5%`)은 보존(`stone_cairn` 5단 돌 보존 확인).

### 1-4. 툰 셰이더 준비 상태 (전 31종)
- **31/31종** 전부 `Shade Smooth`, 커스텀 스플릿 법선/`sharp_edge` 제거, GLB 바이너리 실측 **UV 심 법선 갈라짐 = 0 (`min_dot = 1.00000`)**, **바닥 `Z = 0.0000`**, 단일 `Principled BSDF`(Base Color 1장, `Metallic=0.0`, `Roughness=0.9`).

---

## 2. 전 31종 최종 실측 표 (전·후 비교)

| ID | 분류 | 처리 구분 | 삼각형 (전→후) | 경계 엣지 (전→후) | 떠 있는 조각 (전 det>5mm → 제거/후) | 크기 W×D×H (m) | Z=0 | 색 오차 dRGB (전→후) | 법선 갈라짐 |
|---|---|---|---:|---:|---:|---|---:|---:|---:|
| `survivor_male_v1` | `characters` | 일괄 정리 | 4076 → 4033 | 33 → 19 | det 2 → -2(36f), comps 19→17 | 1.15×0.49×1.65 | OK (0.0000) | 36.6 → 13.6 | 0 |
| `survivor_male_v2` | `characters` | 일괄 정리 | 3959 → 3949 | 25 → 16 | det 2 → -2(7f), comps 18→16 | 1.09×0.51×1.65 | OK (0.0000) | 49.6 → 17.0 | 0 |
| `survivor_male_v3` | `characters` | 일괄 정리 | 4104 → 4081 | 17 → 15 | det 1 → -3(22f), comps 42→39 | 0.99×0.38×1.65 | OK (0.0000) | 42.8 → 13.9 | 0 |
| `survivor_female_v1` | `characters` | 일괄 정리 | 4163 → 4162 | 10 → 8 | det 0 → -0(0f), comps 8→8 | 0.81×0.42×1.60 | OK (0.0000) | 58.1 → 20.9 | 0 |
| `survivor_female_v2` | `characters` | 일괄 정리 | 4137 → 4129 | 30 → 14 | det 0 → -0(0f), comps 4→4 | 0.88×0.33×1.60 | OK (0.0000) | 72.0 → 26.3 | 0 |
| `survivor_female_v3` | `characters` | 일괄 정리 | 4141 → 4133 | 16 → 8 | det 1 → -1(4f), comps 5→4 | 0.86×0.38×1.60 | OK (0.0000) | 69.4 → 24.8 | 0 |
| `merc_warrior` | `characters/mercenaries` | 일괄 정리 | 3868 → 3849 | 48 → 27 | det 1 → -2(10f), comps 19→17 | 1.23×0.94×1.65 | OK (0.0000) | 39.3 → 13.5 | 0 |
| `merc_archer` | `characters/mercenaries` | 일괄 정리 | 3910 → 3863 | 69 → 22 | det 4 → -3(29f), comps 12→9 | 1.06×0.44×1.60 | OK (0.0000) | 47.9 → 15.8 | 0 |
| `merc_healer` | `characters/mercenaries` | 일괄 정리 | 3914 → 3892 | 159 → 102 | det 0 → -0(0f), comps 10→8 | 1.01×0.64×1.60 | OK (0.0000) | 77.2 → 26.5 | 0 |
| `merc_mage` | `characters/mercenaries` | 일괄 정리 | 3959 → 3947 | 91 → 67 | det 0 → -0(0f), comps 5→5 | 0.98×0.46×1.60 | OK (0.0000) | 56.5 → 19.6 | 0 |
| `merc_tank` | `characters/mercenaries` | 일괄 정리 | 4071 → 4055 | 75 → 33 | det 2 → -4(16f), comps 21→17 | 1.25×0.87×1.70 | OK (0.0000) | 53.5 → 19.9 | 0 |
| `merc_wolf_rider` | `characters/mercenaries` | **재생성+정리** | 2339 → 4451 | 771 → 74 | det 0 → -0(0f), comps 1→3 | 0.97×2.27×2.00 | OK (0.0000) | 77.7 → 16.0 | 0 |
| `merc_bear_rider` | `characters/mercenaries` | **재생성+정리** | 4041 → 4611 | 1615 → 81 | det 20 → -0(0f), comps 105→8 | 1.17×2.38×2.30 | OK (0.0000) | 116.3 → 27.8 | 0 |
| `tree_palm` | `environment` | 일괄 정리 | 2079 → 2078 | 14 → 12 | det 1 → -0(0f), comps 10→10 | 3.78×3.53×5.50 | OK (0.0000) | 41.7 → 13.1 | 0 |
| `tree_meadow` | `environment` | 일괄 정리 | 2079 → 2073 | 23 → 11 | det 0 → -0(0f), comps 4→4 | 4.34×4.13×4.50 | OK (0.0000) | 80.6 → 29.8 | 0 |
| `bush_berry` | `environment` | **재생성+정리** (3q 필요) | 750 → 707 | 150 → 10 | det 10 → -3(25f), comps 21→6 | 1.23×1.32×0.90 | OK (0.0000) | 81.6 → 38.1 | 0 |
| `grass_tuft` | `environment` | 일괄 정리 | 361 → 350 | 113 → 62 | det 9 → -5(10f), comps 15→10 | 1.16×1.18×0.60 | OK (0.0000) | 74.5 → 34.1 | 0 |
| `rock_beach` | `environment` | **재생성+정리** | 933 → 1000 | 319 → 0 | det 3 → -0(0f), comps 16→1 | 1.23×1.18×1.00 | OK (0.0000) | 15.2 → 14.9 | 0 |
| `tree_forest_tall` | `environment` | 일괄 정리 | 2637 → 2829 | 984 → 290 | det 46 → -41(243f), comps 62→20 | 4.14×4.22×6.50 | OK (0.0000) | 42.6 → 10.2 | 0 |
| `fern_prehistoric` | `environment` | 일괄 정리 | 658 → 637 | 66 → 4 | det 5 → -0(0f), comps 13→13 | 1.41×1.64×1.00 | OK (0.0000) | 18.2 → 18.2 | 0 |
| `log_fallen_moss` | `environment` | **재생성+정리** | 2054 → 2179 | 53 → 6 | det 0 → -0(0f), comps 5→10 | 2.96×0.85×1.00 | OK (0.0000) | 16.2 → 18.4 | 0 |
| `node_amber_tree` | `environment` | **재생성+정리** | 1919 → 1968 | 103 → 29 | det 5 → -1(6f), comps 16→9 | 3.86×2.72×4.50 | OK (0.0000) | 35.8 → 18.9 | 0 |
| `cliff_rock_module` | `environment` | 일괄 정리 | 604 → 612 | 26 → 2 | det 0 → -0(0f), comps 3→3 | 4.10×3.52×4.00 | OK (0.0000) | 56.5 → 16.9 | 0 |
| `boulder_grey` | `environment` | **재생성+정리** | 886 → 981 | 213 → 2 | det 3 → -2(12f), comps 9→4 | 2.59×2.67×2.20 | OK (0.0000) | 19.4 → 11.5 | 0 |
| `ore_flint` | `environment` | **재생성+정리** | 872 → 1026 | 155 → 0 | det 0 → -1(12f), comps 11→13 | 0.97×0.97×1.20 | OK (0.0000) | 56.1 → 21.4 | 0 |
| `stone_cairn` | `environment` | 일괄 정리 | 616 → 607 | 17 → 15 | det 2 → -2(9f), comps 8→6 | 1.47×1.46×1.80 | OK (0.0000) | 30.2 → 9.2 | 0 |
| `tree_dead_charred` | `environment` | 일괄 정리 | 2016 → 1990 | 84 → 31 | det 15 → -11(28f), comps 23→12 | 3.62×2.20×4.50 | OK (0.0000) | 73.9 → 17.9 | 0 |
| `rock_basalt` | `environment` | 일괄 정리 | 856 → 980 | 390 → 0 | det 35 → -22(121f), comps 42→20 | 2.46×2.51×2.50 | OK (0.0000) | 53.4 → 10.9 | 0 |
| `ore_obsidian` | `environment` | 일괄 정리 | 939 → 1106 | 247 → 0 | det 3 → -2(38f), comps 9→7 | 1.13×1.14×1.30 | OK (0.0000) | 66.0 → 15.6 | 0 |
| `vent_lava_crack` | `environment` | 일괄 정리 | 898 → 940 | 44 → 0 | det 0 → -0(0f), comps 1→1 | 2.05×2.08×0.80 | OK (0.0000) | 23.3 → 5.4 | 0 |
| `bone_pile_giant` | `environment` | **재생성+정리** | 910 → 862 | 61 → 0 | det 1 → -2(26f), comps 5→1 | 2.52×2.60×1.80 | OK (0.0000) | 16.9 → 9.0 | 0 |

- 집계: **전 31종 완료** (일괄 정리 22종 + 재생성·정리 9종, **31/31종 `Z=0.0000` · 법선 갈라짐 `0`**).
- 바위·광석·뼈 주요 구멍 해소 실측: `rock_basalt` `390→0`, `rock_beach` `319→0`, `ore_obsidian` `247→0`, `boulder_grey` `213→2`, `ore_flint` `155→0`, `bone_pile_giant` `61→0`, `vent_lava_crack` `44→0`, `cliff_rock_module` `26→2`.
- 기수 2종 대폭 개선 실측: `merc_wolf_rider` `bnd 771→74`·`dRGB 77.7→16.0`·창 완전 복원, `merc_bear_rider` `bnd 1615→81`·`comps 105→8`·`dRGB 116.3→27.8`.

---

## 3. 9종 재생성 상세 기록 및 전·후 비교 시트

각 ID마다 최소 4개 시드(`42, 101, 202, 777` 등) + 해상도(`1024_cascade` vs `512`) + `remesh`/`remesh_project` 조합을 시험해 총 **62개 후보**를 생성하고, 모든 후보의 4뷰 그리드를 직접 육안 검수해 최적본을 선정했습니다. 원화(`conceptArt/`)는 일체 수정하지 않았습니다.

| ID | 시험 후보 수 | 입력 원화 | 선정 설정 | 전→후 핵심 변화 | `3q 원화 필요` | 전·후 비교 시트 |
|---|---:|---|---|---|---|---|
| `ore_flint` | 5개 | `ore_flint_front.png` | `512`, `remesh=False`, `proj=0.0`, `seed=101` | 회색 바위 본색 회복 및 어두운 부싯돌 결정 선명, 백색 오류 해소 (`bnd 155→0`, `dRGB 56.1→21.4`) | 해소 | `art/ai3d/environment/ore_flint/ore_flint_compare.png` |
| `node_amber_tree` | 8개 | `node_amber_tree_front.png` | `1024_cascade`, `remesh=True`, `proj=0.0`, `seed=42`, rotZ=180° | 풍성한 3D 수관(구멍 해소) 및 줄기·뿌리 주황 호박 수액 뚜렷(180도 Z회전으로 정면 노출) (`bnd 103→29`, `dRGB 35.8→18.9`) | 해소 | `art/ai3d/environment/node_amber_tree/node_amber_tree_compare.png` |
| `bush_berry` | 10개 | `bush_berry_front.png` | `512`, `remesh=True`, `proj=0.0`, `seed=101` | 10후보 중 최소 구멍·가장 안정적 3D 덤불이나, 단일 정면 원화 한계로 빨간 열매 도넛 번짐·상단 틈 잔존 (3q 원화 필요) (`bnd 150→10`, `dRGB 81.6→38.1`) | **3q 원화 필요** | `art/ai3d/environment/bush_berry/bush_berry_compare.png` |
| `log_fallen_moss` | 5개 | `log_fallen_moss_front.png` | `1024_cascade`, `remesh=True`, `proj=0.9`, `seed=202` | 기존 판 모양(2.75x2.66m)에서 원통형 통나무(2.96x0.85x1.00m) 형태 복원 성공 (`bnd 53→6`, `dRGB 16.2→18.4`) | 해소 | `art/ai3d/environment/log_fallen_moss/log_fallen_moss_compare.png` |
| `rock_beach` | 5개 | `rock_beach_front.png` | `512`, `remesh=False`, `proj=0.0`, `seed=101` | 검은 삼각 구멍 제거, 매끈한 단일 바위 덩어리 + 후처리 경계 밀봉 (`bnd 319→0`, `dRGB 15.2→14.9`) | 해소 | `art/ai3d/environment/rock_beach/rock_beach_compare.png` |
| `boulder_grey` | 5개 | `boulder_grey_front.png` | `512`, `remesh=False`, `proj=0.0`, `seed=101` | 깊은 검은 균열 해소, 원화 회색 톤 정합 + 후처리 경계 밀봉 (`bnd 213→2`, `dRGB 19.4→11.5`) | 해소 | `art/ai3d/environment/boulder_grey/boulder_grey_compare.png` |
| `bone_pile_giant` | 6개 | `bone_pile_giant_front.png` | `512`, `remesh=False`, `proj=0.0`, `seed=101` | 갈비뼈·대퇴골 전수 보존, 경계 엣지 0, 분홍빛 완화 및 상아색 톤 개선 (`bnd 61→0`, `dRGB 16.9→9.0`) | 해소 | `art/ai3d/environment/bone_pile_giant/bone_pile_giant_compare.png` |
| `merc_wolf_rider` | 7개 | `merc_wolf_rider_concept_3q.png` | `1024_cascade`, `remesh=True`, `proj=0.9`, `seed=777` | 3q 원화+1024_cascade로 기존 누락 창 완전 복원, 늑대 얼굴 구멍 해소, 경계 엣지·색 대폭 개선 (`bnd 771→74`, `dRGB 77.7→16.0`) | 해소 | `art/ai3d/characters/mercenaries/merc_wolf_rider/merc_wolf_rider_compare.png` |
| `merc_bear_rider` | 11개 | `merc_bear_rider_concept_3q.png` | `512`, `remesh=True`, `proj=0.0`, `seed=77` | 3q 원화+remesh로 떠 있는 조각 105->8 및 경계 엣지 1615->97 대폭 감소, 곰·기수·돌망치 형태 온전 및 갈색 톤 개선 (`bnd 1615→81`, `dRGB 116.3→27.8`) | 해소 | `art/ai3d/characters/mercenaries/merc_bear_rider/merc_bear_rider_compare.png` |

### 3-1. `3q 원화 필요` 항목 메모
- **`bush_berry`**: `1024_cascade`(5후보)는 평면 정면 원화를 2D 교차 카드 형태로 해석해 붕괴했고, `512`(5후보)는 3D 덤불 덩어리를 형성했으나 모든 시드에서 작은 빨간 열매가 녹색 잎 내부 샘플링과 섞여 도넛형 고리로 번지고 상단 잎 뭉치 사이에 틈이 남았습니다. 가장 안정적인 `r2_512_rem0_s101`(`bnd 150→10`, `comps 21→6`, `dRGB 81.6→38.1`)을 반영하되, 최종 게임 품질을 위해 **3q 원화 필요**로 기록합니다.

---

## 4. 이번 브랜치(`ai3d-env-fix`) 변경 파일 목록
- **도구 수정/추가**: `art/ai3d/tools/commercial_safe_export.py`, `art/ai3d/tools/run_trellis2.py`, `art/ai3d/tools/cleanup_31_models.py`, `art/ai3d/tools/assets_config.json`
- **일괄 정리 GLB (22종, 1차 커밋 `bc06e83`)**: 생존자 6종, 용병 5종, 환경 11종
- **재생성·정리 GLB 및 전·후 4뷰 비교 시트 (9종 × 2 = 18파일)**: `ore_flint`, `node_amber_tree`, `bush_berry`, `log_fallen_moss`, `rock_beach`, `boulder_grey`, `bone_pile_giant`, `merc_wolf_rider`, `merc_bear_rider`
- **보고서/진행 기록**: `art/ai3d/env_fix_report.md`, `art/ai3d/progress.md`
- **미수정 확인**: `conceptArt/`, `unity/`, 저장소 루트 `tools/`, `asset_board/`, `SPEC.md`, 타 `ai3d-*` 브랜치, 기존 추적 안 된 31개 `renders/` 폴더, `vllm` Docker 서버(재기동 금지 준수).
