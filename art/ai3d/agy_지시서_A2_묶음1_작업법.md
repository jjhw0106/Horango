# agy 지시서: A2 묶음 1 (장비 9종) 작업법 (2026-12-17, G6000 Claude)

무엇을 만들지는 `art/ai3d/agy_지시서_A2_장비27.md`(99-1)가 정한다. 이 문서는 **어떻게** 만드는지를 정한다. 사용자 지시로 확인 없이 끝까지 진행한다. 진짜 막힐 때만 멈춘다.

## 0. 먼저: 스킬 설치 마무리
- `powershell.exe -Command '$env:TEMP'`가 WSL 연동에서 멈췄다. **%TEMP%를 쓰지 말고** `C:\Users\Public\blender-skills`(WSL 경로 `/mnt/c/Users/Public/blender-skills`)에 clone한다.
- 나머지는 `agy_지시서_blender스킬설치.md` 그대로 한다. Defender 검사, 위협이 나오면 중단, 설치, BLENDER_EXE, `--which`, 보고서 순서다.
- 보고서 두 파일은 아래 브랜치에 커밋한다.

## 1. 브랜치
```bash
cd "/mnt/c/workspace/02. programming/00. my-project/Horango"
git fetch origin && git switch -c ai3d-equipment-a2 --track origin/ai3d-equipment-a2
```
이 브랜치에는 원화(`conceptArt/equipment/<id>/<id>_front.png`와 `<id>.txt`)와 도구가 들어 있다.
- 도구: `art/ai3d/tools/texfix/`, forge 방패 슬롯, 측정 도구 `art/ai3d/quality/tools/`
- 각 `<id>.txt`의 '게임 속 크기'와 '3D 주의'를 꼭 읽는다.
- **push는 하지 마라.** 묶음이 끝나면 Claude가 확인한 뒤 push한다.

## 2. 묶음 1 대상
stone_axe, stone_pickaxe, stone_hammer, stone_sword, stone_spear, wood_bow, wood_shield, hide_helmet, hide_armor

- `art/ai3d/equipment/stone_axe`와 `hide_helmet`에 예전 agy 시안으로 만든 결과물이 있다면 **사용자 원화로 새로 만든다.** 예전 것은 덮어쓴다.

## 3. 1종 만드는 순서 (작업 폴더: `C:\workspace\00. tools\work\a2\<id>\`)
1. **후보 16개.** TRELLIS.2로 시드 8개(0~7) × `1024_cascade`, `1536_cascade`를 만든다.
   - `run_trellis2.py`는 실행할 때마다 모델을 새로 불러온다. 그래서 파이프라인을 **한 번만 불러와** 16개를 연달아 만드는 반복 스크립트(`art/ai3d/tools/a2_candidates.py`)를 새로 쓴다. 상용 안전 경로(`commercial_safe_export`, RMBG 차단)는 그대로 쓴다.
   - 내보낼 때 텍스처는 1024, 삼각형 목표는 무기 700, 방패 800, 투구 1000, 갑옷 2200이다.
2. **자동 선정.**
   - 후보 폴더에 Blender `art/ai3d/quality/tools/measure.py`를 돌린다(출력 폴더는 Windows 경로).
   - 이어서 `analyze.py`를 돌린다(`QA_RENDERS=<출력 폴더>/`). 설정 JSON은 `{후보이름(소문자): {"front_image": "<원화 절대경로>", "target_tris": N, "bg_tol": 20}}` 형식으로 만든다.
   - 점수 = `iou − 0.02 × pal_de`이고, 상위 2개를 눈으로 보고 1개를 고른다. 고른 이유를 한 줄 적는다.
   - **1536이 1024보다 나은지** 묶음 1의 9종으로 비교해 보고서에 적는다(이긴 횟수, 평균 iou, 시간).
3. **텍스처 보정.** `texfix.py 후보.glb fixed.glb --concept <원화> --project 1 --delight 1 --palette 0.7 --report texfix.json`
   - `align_iou`가 0.75보다 낮으면 원화와 모델의 앞쪽이 다를 수 있다. 렌더로 방향부터 확인한다.
   - 옆과 뒤에서 원화가 늘어나 찍힌 곳이 심하면 `--project 0.7`로 낮춘다.
