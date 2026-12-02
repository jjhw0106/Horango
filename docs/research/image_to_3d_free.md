# Horango 그림 → 3D 변환 & 리깅 무료 방법 조사

> **Claude 검증 결과 (2026-12-02, 페이지 직접 열람)**
> - ✅ **TRELLIS.2**: MIT("This model is released under the MIT License."), 입력은 **그림 한 장**, 결과는 GLB(PBR 재질), 면 수 줄이기 옵션 있음. HF Space가 ZeroGPU로 돌아감.
> - ✅ **HF ZeroGPU 무료 한도**: 비로그인 2분 / **무료 계정 하루 5분** / PRO 40분, 첫 사용 24시간 뒤 초기화.
> - ✅ **Hunyuan3D 한국 제외**: 라이선스 원문 "DOES NOT APPLY IN THE EUROPEAN UNION, UNITED KINGDOM AND SOUTH KOREA" 확인 → 쓰지 않음.
> - ✅/⚠️ **Meshy 무료**: 월 100크레딧·최대 10개, 결과물 CC BY 4.0(출처 표기하면 상업 이용 가능) 확인. "결과물 공개 강제"는 페이지에서 확인 안 됨.
> - ⚠️ **UniRig(공룡 자동 리깅)**: MIT는 맞지만 **HF Space가 지금 오류로 안 돌아감**("Runtime error"), 전체 모델 공개도 아직 "Planned". → 지금 당장 쓸 수 있는 공룡 리깅 방법은 **Blender Rigify 수동**뿐으로 보는 게 맞음.
> - ❓ **Tripo 무료 비상업 제한**: 가격 페이지가 막혀(403) 확인 못 함. 어차피 추천 대상 아님.

> 대상 PC 조건: **NVIDIA 그래픽카드 없음 (AMD Radeon 840M 내장 그래픽)**.  
> 조사 범위: **무료 방법만** (유료 전용 제외, 무료 등급이 있으면 무료 등급 조건만 기록).  
> ※ 이 세션에서는 웹 검색 도구(`search_web`)로 공식 페이지·라이선스 문서를 조회했습니다. 원문 문구 전체를 직접 열람하지 못한 항목은 **"확인 못 함"**으로 표기했으므로, 상업 배포 전 링크에서 최종 대조해 주세요.

## 추천 3개 요약

1. **Microsoft TRELLIS.2 (Hugging Face Spaces 무료 체험)** — **MIT 라이선스**(상업 이용·수정 자유, 지역 제한 없음). GLB 출력 + 면 수 조절(`decimation_target`) + 텍스처 지원. AMD 내장 그래픽 로컬 실행은 불가하지만 **HF 무료 로그인으로 하루 ZeroGPU 5분** 무료 사용 가능 → Horango 고유 무기·재료·설치물 제작 1순위.
2. **Meshy (Free 플랜, 웹)** — 월 100 크레딧(무료 다운로드 월 최대 10회, 일부 경량/무텍스처 제한 주의). 무료 결과물은 **CC BY 4.0**(출처 표기 시 상업 이용 가능, 단 결과물 공개 강제). 멀티뷰 입력·사람/네발 자동 리깅 테스트에 유용.
3. **리깅: 사람형은 Mixamo / AccuRIG(무료·상업 가능), 공룡형은 Blender Rigify 수동(무료) 또는 UniRig(HF Space, MIT)** — Mixamo·AccuRIG는 사람형 전용이라 공룡에 쓸 수 없습니다. 공룡은 기존 CC0 애니메이션 팩을 우선 쓰고, 직접 만든 공룡은 UniRig(웹)로 초벌 뼈대를 뽑거나 Blender Rigify로 수동 리깅해야 합니다.

