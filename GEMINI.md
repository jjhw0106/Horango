# 프로젝트 전용 Antigravity 규칙 (게임 에셋 전담) — 원시섬(PrimalIsle)

## 1. 역할 및 경계
- 이 프로젝트에서 Antigravity의 역할은 **2D 게임 에셋(콘셉트 아트·아이템 아이콘·UI) 제작·검수·후처리 전담**이다.
- 게임 로직 코드와 유니티 프로젝트(`unity/`), 빌드·도구(`tools/`), 문서(`SPEC.md`, `docs/`)는 Claude가 담당하므로 **수정하지 않는다.** 쓰기는 `art/` 폴더 안에서만.
- 3D 모델은 CC0 에셋으로 이미 정해져 있으므로 만들지 않는다.
- 모든 에셋 작업 전 반드시 `C:\workspace\.agents\skills\game-asset-pipeline\SKILL.md`를 읽고 절차를 따른다.

## 2. 프로젝트 에셋 경로
- 스타일 가이드: `art/style_brief.md`
- 에셋 매니페스트: `art/asset_manifest.json`
- 최종 납품 폴더: `art/final/`
- 임시 생성 폴더: `art/_raw/`

## 3. 필수 실행 원칙
1. 래스터 에셋은 `image-generator` 서브에이전트로 `art/_raw/`에 생성한다.
2. **스타일 기준 먼저**: `concept_island`(콘셉트 기준)와 `stone_axe`(아이콘 기준)를 하나씩 먼저 만들어 검수·확정하고 `style_brief.md` 4장에 경로를 적은 뒤, 나머지를 일괄 처리한다. 아이콘은 `stone_axe` 최종본을 레퍼런스 이미지로 함께 넘긴다.
3. 생성된 이미지와 후처리 완료 이미지는 **반드시 `read_file`로 직접 열어 시각 검수**한다.
4. 후처리는 `C:\workspace\.agents\skills\game-asset-pipeline\scripts\postprocess_asset.py`를 사용한다(새 패키지 설치 금지).
5. `asset_manifest.json`에 미완료(`pending`) 에셋이 3개 이상이면 `batch_assets_workflow.py`를 `run_workflow`로 실행해 일괄 처리한다.
6. 파일 이름(id)은 게임 데이터가 그대로 쓰므로 바꾸지 않는다.
7. 완료 보고 시 최종 파일의 윈도우 전체 경로와 실제 해상도, 실패 항목만 간결히 정리한다.
