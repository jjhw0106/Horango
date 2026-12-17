# blender-skills 설치 보고서 (2026-12-17)

## 1. 설치 위치 및 폴더 수
- **임시 클론 경로**: `C:\Users\Public\blender-skills` (WSL `/mnt/c/Users/Public/blender-skills`)
- **원본 커밋 / 태그**: `164b01d (HEAD -> main, tag: v2.1.1, origin/main, origin/HEAD) Release Blender Agent Skills 2.1.1 (#57)`
- **설치 경로**: `Horango/.agents/skills/blender-*` (`/mnt/c/workspace/02. programming/00. my-project/Horango/.agents/skills/`)
- **`.git/info/exclude` 등록**: `.agents/skills/blender-*/` 추가 완료 (git 추적 제외)
- **설치된 `blender-*` 폴더 수**: **`28`개** (참고: 지시서에 적힌 2.0.0 기준 32개에서 v2.1.1 릴리즈 시 관련 스킬 통합으로 28개 구성 — `blender-core/scripts/skill_aliases.txt`로 구 이름 호환)
- **`blender-core/SKILL.md` 머리 `version`**: `"2.1.1"`

## 2. Windows Defender 검사 결과 (설치 전)
원문 파일: `art/ai3d/blender_skills_defender.txt`
```text
Scan starting...
Scan finished.
Scanning C:\Users\Public\blender-skills found no threats.
```
- 종료 코드: `0` (위협 없음 확인 후 복사 진행)

## 3. `BLENDER_EXE` 설정 및 `--which` 출력 원문
- **Windows 사용자 환경변수 설정**: `setx.exe BLENDER_EXE 'C:\workspace\00. tools\blender-4.5.17-windows-x64\blender.exe'` (종료 코드 `0`)
- **레지스트리 확인 (`reg.exe query HKCU\Environment /v BLENDER_EXE`)**:
```text
HKEY_CURRENT_USER\Environment
    BLENDER_EXE    REG_SZ    C:\workspace\00. tools\blender-4.5.17-windows-x64\blender.exe
```
- **WSL에서 `run_in_blender.py --which` 출력 원문**:
  - `BLENDER_EXE` 미지정 시:
```text
{"ok": false, "error": "Blender not found; set BLENDER_EXE"}
EXIT=2
```
  - `BLENDER_EXE="/mnt/c/workspace/00. tools/blender-4.5.17-windows-x64/blender.exe"` 지정 시:
```text
/mnt/c/workspace/00. tools/blender-4.5.17-windows-x64/blender.exe
```
  - `BLENDER_EXE='C:\workspace\00. tools\blender-4.5.17-windows-x64\blender.exe'` 지정 시:
```text
/mnt/c/workspace/00. tools/blender-4.5.17-windows-x64/blender.exe
EXIT=0
```

## 4. 동작 확인 (헤드리스 빈 씬 버전 출력 & agy 스킬 목록)
- **헤드리스 빈 씬 시험 (`run_in_blender.py --empty --expr "import bpy; print(bpy.app.version_string)"`)**:
```text
4.5.17 LTS
EXIT=0
```
- **agy 스킬 목록 확인**: 현재 실행 중인 세션 내부에서 agy를 재시작할 수 없어, 재시작 후 스킬 목록 노출 여부는 직접 확인하지 못함 (`agy-customizations` 규칙상 Horango 저장소 내 `.agents/skills/*/SKILL.md` 경로에 배치 완료; 단 agy를 상위 `/mnt/c/workspace`에서 실행할 경우 상위 경로만 탐색함).