> **주의 (꼭 피해야 할 함정 2가지)**
> - **Hunyuan3D-2 / 2.1**: 무료 Spaces가 있고 품질도 높지만, 공식 라이선스에 **한국(South Korea) 제외 조항**이 명시되어 있어 한국에서 상업 게임에 쓰기 어렵습니다.
> - **Tripo3D (Free)**: 무료 등급 결과물은 **공개 + 비상업용(non-commercial)** 제한이 걸립니다.

---

## 1. 내 PC(AMD Radeon 840M, NVIDIA 없음) 실행 가능 여부 요약

- 최신 공개 3D 생성 AI(TRELLIS.2, Hunyuan3D-2/2.1, SF3D, SPAR3D, InstantMesh)와 AI 자동 리깅(UniRig, RigNet)은 **NVIDIA CUDA + 16~24GB VRAM** 기준으로 만들어졌습니다. (AMD ROCm 커뮤니티 패치도 대용량 VRAM 외장 Radeon RX + 리눅스 수동 빌드 기준이라 노트북 내장 Radeon 840M에서는 실용적이지 않음)
- **결론**: `TripoSR`(CPU 실행 공식 지원, 단 품질 낮음)을 제외하면 **전부 웹 서비스 또는 Hugging Face Spaces로만 가능**합니다.
- **Hugging Face ZeroGPU 무료 한도** (`huggingface.co` 공식 정책):
  - 비로그인: 하루 **2분** / **무료 계정 로그인: 하루 5분** (첫 GPU 사용 시점 기준 24시간 뒤 초기화).
  - 실행 1회당 실제 연산 시간이 아니라 예약 시간(기본 60초 단위 등) 기준으로 차감되므로, 무료 계정 기준 **하루 대략 3~5회** 정도 테스트/생성 가능합니다.

---

## 2. 그림 → 3D 변환 무료 방법 비교표

