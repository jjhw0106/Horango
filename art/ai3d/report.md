# Horango AI 3D 생성 보고서 (TRELLIS.2 로컬, 상업 안전 구성)

> **상태: 1단계(환경 구축·예제 검증) · 2단계(`survivor_male_v1` 시험·검수) · 3단계(전 31종 일괄 생성·후처리·시각 검수) 완료**  
> **git 작업(커밋·push·PR) 미실행 (파일 저장만 수행)** · **비상업 의존성(`nvdiffrast`, `nvdiffrec`, `briaai/RMBG-2.0`) 완전 제외·대체**

---

## 1. 시스템 및 GPU 실측 결과 (`nvidia-smi`)

- **OS / 커널**: WSL2 Linux (`Linux 6.18.33.1-microsoft-standard-WSL2 x86_64`)
- **NVIDIA 드라이버 / 호스트 CUDA**: Driver `597.06` / CUDA Version `13.2`
- **GPU 실측 (`nvidia-smi`)**:
  - GPU 0: `NVIDIA T400 4GB` (CC 7.5, 4,096 MiB) — 미사용
  - GPU 1: **`NVIDIA RTX 6000 Ada Generation`** (CC `8.9`, Ada Lovelace — Blackwell 아님, 공식 CUDA 12.4 + PyTorch 2.6.0 완전 호환), 총 `49,140 MiB` (`vllm-gemma4-server` 중지 후 여유 `47,856 MiB` 확보)
- **로컬 설치 구성**:
  - **Blender**: `Blender 4.5.17 LTS` 포터블 (`C:\workspace\00. tools\blender-4.5.17-windows-x64\blender.exe`)
  - **WSL2 Conda (`/home/user/miniforge3/envs/trellis2`)**: Python `3.10`, CUDA Toolkit `12.4.1` (`nvcc 12.4.131`), PyTorch `2.6.0+cu124`, `transformers 5.20.2` (`DINOv3ViTModel.model.layer` 1줄 호환 패치), `flash-attn 2.7.3` (공식 prebuilt wheel), `CuMesh 0.0.1` (`sm_89`), `FlexGEMM` (`sm_89`), `o_voxel 0.0.1` (`sm_89`, `nvdiffrast` 선택 임포트 패치)
  - **공식 저장소·가중치**: `C:\workspace\00. tools\TRELLIS.2`, `C:\workspace\00. tools\hf_cache` (`microsoft/TRELLIS.2-4B` 16.2GB, `microsoft/TRELLIS-image-large` `ss_dec_conv3d_16l8_fp16` 148MB, `facebook/dinov3-vitl16-pretrain-lvd1689m`)
  - **1단계 공식 예제 검증 (`assets/example_image/T.png`)**: GLB 생성 성공 (`C:\workspace\00. tools\work\smoke\example_T.glb`, `75.89s`, 최대 VRAM `19,174 MiB`).

### Windows Defender 검사 기록 (`MpCmdRun.exe -Scan -ScanType 3`)

| 대상 경로 | 검사 결과 | 종료 코드 |
| :--- | :--- | :---: |
| `C:\workspace\00. tools\downloads\Miniforge3-Linux-x86_64.sh` | `found no threats.` | `0` |
| `C:\workspace\00. tools\downloads\blender-4.5.17-windows-x64.zip` | `found no threats.` | `0` |
| `C:\workspace\00. tools\TRELLIS.2` | `found no threats.` | `0` |
| `C:\workspace\00. tools\hf_cache` (`TRELLIS.2-4B` + `ss_dec`) | `found no threats.` | `0` |
| `C:\workspace\00. tools\hf_cache\hub\models--facebook--dinov3-vitl16-pretrain-lvd1689m` | `found no threats.` | `0` |

---

## 2. 라이선스 공식 페이지 직접 검증 결과 (상업 게임 기준)