4. **forge 마무리.** 레시피는 `art/ai3d/equipment/<id>/<id>_recipe.json`으로 **반드시 남긴다.** 나중에 새 몸으로 다시 돌린다.
   - **무기(도끼, 곡괭이, 망치, 검, 창, 활)**
     - ops: `import(fixed.glb)` → 필요하면 `rotate`(자루 +Z, 날 +X) → `scale_to`(`axis:"z"`, `length_cm`는 txt의 가장 긴 변) → `origin_frac`(쥐는 자리) → `decimate`(≤800)
     - 파츠: `"weapon": true`, `"bone": "handslot.r"`
     - 활은 시위까지 포함하고 원점은 가운데 손잡이다.
   - **방패(wood_shield)**
     - 파츠: `"shield": true`(뼈는 `handslot.l`로 자동)
     - 방패 파일 규칙은 **KayKit Barbarian 둥근 방패와 같은 축**이다. 원판은 XZ 평면, 앞면(바깥)은 -Y, 원점은 원판 중심이다. 그래서 `rotate`로 원화 정면(TRELLIS +Z = Blender -Y)이 -Y를 보게 둔다.
     - `scale_to`로 지름을 맞추고 ≤900으로 줄인다.
     - txt 주의대로 후면이 평평하게 막혔으면 손잡이를 `box`로 따로 붙여도 된다.
     - 검사는 통과 기준 12동작 + `Block`, `Blocking`, `Block_Hit`이다(forge가 자동으로 넣음). **뚫림 0**이어야 한다(손·손목 제외).
     - 예시: `art/ai3d/tools/forge/examples/shield_test.json`
   - **투구(hide_helmet)**
     - ops: `import(fixed.glb)` → `fit_around`(`bones:["head"]`, `z_min:"head_center"`) → `cut`(`keep:"above"`) → `push_out`(`gap_cm 2`) → `solidify`(1.5) → `decimate`(≤1200)
     - 뚫림 0, 눈·입이 열려 있어야 한다.
   - **갑옷(hide_armor)**
     - 같은 fixed.glb를 파츠 3개로 `import`한다.
     - `Armor_Chest`(chest): `cut left/right`로 어깨 바깥을 잘라낸다.
     - `Armor_Shoulder.l/.r`(upperarm.l/.r): 어깨 쪽만 남긴다.
     - 각각 `fit_around`/`push_out`(간격 2cm) → `solidify` → `decimate`를 거치고, 합계 ≤2500이다.
     - 몸통이 꽉 찬 덩어리라 반드시 `push_out`으로 속을 비운다.
   - **공통:** `"export": "<id>.glb"`, `"render"`에 `["worst","all"]`을 넣는다. 결과로 `<id>.glb`, `<id>_report.json`, `<id>_sheet.png`가 나온다. **경고가 0이어야 통과다.**
5. **다시 측정.** 최종 `<id>.glb`를 measure와 analyze로 원화와 비교한다.
   - 장비 합격선(quality_plan 5절): 실루엣 ≥ 0.80, ΔE ≤ 6, |dL| ≤ 4, 구운 그늘 ≤ 0.35, 선명도 ≥ 0.6, 뚫림 0
   - 떨어지면 3번이나 4번을 고쳐서 다시 잰다. 3바퀴 안에 안 되면 가장 나은 것과 실패 이유를 적는다.

## 4. 묶음 1 납품
- 종마다: `art/ai3d/equipment/<id>/` 아래 `<id>.glb`, `<id>_report.json`(forge), `<id>_sheet.png`(forge), `<id>_recipe.json`, `<id>_metrics.json`(5번), `<id>_texfix.json`
- `art/ai3d/equipment/batch1_sheet.png`: 종마다 한 줄. 원화 | 게임 시점 | 정면 | 옆(V1에 붙인 렌더)
- `art/ai3d/equipment/batch1_metrics.json`: 9종 지표와 합격 여부, 1024 vs 1536 비교
- `art/ai3d/progress.md`에 한 줄을 적고 **커밋한 뒤 멈춰서 보고한다.** push하지 마라.
- 후보 GLB와 중간 파일은 작업 폴더(`00. tools/work/a2`)에만 두고 커밋하지 마라.

## 5. 지킬 것
- push·PR 금지, unity/ 수정 금지, 원화 파일 수정 금지
- 결과는 직접 실행한 출력만 적는다. 숫자는 report와 metrics 파일 그대로 옮긴다.