| 도구 / 모델 | 페이지 URL | 내 PC(AMD 840M) 가능 여부 | 무료 한도 | 무료 결과물 라이선스·상업 이용 (페이지 문구 인용) | 여러 장(정면·옆·뒤) 입력 | 출력 형식 | 면 수 조절 | 텍스처 품질 (저폴리 손그림 적합성) | 결과 공개 여부 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Microsoft TRELLIS.2 (4B)** (HF Space) | https://huggingface.co/spaces/microsoft/TRELLIS.2 <br> https://huggingface.co/microsoft/TRELLIS.2-4B | **웹/Spaces로만 가능** (로컬은 NVIDIA CUDA 16~24GB+ VRAM 필요) | HF ZeroGPU 무료 계정 **하루 5분** (비로그인 2분) | **MIT License** — 상업 이용·수정·배포 자유 (원문 전체 직접 열람 확인 못 함; 일부 하위 모듈 별도 라이선스 명시) | 기본 단일 이미지 위주 (커뮤니티 Space/래퍼 일부 멀티뷰 지원) | **GLB** | **가능** (`decimation_target`, `remesh` 옵션 지원) | **상** — PBR(Base Color·Metallic·Roughness·Alpha) 생성. Blender에서 Metallic/Roughness 빼고 Base Color만 쓰면 손그림 저폴리에 잘 맞음 | 비공개(Space 실행 세션 내 다운로드, 갤러리 강제 공개 없음) |
| **Meshy (Free 플랜)** | https://www.meshy.ai/pricing | **웹으로만 가능** | **월 100 크레딧** (매월 1일 00:00 UTC 초기화, 이월 불가) · 월 최대 10개 자산/다운로드 (무료 다운로드는 `Meshy 6 Lite` 등 무텍스처 모델 제한이 적용될 수 있음 — 페이지 직접 확인 필요) | **CC BY 4.0** — 출처 표기 시 상업 이용 가능 (검색 확인: "CC BY 4.0 — Commercial use allowed with attribution"; 원문 전체 문구 직접 열람 확인 못 함) | **지원** (Multi-View 이미지 입력 기능 제공; 무료 등급 제한 여부 직접 확인 필요) | GLB, FBX, OBJ 등 | **가능** (Remesh/폴리곤 조절 제공) | **상~중** — AI 텍스처 품질 우수하나, 무료 플랜 다운로드 시 텍스처 포함 여부가 제한될 수 있어 직접 확인 필요 | **공개 강제** (Free 플랜 생성물은 공개) |
| **Tripo3D (Free 플랜)** | https://www.tripo3d.ai/pricing | **웹으로만 가능** | **월 200 크레딧** (구버전 모델 위주 내보내기 제한) | **비상업용 제한** (검색 확인: "Free tier assets are restricted to non-commercial use"; 원문 약관 5.2.1조 직접 확인 필요) → **상업 게임 사용 불가** | **지원** (최대 4장 멀티뷰, 단 고급 멀티뷰는 유료 등급 제한 경향) | GLB, FBX, OBJ, USD, STL, 3MF | **가능** (Smart Mesh 500~25,000 쿼드 등) | **상** — 깔끔한 스타일라이즈드 출력 (단, 무료판 비상업 제한으로 프로토타입 참고용만 가능) | **공개 강제** (Free 플랜 기본 공개) |
| **Hyper3D Rodin (Free 플랜)** | https://hyper3d.ai | **웹으로만 가능** | 무료 플랜 제공(기본 생성 미리보기 무료, 확정/고품질 옵션 시 크레딧 차감; 정확한 무료 크레딧 수량 확인 못 함) | 무료 플랜은 공개 갤러리 게시 및 상업 이용/워터마크·다운로드 크레딧 제한 가능성 있음 (**정확한 원문 문구 확인 못 함**, 상업 이용 전 약관 직접 확인 필수) | 확인 못 함 | 확인 못 함 (일반적으로 GLB/FBX/OBJ) | 확인 못 함 | 고품질 편이나 무료 등급 상업 권리 불명확 | **공개** (무료 플랜 공개 갤러리 대상, 일부 비공개 슬롯 최대 10개 언급) |
| **Tencent Hunyuan3D-2 / 2.1** (HF Space) | https://huggingface.co/spaces/tencent/Hunyuan3D-2 <br> https://huggingface.co/spaces/tencent/Hunyuan3D-2.1 <br> https://huggingface.co/tencent/Hunyuan3D-2/blob/main/LICENSE | **웹/Spaces로만 가능** (로컬은 텍스처 포함 16~24GB NVIDIA VRAM 권장) | HF ZeroGPU 무료 계정 **하루 5분** (비로그인 2분) | **⚠️ 한국 적용 제외 (사용 비추천)** — 공식 LICENSE 원문 인용: `"THIS LICENSE AGREEMENT DOES NOT APPLY IN THE EUROPEAN UNION, UNITED KINGDOM AND SOUTH KOREA AND IS EXPRESSLY LIMITED TO THE TERRITORY, AS DEFINED BELOW"` | **지원** (`Hunyuan3D-2mv` 멀티뷰 모델 존재) | GLB 등 | Space/파이프라인 내 면 수 조절 옵션 제공 (상세 확인 못 함) | **상** — 형태·텍스처 품질 높으나 한국 라이선스 제한 때문에 제외 권장 | 비공개(세션 다운로드) |
| **Stable Fast 3D (SF3D)** (HF Space) | https://huggingface.co/spaces/stabilityai/stable-fast-3d | **웹/Spaces로만 가능** (CPU 폴백 시 32GB+ RAM·매우 느림) | HF Space 무료 체험 (ZeroGPU 하루 5분 기준) | **Stability AI Community License** — 연매출 100만 달러 미만 개인/조직은 연구·비상업·상업 무료 (원문 문구 직접 열람 확인 못 함) | **미지원** (단일 이미지 전용) | GLB | Space 내 리메시/해상도 조절 제한적 (확인 못 함) | **중** — 매우 빠르지만 세밀한 손그림 텍스처·뒷면 추론은 TRELLIS.2보다 단순 | 비공개(세션 다운로드) |
| **SPAR3D** (HF Space) | https://huggingface.co/spaces/stabilityai/stable-point-aware-3d | **웹/Spaces로만 가능** (CUDA/MPS 기준) | HF Space 무료 체험 (ZeroGPU 하루 5분 기준) | **Stability AI Community License** — 연매출 100만 달러 미만 무료 상업 가능 (원문 문구 직접 열람 확인 못 함) | **미지원** (단일 이미지 + 점군 편집) | GLB | 확인 못 함 | **중** — SF3D 대비 뒷면 형태 개선 | 비공개(세션 다운로드) |
| **InstantMesh** (HF Space) | https://huggingface.co/spaces/TencentARC/InstantMesh | **웹/Spaces로만 가능** (CUDA 기준, CPU 매우 느림) | HF Space 무료 체험 | **Apache 2.0 License** — 상업 이용·수정 자유 (원문 직접 열람 확인 못 함) | 단일 이미지 입력 → 내부 멀티뷰 생성 후 복원 | OBJ, GLB | 확인 못 함 | **중~하** — 2024년 세대 모델로 최신 TRELLIS.2 대비 텍스처 선명도 떨어짐 | 비공개(세션 다운로드) |
| **TripoSR** (HF Space / 로컬) | https://huggingface.co/spaces/stabilityai/TripoSR | **로컬 CPU 가능** (공식 CPU 모드 지원, 16~32GB RAM 권장·속도 느림) / 웹 Space 가능 | 완전 무료 (로컬 무제한 / HF Space 무료) | **MIT License** — 상업 이용·수정 완전 자유 (원문 직접 열람 확인 못 함) | **미지원** (단일 이미지 전용) | OBJ, GLB | 없음 (후처리 Blender 필요) | **하** — 버텍스 컬러 위주로 흐리고 저품질. 단순 돌·나무토막 초벌 정도만 가능 | 비공개 |