| 구성요소 | 용도 | 라이선스 | 실제 사용 여부 | 공식 URL 및 원문 인용 |
| :--- | :--- | :--- | :---: | :--- |
| **microsoft/TRELLIS.2** (코드) | 본체 파이프라인·O-Voxel | **MIT License** | ✅ 사용 | https://github.com/microsoft/TRELLIS.2/blob/main/LICENSE <br> `"Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the 'Software'), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software"` |
| **microsoft/TRELLIS.2-4B** (가중치) | 4B 3D 생성 모델 | **MIT License** | ✅ 사용 | https://huggingface.co/microsoft/TRELLIS.2-4B <br> `"This model is released under the MIT License."` |
| **microsoft/TRELLIS-image-large** (`ss_dec`) | Sparse structure decoder | **MIT License** | ✅ 사용 | https://huggingface.co/microsoft/TRELLIS-image-large <br> `"license: mit"` |
| **JeffreyXiang/CuMesh** | 메쉬 정리·단순화·UV 언랩 | **MIT License** | ✅ 사용 | https://github.com/JeffreyXiang/CuMesh/blob/main/LICENSE <br> `"MIT License"` / `"Copyright (c) 2025 Jianfeng XIANG"` |
| **JeffreyXiang/FlexGEMM** | Sparse conv / `grid_sample_3d` | **MIT License** | ✅ 사용 | https://github.com/JeffreyXiang/FlexGEMM/blob/main/LICENSE <br> `"MIT License"` / `"Copyright (c) 2025 Jianfeng Xiang"` |
| **EasternJournalist/utils3d** | 3D 유틸리티 | **MIT License** | ✅ 사용 | https://github.com/EasternJournalist/utils3d/blob/main/LICENSE <br> `"MIT License"` |
| **Dao-AILab/flash-attention** | Attention 백엔드 | **BSD 3-Clause License** | ✅ 사용 | https://github.com/Dao-AILab/flash-attention/blob/main/LICENSE <br> `"BSD 3-Clause License"` |
| **facebook/dinov3-vitl16-pretrain-lvd1689m** | 이미지 조건 인코더 | **DINOv3 License** (Meta) | ✅ 사용 (약관 승인) | https://github.com/facebookresearch/dinov3/blob/main/LICENSE.md <br> https://huggingface.co/facebook/dinov3-vitl16-pretrain-lvd1689m <br> `"You are granted a non-exclusive, worldwide, non-transferable and royalty-free limited license under Meta’s intellectual property or other rights owned by Meta embodied in the DINO Materials to use, reproduce, distribute, copy, create derivative works of, and make modifications to the DINO Materials."` (비상업 제한 없음) |
| **NVlabs/nvdiffrast** | 공식 UV 텍스처 베이킹 | **Nvidia Source Code License (비상업 전용)** | ❌ **미설치·자체 대체** | https://github.com/NVlabs/nvdiffrast/blob/main/LICENSE.txt <br> `"3.3 Use Limitation. The Work and any derivative works thereof only may be used or intended for use non-commercially. ... As used herein, 'non-commercially' means for research or evaluation purposes only and not for any direct or indirect monetary gain."` → `art/ai3d/tools/commercial_safe_export.py`의 순수 OpenCV+PyTorch 2D UV 래스터화로 완전 대체 |
| **NVlabs/nvdiffrec** | 미리보기 영상 렌더 | **NVIDIA Source Code License (비상업 전용)** | ❌ **미설치** | https://github.com/NVlabs/nvdiffrec/blob/main/LICENSE.txt <br> `"3.3 Use Limitation. The Work and any derivative works thereof only may be used or intended for use non-commercially."` → Blender 4.5 Cycles 렌더로 대체 |
| **briaai/RMBG-2.0** | 기본 배경 제거 | **bria-rmbg-2.0 / CC BY-NC 4.0 (비상업 전용)** | ❌ **미설치·미로드** | https://huggingface.co/briaai/RMBG-2.0 <br> `"Bria AI Model weights are open source for non commercial use only, per the provided license (https://creativecommons.org/licenses/by-nc/4.0/deed.en)."` → `#D9D9D9` 단색 배경 플러드필 + 닫힌 내부 구멍 제거 + 우하단 ✦ 워터마크 제거로 완전 대체 |

---

## 3. 2단계 시험 결과 (`survivor_male_v1`)

- **멀티뷰 입력 여부**: 공식 `Trellis2ImageTo3DPipeline.run()` 소스코드를 확인한 결과 단일 이미지 입력 전용(`get_cond([image], ...)`)이므로 front 원화(배경·워터마크 제거 RGBA)를 사용했습니다.
- **설정 3종 + 텍스처 해상도(1024px vs 512px) 비교 실측**:

| 시험안 | 파이프라인 / seed | 원본 → 최종 삼각형 | 텍스처 / GLB 크기 | 생성 시간 (추론+추출) | 최대 VRAM (`nvidia-smi`) | 시각 검수 평가 |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- |
| 시험 A (초기 후처리 Decimate) | `1024_cascade` / `42` | 97,208 → 4,200 | 1024px / 1,861 KB | 116.73s (92.72+24.0) | 21,622 MiB | 실루엣·눈·손 가장 우수, 단 UV 언랩 후 Blender Decimate 시 심 꺾임 발생 |
| 시험 A-512 (텍스처 512px) | `1024_cascade` / `42` | 97,208 → 4,200 | 512px / 698 KB | (동일 원본 재가공) | — | 쿼터뷰 45°에서 1024px과 시각 차이 미미, 용량 62% 절감 (모바일 경량화 유리) |
| 시험 B | `1024_cascade` / `123` | 98,735 → 4,200 | 1024px / 1,782 KB | 49.85s (27.96+21.89) | 20,590 MiB | 턱 중앙에 수직 주름이 시험 A보다 도드라짐 |
| 시험 C | `512` / `42` | 96,192 → 4,200 | 1024px / 1,770 KB | 21.48s (14.11+7.38) | 17,782 MiB | 속도는 21.5s로 가장 빠르나 머리카락·얼굴 디테일이 시험 A 대비 둔함 |
| **최종 선정 (pre-UV CuMesh 단순화)** | **`1024_cascade` / `42`** | **4,076 → 4,076** | **1024px / 1528 KB** | **28.1s** (+Blender 10.07s) | **21,631 MiB** | **UV 심 꺾임 완전 제거, 얼굴·양눈·손·머리카락·부츠·뒷면 모두 가장 깔끔** |

- **최종 비교 그림 경로**: `art/ai3d/characters/survivor_male_v1/survivor_male_v1_compare.png`
- **최종 GLB 경로**: `art/ai3d/characters/survivor_male_v1/survivor_male_v1.glb`
- **최종 실측**: 키 `1.65m` (`dimensions = 1.15×0.49×1.65m`), 원점 발바닥 `Z = 0.000`, 삼각형 `4,076`개, Metallic/Roughness 제거 + 단일 Base Color `1024px` PNG 1장.
- **관찰된 미세 한계**: 좌측 허벅지 윗경계에 1개 삼각형 어두운 음영, 손가락은 저폴리 특성상 굵은 벙어리·반분리 형태(쿼터뷰 가독성에는 무리 없음), 뒷면은 단색 기반이라 원화 `_back.png`의 팔목 끈 디테일은 단순화됨.

---

## 4. 3단계: 전 31종 일괄 생성·후처리·시각 검수 결과

- **대상**: `characters/` 생존자 6종 + `characters/mercenaries/` 용병 7종 + `environment/` 3D 프롭 18종 = **총 31종** (`ground_tile_2d` 5종 및 `ui/references/effects/_inbox` 제외).
- **재실행 가능 스크립트 (`art/ai3d/tools/`)**:
  - `assets_config.json` (31종 입력 경로·목표 삼각형·키·seed·파이프라인 설정)
  - `run_batch.py` (GPU 연속 추론 + CPU 4워커 Blender 후처리·4뷰 렌더 병렬 파이프라인)
  - `commercial_safe_export.py` (상업 안전 배경·워터마크·내부 구멍 제거 + OpenCV/PyTorch 2D UV 베이커)
  - `blender_cleanup_render.py` (Blender 4.5 정점 용접·높이/Z=0 정규화·단일 Base Color·4뷰 Cycles 렌더)
  - `make_compare_sheet.py` (원화 + 4뷰 비교 시트 생성)
