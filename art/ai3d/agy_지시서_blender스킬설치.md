# 지시서: blender-skills를 agy 스킬로 설치 (2026-12-17, 오케스트레이터 → 모델링PC)

목표: Blender 작업용 스킬 32개(blender-*)를 agy가 읽는 스킬 폴더에 설치하고, 이 PC의 Blender를 찾게 설정한다.

## 1) 받기
- https://github.com/EL4CTEO/blender-skills 를 작업 폴더 밖 임시 폴더(예: %TEMP%\blender-skills)에 clone한다.
- blender-* 폴더 32개를 확인한다. 각 폴더에 SKILL.md, scripts, references가 있다.
- blender-core/SKILL.md 머리의 version을 적어 둔다(노트북 쪽은 2.0.0).

## 2) 검사 (설치 전 필수)
- 받은 폴더 전체를 Windows Defender로 검사한다: `& "C:\Program Files\Windows Defender\MpCmdRun.exe" -Scan -ScanType 3 -File "<폴더>"`
- 결과 원문을 `art/ai3d/blender_skills_defender.txt`에 저장한다. 위협이 나오면 설치하지 말고 멈춘 뒤 보고한다.

## 3) 설치
- agy가 스킬을 읽는 폴더에 blender-* 32개를 그대로 복사한다.
  - 노트북에서는 워크스페이스의 `.agents\skills\<스킬이름>\SKILL.md` 구조다.
  - 이 PC에서 agy가 실제로 읽는 위치를 먼저 확인한다. 기본은 Horango 저장소의 `.agents\skills\`다. 지금은 이 폴더가 없다.
- 저장소 안에 넣었으면 `.git/info/exclude`에 `.agents/skills/blender-*/` 한 줄을 추가한다. git에는 올리지 않는다.
- 파일 내용은 고치지 않는다.

## 4) Blender 경로
- 원래 지시는 5.2 LTS 또는 5.3.x였다. 하지만 **이 PC에는 `C:\workspace\00. tools\blender-4.5.17-windows-x64\blender.exe`(4.5.17 LTS) 하나뿐이다.**
  - 새로 설치하지 말고 이 경로를 쓴다.
  - 스킬이 5.x 기능을 요구해서 실패하면, 그 실패 출력을 그대로 보고한다.
- 사용자 환경변수 BLENDER_EXE에 이 전체 경로를 넣는다(setx 또는 [Environment]::SetEnvironmentVariable(..., 'User')).
- 확인: `python <스킬폴더>\blender-core\scripts\run_in_blender.py --which` 출력이 그 경로인지 본다.

## 5) 동작 확인
- agy를 새로 시작한 뒤 스킬 목록에 blender-core 등이 보이는지 확인한다. 새로 시작할 수 없으면 그렇다고 적는다.
- blender-core 스킬로 빈 씬을 헤드리스로 열어 Blender 버전을 출력하는 정도만 시험한다. 모델링은 하지 않는다.

## 6) 보고 (`art/ai3d/blender_skills_install.md`에 적기)
- 적을 것: 설치 위치, 폴더 수(32인지), version, BLENDER_EXE 값, `--which` 출력 원문, Defender 결과, agy 스킬 목록에 보였는지.
- **직접 실행한 명령의 출력만 적는다.** 추측이나 지어낸 결과는 적지 않는다.
- 이 두 파일(defender.txt, install.md)과 이 지시서를 지금 브랜치에 커밋한다. push는 하지 않는다.