---

## 3. 뼈대 붙이기(리깅) 무료 방법 비교표

| 도구 | 대상 (사람형 / 공룡형) | 자동 / 수동 | 내 PC(AMD 840M) 가능 여부 | 무료 조건 및 라이선스 (문구 인용) | 페이지 URL | 메모 |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Mixamo** (Adobe) | **사람형 전용** (공룡 불가) | **자동** (관절 5점 찍기) | **웹으로만 가능** (PC 사양 무관) | 무료·상업 이용 가능 (Adobe 공식 문구 인용: `"Mixamo online animation services are currently in a limited duration technology preview, and during that preview they are available for free, with no licensing or royalty fees, for unlimited commercial or non commercial use. You can use the auto-rigger, characters and animations in any type of creative project."`) | https://www.mixamo.com | 무료 Adobe 계정 필요. 자동 리깅 + 수천 개 무료 애니메이션을 Unity용 FBX로 바로 내보내기 가능. |
| **ActorCore AccuRIG** (Reallusion) | **사람형 전용** (네발 동물·공룡 불가) | **자동** (관절 위치 미세조정 지원) | **로컬 실행 가능** (Windows 전용, 최소 사양 AMD Radeon HD 5000+ / 1GB VRAM / 4GB RAM) | 완전 무료 다운로드, 개인·상업 프로젝트 무료 사용 가능 (원문 약관 전체 직접 열람 확인 못 함; 기본 샘플 캐릭터 별도 약관 주의) | https://actorcore.reallusion.com/auto-rig | 손가락 리깅까지 정밀. Mixamo보다 관절 보정이 세밀하며 Unity/Blender용 FBX 내보내기 지원. |
| **Blender Rigify** (Blender 내장 애드온) | **사람형 + 네 발·두 발 공룡형 모두 가능** | **수동/반자동** (Meta-Rig 배치 후 Generate + 자동 웨이트 `Ctrl+P` + Weight Paint) | **로컬 실행 가능** (AMD Radeon 840M 정상 동작) | 완전 무료 (애드온 자체는 GNU GPL, **리깅해 내보낸 3D 모델·애니메이션 파일은 사용자 소유·상업 이용 100% 자유**) | https://extensions.blender.org/add-ons/rigify/ | 공룡(두 발 랩터/티렉스 = Bird/Human 응용 + 꼬리·턱 본 추가, 네 발 스테고/트리케라 = Quadruped 응용)에 **가장 안정적이고 저작권 걱정 없는 확실한 무료 해법**. |
| **UniRig** (VAST-AI) | **사람형 + 네 발·두 발 공룡·임의 형태** | **자동** (AI 뼈대+스킨웨이트 생성) | **웹/Spaces로만 가능** (로컬은 NVIDIA CUDA + `flash-attn`/`spconv` 필요) | **MIT License** — 상업 이용·수정 자유 (공식 리포지토리 기준) | https://github.com/VAST-AI-Research/UniRig <br> https://huggingface.co/spaces/MohamedRashad/UniRig | 공룡·크리처 자동 초벌 리깅에 유망. 커뮤니티 Space 안정성·대기열은 실행 시점 확인 필요. 뽑은 뒤 Blender에서 웨이트 보정 권장. |
| **RigNet** | 임의 형태 (네 발·두 발 포함) | 자동 | **웹/로컬 모두 비추천** (CUDA 의존 구형 연구 코드) | GNU GPLv3 | https://github.com/zhan-xu/RigNet | 연구용 구버전 모델이라 최신 UniRig나 Blender 수동 리깅 대비 실무 활용도 낮음. |
| **Meshy / Tripo 자동 리깅** | **사람형 + 네 발 동물(Quadruped)** | **자동** | **웹으로만 가능** | Meshy Free: **CC BY 4.0**(출처 표기·공개 강제, 무료 애니메이션 프리셋 약 20종 제한) / Tripo Free: **비상업용 제한** | https://www.meshy.ai <br> https://www.tripo3d.ai | 두 발 공룡(꼬리 큰 티렉스 등)은 Quadruped/Humanoid 어느 쪽에도 완벽히 맞지 않을 수 있어 Blender 보정 필요. |

