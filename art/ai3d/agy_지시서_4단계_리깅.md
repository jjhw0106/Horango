# agy 작업지시서 — 4단계: 캐릭터 뼈대·동작 입히기 → 주인공 교체

> 2026-12-11 Claude 작성. **이 지시서가 `GEMINI.md`의 '조사 담당·쓰기 범위' 규칙보다 우선한다(이번 작업 한정).**
> 작업 폴더(WSL): `/mnt/c/workspace/02. programming/00. my-project/Horango/.claude/worktrees/ai3d-trellis` (브랜치 `ai3d-trellis`)
> 원본 폴더 `.../Horango`(main)는 **열지도 고치지도 않는다.**

## 0. 왜 하는가
`art/ai3d/characters/*/*.glb` 13개는 뼈대·동작이 없는 정지 모델이다(skins 0, animations 0).
게임 주인공은 KayKit `Barbarian.glb`의 뼈대와 동작 76개를 **Legacy 애니메이션(뼈 이름·경로로 재생)**으로 쓴다.
그래서 새 몸을 **Barbarian의 뼈대에 그대로 입혀야** 게임 코드 수정 없이 걷기·공격·구르기가 된다.

## 1. 지켜야 할 것 (어기면 게임이 깨짐)
- 기준 파일: `unity/Assets/Game/Resources/Models/characters/Barbarian.glb` — **읽기만**, 덮어쓰거나 지우지 않는다(되돌리기용).
- 뼈: **이름·부모·개수·순서를 Barbarian과 똑같이.** 뼈를 추가·삭제·이름 변경하지 않는다. 관절 위치만 새 몸에 맞게 옮길 수 있다.
- 동작: Barbarian의 동작 **76개를 이름 그대로** 넣어서 내보낸다(`Idle`, `Walking_A`, `Running_B`, `1H_Melee_Attack_Chop`, `Dodge_Forward`, `Jump_Idle` …).
- 무기 자리: `1H_Axe` 오브젝트를 **오른손(`handslot.r`) 아래에 원래대로 남긴다** — 게임이 이걸 찾아 무기를 붙인다. 없으면 무기가 안 보인다.
- `Barbarian_Hat`, `Barbarian_Cape`, 그 밖의 KayKit 몸 메시는 지운다(지운 이름은 보고서에 적기).
- 메시: 삼각형 수는 원본 그대로(약 4,000). 텍스처는 원본 1장 그대로. 면을 늘리지 않는다.
- 외부 사이트 업로드·회원가입·결제 금지(Mixamo 등 쓰지 않음). 새 프로그램 설치 금지.
- 게임 코드(`unity/Assets/Game/Scripts/`, `Editor/`, `Tests/`)는 고치지 않는다. 코드를 고쳐야만 된다면 **멈추고 보고**.
- git: **커밋만** 한다(브랜치 `ai3d-trellis`). `git push`, PR, main 전환·머지는 하지 않는다. `git clean`, `git reset --hard` 금지.