- **전체 집계 실측**:
  - 모델 1회 로드 시간: `125.91s` (최초 1회)
  - 에셋당 평균 생성 시간(추론+추출): **`35.7s`** (Blender 포함 평균 `47.5s`, 배치 실행 시 병렬 중첩)
  - 전체 최대 VRAM (`nvidia-smi`): **`33,073 MiB`** / 49,140 MiB
  - 최종 다듬은 `.glb` 31개 총 용량: **`40.32 MB`** (고폴리 원본은 `C:\workspace\00. tools\work\raw\`에만 보관)
- **1차 전수 시각 검수 후 12종 보정 재생성 내역**:
  - 기수 2종(`merc_wolf_rider`, `merc_bear_rider`): 1차 정면 입력 + `1024_cascade`에서 고토큰 텍스처 붕괴가 발생해, **`_concept_3q.png` + `512` + `remesh=False`**로 재생성해 텍스처·실루엣을 정상 복원(`merc_wolf_rider`는 부유 창끝 파편도 Blender에서 제거).
  - 환경 프롭 10종(`bush_berry`, `fern_prehistoric`, `tree_forest_tall`, `rock_beach`, `boulder_grey`, `ore_flint`, `rock_basalt`, `ore_obsidian`, `vent_lava_crack`, `bone_pile_giant`): `remesh=True` 단일 단계 단순화에서 발생한 메쉬 구멍·수관/갈비뼈 소실을 **`512` + `remesh=False`(2단계 단순화 + `fill_holes`)**로 재실행해 전부 정상 복원.

### 전 31종 최종 실측 결과표

| id | 이름 | 설정 | 삼각형 (목표) | 크기 W×D×H (발바닥 Z) | 시간 (생성+Blender) | 최대 VRAM | GLB 용량 | 시각 검수 메모 |
| :--- | :--- | :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `survivor_male_v1` | 기본 생존자 (남1) | `1024_cascade` / s42 | **4,076** (3000~5000) | 1.15×0.49×1.65m (Z0=0.00) | 28.1s + 10.07s | 21,631 MiB | 1528 KB | 양호 (얼굴·손·부츠·뒷면 깔끔; 좌측 허벅지 경계 미세 음영) |
| `survivor_male_v2` | 야생 전사 (남2) | `1024_cascade` / s42 | **3,959** (3000~5000) | 1.09×0.51×1.65m (Z0=0.00) | 41.8s + 11.44s | 21,937 MiB | 1454 KB | 양호 (삐죽한 머리카락·얼굴·뒷면 깔끔) |
| `survivor_male_v3` | 탐색가 (남3) | `1024_cascade` / s42 | **4,104** (3000~5000) | 0.99×0.38×1.65m (Z0=0.00) | 31.1s + 11.22s | 21,341 MiB | 1532 KB | 양호 (머리띠·깃털·땋은 머리·부츠 실루엣 우수) |
| `survivor_female_v1` | 엽사 (여1) | `1024_cascade` / s42 | **4,163** (3000~5000) | 0.81×0.42×1.60m (Z0=0.00) | 28.3s + 10.93s | 19,805 MiB | 1595 KB | 양호 (높은 포니테일·털 카라 실루엣 뚜렷) |
| `survivor_female_v2` | 정찰가 (여2) | `1024_cascade` / s42 | **4,138** (3000~5000) | 0.88×0.33×1.60m (Z0=0.00) | 28.4s + 11.09s | 20,449 MiB | 1543 KB | 우수 (청록 망토·양갈래·얼굴·쿼터뷰 모두 선명) |
| `survivor_female_v3` | 생존주의자 (여3) | `1024_cascade` / s42 | **4,141** (3000~5000) | 0.86×0.38×1.60m (Z0=0.00) | 29.4s + 10.89s | 20,403 MiB | 1588 KB | 양호 (비대칭 어깨 망토·허리 주머니 양호) |
| `merc_warrior` | 전사 | `1024_cascade` / s42 | **3,875** (3000~5000) | 1.23×0.94×1.65m (Z0=0.00) | 72.0s + 11.15s | 22,577 MiB | 1690 KB | 양호 (공룡 두개골 견갑·돌도끼 일체형 생성; 장비 분리 시 추후 파츠 분할 권장) |
| `merc_archer` | 궁수 | `1024_cascade` / s42 | **3,910** (3000~5000) | 1.06×0.44×1.60m (Z0=0.00) | 36.5s + 10.84s | 22,289 MiB | 1676 KB | 양호 (활·화살통·나뭇잎 망토 양호; 저폴리 특성상 활시위는 얇음) |
| `merc_healer` | 힐러 | `1024_cascade` / s42 | **3,914** (3000~5000) | 1.01×0.64×1.60m (Z0=0.00) | 42.8s + 11.31s | 24,875 MiB | 1772 KB | 양호 (호박 지팡이·화관 양호; 뒷머리 덩어리 약간 거침) |
| `merc_mage` | 마법사 | `1024_cascade` / s42 | **3,959** (3000~5000) | 0.98×0.46×1.60m (Z0=0.00) | 36.9s + 10.91s | 22,859 MiB | 1742 KB | 양호 (뿔 해골 모자·용암 지팡이·의상 색감 선명) |
| `merc_tank` | 탱커 | `1024_cascade` / s42 | **4,071** (3000~5000) | 1.25×0.87×1.70m (Z0=0.00) | 48.8s + 11.7s | 25,909 MiB | 1767 KB | 우수 (비늘 견갑·방패·뼈 갑옷·곤봉 실루엣과 텍스처 선명) |
| `merc_wolf_rider` | 늑대전사 | `512` / s77 | **2,339** (3000~5000) | 1.14×2.18×2.00m (Z0=0.00) | 17.6s + 11.1s | 19,289 MiB | 1587 KB | 재생성 보정 완료 (`_concept_3q` + `512` + `remesh=False` + 부유 창끝 제거; 창대 미포함·일체형) |
| `merc_bear_rider` | 곰전사 | `512` / s77 | **4,041** (3000~5000) | 1.22×2.42×2.30m (Z0=0.00) | 20.4s + 11.91s | 18,947 MiB | 1447 KB | 재생성 보정 완료 (`_concept_3q` + `512` + `remesh=False`; 곰·망치·안장 뼈 장식 선명, 일체형) |
| `tree_palm` | 야자수 | `1024_cascade` / s42 | **2,079** (1500~3000) | 3.78×3.53×5.50m (Z0=0.00) | 40.2s + 10.89s | 22,933 MiB | 1352 KB | 우수 (야자 잎 덩어리·줄기 곡선 깔끔) |
| `tree_meadow` | 둥근 초원 나무 | `1024_cascade` / s42 | **2,079** (1500~3000) | 4.34×4.13×4.50m (Z0=0.00) | 59.3s + 12.95s | 25,819 MiB | 1220 KB | 양호 (구형 수관·기둥 깔끔; 일부 잎 경계 미세 주름) |
| `bush_berry` | 열매 덤불 | `512` / s77 | **750** (200~800) | 1.17×1.13×0.90m (Z0=0.00) | 24.5s + 13.05s | 20,329 MiB | 946 KB | 재생성 보정 완료 (`512` + `remesh=False`; 구멍 제거, 둥근 덤불·빨간 열매 양호) |
| `grass_tuft` | 풀줄기·섬유 덤불 | `1024_cascade` / s42 | **361** (200~800) | 0.88×0.90×0.60m (Z0=0.00) | 53.5s + 10.6s | 25,347 MiB | 1143 KB | 양호 (밝은 모래색 끝단 대비 유지; 얇은 잎 끝단 저폴리 각짐) |
| `rock_beach` | 둥근 해변·초원 돌 | `512` / s77 | **933** (300~1000) | 1.32×1.25×1.00m (Z0=0.00) | 22.2s + 13.08s | 19,241 MiB | 1011 KB | 재생성 보정 완료 (`512` + `remesh=False`; 둥근 바위 덩어리 깔끔) |
| `tree_forest_tall` | 울창한 큰 나무 | `512` / s77 | **2,637** (1500~3000) | 4.14×4.22×6.50m (Z0=0.00) | 20.5s + 11.53s | 18,503 MiB | 1486 KB | 재생성 보정 완료 (`512` + `remesh=False`; 층진 울창한 수관·뿌리 복원) |
| `fern_prehistoric` | 원시 양치식물 | `512` / s77 | **658** (200~800) | 1.43×1.66×1.00m (Z0=0.00) | 18.8s + 10.08s | 17,917 MiB | 1012 KB | 재생성 보정 완료 (`512` + `remesh=False`; 잎 형태 선명, 단 밑둥 줄기-흙 사이 미세 틈 존재) |
| `log_fallen_moss` | 이끼 낀 쓰러진 통나무 | `1024_cascade` / s42 | **2,054** (1500~3000) | 2.75×2.66×1.00m (Z0=0.00) | 41.9s + 11.6s | 23,831 MiB | 1046 KB | 우수 (통나무·윗면 이끼·단면 깔끔) |
| `node_amber_tree` | 호박 수액 고목 | `1024_cascade` / s42 | **1,919** (1500~3000) | 3.82×2.77×4.50m (Z0=0.00) | 82.7s + 12.04s | 33,073 MiB | 1725 KB | 양호 (호박 수액·덩굴·수관 표현 풍부) |
| `cliff_rock_module` | 회색 절벽 블록 | `1024_cascade` / s42 | **604** (300~1000) | 4.10×3.52×4.00m (Z0=0.00) | 56.2s + 14.56s | 25,661 MiB | 920 KB | 우수 (윗면 평탄·측면 절벽 단차 깔끔) |
| `boulder_grey` | 큰 회색 바위 | `512` / s77 | **886** (300~1000) | 2.61×2.65×2.20m (Z0=0.00) | 19.7s + 13.3s | 18,901 MiB | 985 KB | 재생성 보정 완료 (`512` + `remesh=False`; 회색 각진 바위 양호) |
| `ore_flint` | 부싯돌 광맥 바위 | `512` / s77 | **872** (300~1000) | 1.00×0.99×1.20m (Z0=0.00) | 21.4s + 12.95s | 18,559 MiB | 977 KB | 재생성 보정 완료 (`512` + `remesh=False`; 돌출 부싯돌 조각 양호, 바위 톤 원화보다 약간 밝음) |
| `stone_cairn` | 바위 언덕 돌무더기 | `1024_cascade` / s42 | **616** (300~1000) | 1.47×1.46×1.80m (Z0=0.00) | 57.5s + 12.45s | 25,577 MiB | 872 KB | 우수 (4단 돌무더기 형태·색감 원화와 매우 유사) |
| `tree_dead_charred` | 잿빛 고사목 | `1024_cascade` / s42 | **2,016** (1500~3000) | 3.52×2.17×4.50m (Z0=0.00) | 40.0s + 10.6s | 24,907 MiB | 1463 KB | 우수 (굵은 고사목 가지 실루엣 선명) |
| `rock_basalt` | 현무암 바위 기둥 | `512` / s77 | **856** (300~1000) | 2.62×2.49×2.50m (Z0=0.00) | 25.8s + 13.91s | 20,083 MiB | 1015 KB | 재생성 보정 완료 (`512` + `remesh=False`; 육각 현무암 단차 선명) |
| `ore_obsidian` | 흑요석 광맥 | `512` / s77 | **939** (300~1000) | 1.18×1.14×1.30m (Z0=0.00) | 21.7s + 13.8s | 18,833 MiB | 1032 KB | 재생성 보정 완료 (`512` + `remesh=False`; 보라빛 흑요석 결정 돌출 선명) |
| `vent_lava_crack` | 용암 균열·분출구 | `512` / s77 | **898** (300~1000) | 2.05×2.08×0.80m (Z0=0.00) | 19.2s + 11.42s | 17,731 MiB | 963 KB | 재생성 보정 완료 (`512` + `remesh=False`; 용암 분화구·균열 발광톤 선명, 구멍 제거) |
| `bone_pile_giant` | 거대 공룡 뼈 무더기 | `512` / s77 | **910** (300~1000) | 2.29×2.47×1.80m (Z0=0.00) | 20.3s + 11.2s | 18,481 MiB | 1204 KB | 재생성 보정 완료 (`512` + `remesh=False`; 곡선 갈비뼈 아치·대퇴골 복원 양호) |

---

## 5. 결과 파일 위치

- 다듬은 `.glb` 및 4뷰·비교 PNG: `art/ai3d/<분류>/<id>/<id>.glb`, `art/ai3d/<분류>/<id>/<id>_compare.png`
- 배치 요약 사본(사용자 요청 경로): `conceptArt/_3d_batch_report.md`
- 원본 고폴리 GLB 및 중간 작업물(저장소 외부): `C:\workspace\00. tools\work\`
- 생성·정리 스크립트 및 설정: `art/ai3d/tools/`

— 작업 완료 (agy, 2026-12-10)