---

## 4. 다듬기용 무료 도구 (Blender)

AI가 만든 3D 모델은 보통 면 수가 수만~수십만 개로 무겁고 사실적 PBR 재질이 섞여 있어, 무료 오픈소스 **Blender**(AMD Radeon 840M에서 로컬 실행 가능)로 다듬는 단계가 필수입니다. 가져온 `.glb`에 ① **Decimate 모디파이어**(Collapse/Planar)로 면 수를 Horango 저폴리 기준(재료·무기 300~1,500트라이, 캐릭터·공룡 2,000~5,000트라이)까지 줄이고, ② **재질 단순화·Bake**로 거친 Metallic/Roughness 맵을 제거하거나 `Base Color`만 1장 텍스처(256~512px)로 구워 손그림 단색/그라데이션 톤(Quaternius·KayKit 화풍)에 맞춘 뒤, ③ 중심점(Origin)과 크기·축(+Z/+Y)을 정리해 Unity용 `.glb` 또는 `.fbx`로 내보냅니다.

---

## 5. 우리 게임 기준 추천 흐름 (한 줄)

> **정적 에셋(원시 무기·공룡 재료·뼈 모루)**: 원화(정면) → **Hugging Face Spaces의 Microsoft TRELLIS.2(MIT)**로 GLB 생성 → **Blender**에서 Decimate(면 줄이기) + Base Color 단순화 Bake → Unity 임포트 / **캐릭터·공룡**: 기존 CC0 리깅 모델(Quaternius·Gobkit·KayKit)을 우선 쓰고, 새 모델이 꼭 필요하면 사람형은 **Mixamo 또는 AccuRIG**, 공룡형은 **UniRig(HF Space) 초벌 후 Blender(Rigify/수동 웨이트)**로 마무리.

— 조사 완료 (agy, 2026-12-02)