## 2. 도구
- Blender: `C:\workspace\00. tools\blender\5.3.1\` 안의 `blender.exe` (백그라운드 `-b --python` 실행). 미리보기 렌더는 **EEVEE**(Workbench는 어둡게 나옴).
- 유니티 점검: 작업 폴더에서 `tools/unity.sh check-models`, `tools/unity.sh test`, `tools/unity.sh playtest` (유니티 창을 따로 열지 않는다 — 한 프로젝트는 한 번에 하나만 열림).
- 스크립트는 `art/ai3d/tools/rig/`에 저장해 다시 돌릴 수 있게.

## 3. 방법 (권장)
1. Blender에서 `Barbarian.glb`를 가져온다 → 뼈대(armature)와 동작 76개 확인.
2. 새 몸 `art/ai3d/characters/<이름>/<이름>.glb`를 가져와 발바닥 Z=0, 키를 Barbarian 몸 키에 맞추고, **앞 방향을 Barbarian과 같게** 돌린다.
3. 자세 차이 처리: 새 몸은 팔이 아래로 내려간 A자세, Barbarian 뼈대 기본 자세는 T자세다.
   - 뼈대 사본을 Edit 모드에서 새 몸 관절(어깨·팔꿈치·손목·골반·무릎·발목·목·머리)에 맞춘다 → 자동 가중치로 붙인다 →
     Pose 모드에서 팔을 Barbarian 기본 자세(T자세)로 올린다 → 메시에 모디파이어 적용 → **메시가 T자세가 됨**.
   - T자세가 된 메시를 **원래 Barbarian 뼈대**에 다시 자동 가중치(With Automatic Weights)로 붙인다.
     (관절 위치를 몸에 맞게 조금 옮기는 건 괜찮다. 뼈 이름·부모·개수는 그대로.)
4. 가중치 손보기: 머리카락·포니테일·망토·허리 주머니는 머리/가슴/골반 뼈를 따라가게. 겨드랑이·사타구니가 찢어지거나 늘어나지 않게.
5. GLB로 내보낸다(동작 76개 모두 포함, 텍스처 포함): `art/ai3d/rigged/<이름>/<이름>_rigged.glb`.

## 4. 검수 (직접 열어 본 것만 '양호'라고 쓴다)
- 스크립트로 비교 출력: 뼈 이름·부모 목록과 동작 이름 목록이 Barbarian과 **100% 같은지**, `1H_Axe`가 `handslot.r` 아래에 있는지, 삼각형 수.
- 렌더 한 장(`art/ai3d/rigged/<이름>/<이름>_poses.png`): 동작 8개 `Idle`, `Walking_A`, `Running_B`, `1H_Melee_Attack_Chop`, `Dodge_Forward`, `Jump_Idle`, `PickUp`, `Death_A` 의 중간 프레임을 정면·옆 두 방향으로.
- 렌더를 직접 보고 확인: 팔·다리·목 찢어짐, 뾰족하게 늘어남, 몸 관통, 머리카락이 몸에 박힘, 손에 `1H_Axe`가 제대로 쥐어졌는지.

## 5. 단계와 멈춤
- **1단계**: `survivor_male_v1` **하나만** 2~4절대로 → `art/ai3d/rigged/report.md`에 결과(비교 출력·렌더 경로·문제점) → **멈추고 사용자 확인을 기다린다.**
- **2단계 (사용자 OK 후)**: 게임 주인공 교체.
  1. `tools/unity.sh check-models --baseline` (바꾸기 전 기준 사진)
  2. `art/ai3d/rigged/survivor_male_v1/survivor_male_v1_rigged.glb` → `unity/Assets/Game/Resources/Models/characters/Survivor_Male_V1.glb` 로 복사
  3. `unity/Assets/Game/Resources/Data/model_catalog.json`의 **`characters.barbarian` 항목**: `id`는 그대로, `path`만 `characters/Survivor_Male_V1`로, `name_ko` "생존자 남1(주인공)", `source`에 "원화 → TRELLIS.2(MIT) + KayKit Adventurers 뼈대·동작(CC0)", `attach`에서 지운 이름 빼기, `size_m`·`anims`는 그대로.
  4. `tools/unity.sh check-models` → `tools/unity.sh test`(전부 통과) → `tools/unity.sh playtest`(사진 `unity/Build/demo/`를 직접 열어 확인).
  5. `git diff`에 `Water.mat` 변경이 보이면 되돌린다(점검 도구의 원래 부작용).
  6. `docs/LICENSES.md`에 출처 한 줄, `docs/decisions.md`에 결정 한 줄 → 커밋 → 결과를 report.md에 → **멈춤**.
- **3단계 (사용자 OK 후)**: 나머지 생존자 5종(`survivor_male_v2/v3`, `survivor_female_v1/v2/v3`)을 같은 방법으로 리깅만 해서 `art/ai3d/rigged/`에 둔다(게임에는 아직 넣지 않음).
- 용병 7종은 이번에 하지 않는다(무기가 몸에 붙어 있고, 기수 2종은 짐승과 한 덩어리라 사람 뼈대로 안 됨).

## 6. 끝나면
- 단계마다 `art/ai3d/progress.md`에 한 줄 추가(시각 | 한 일 | 다음).
- 화면에 결과 파일 경로와 요약을 5줄 이내로.
- 임시 파일은 `/tmp`에만. 작업공간 최상위(`C:\workspace`)에 `_tmp_*` 파일을 남기지 않는다.
