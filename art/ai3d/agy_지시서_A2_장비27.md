# A2 지시서 — 장비 27종 3D (6000 PC, 2026-12-17, 99-1 작성)

> 근거: 설계 `docs/design/GDD.md` §4.2·§5, 품질 보고서 `art/ai3d/quality_plan.md`, 도구 `art/ai3d/tools/forge`.
> 이 지시서대로 끝까지 진행하고, 묶음마다 push한 뒤 99-1에 한 줄로 알려 주세요. 99-1이 게임에 넣고 게임 화면을 확인한 뒤 고칠 점을 보냅니다. 승인을 기다릴 필요는 없습니다.

## 1. 대상과 원화
- 원화: 그쪽이 만든 묶음 `norse_survival_assets_31set_full`의 정면 그림(1752×2336, 회색 배경)입니다. **파일 이름은 게임 아이템 id로 바꿔 씁니다**(아래 표).
- 99-1이 쓰는 원본 폴더에는 `conceptArt/equipment/<id>/<id>_front.png`로 정리돼 있습니다(git 밖).

| 게임 id | 묶음 file_id | 크기(대략) |
|---|---|---|
| `bone_bow` | t2_wpn_bone_scale_bow | 1.42 x 0.45 x 0.09 m |
| `bone_obsidian_hammer` | t2_wpn_bone_obsidian_hammer | 0.86 x 0.45 x 0.18 m |
| `bone_obsidian_pickaxe` | t2_wpn_bone_obsidian_pickaxe | 0.88 x 0.50 x 0.13 m |
| `bone_obsidian_sword` | t2_wpn_bone_obsidian_sword | 1.05 x 0.34 x 0.09 m |
| `bone_scale_armor` | t2_arm_bone_scale_chest | 0.80 x 0.70 x 0.36 m |
| `bone_scale_helmet` | t2_arm_bone_scale_helmet | 0.33 x 0.30 x 0.34 m |
| `bone_scale_shield` | t2_arm_bone_scale_shield | 0.82 x 0.82 x 0.16 m |
| `hide_armor` | t1_arm_leather_chest | 0.78 x 0.68 x 0.34 m |
| `hide_helmet` | t1_arm_leather_helmet | 0.30 x 0.28 x 0.31 m |
| `lava_armor` | t3_arm_lava_chest | 0.86 x 0.74 x 0.38 m |
| `lava_axe` | t3_wpn_lava_axe | 0.86 x 0.46 x 0.14 m |
| `lava_bow` | t3_wpn_lava_bow | 1.48 x 0.48 x 0.10 m |
| `lava_hammer` | t3_wpn_lava_hammer | 0.88 x 0.46 x 0.20 m |
| `lava_helmet` | t3_arm_lava_helmet | 0.44 x 0.34 x 0.36 m |
| `lava_pickaxe` | t3_wpn_lava_pickaxe | 0.90 x 0.52 x 0.14 m |
| `lava_shield` | t3_arm_lava_shield | 0.86 x 0.86 x 0.18 m |
| `lava_spear` | t3_wpn_lava_spear | 2.05 x 0.30 x 0.10 m |
| `lava_sword` | t3_wpn_lava_sword | 1.22 x 0.38 x 0.11 m |
| `obsidian_axe` | t2_wpn_bone_obsidian_axe | 0.82 x 0.42 x 0.13 m |
| `obsidian_spear` | t2_wpn_bone_obsidian_spear | 1.95 x 0.28 x 0.09 m |
| `stone_axe` | t1_wpn_stone_axe | 0.75 x 0.34 x 0.09 m |
| `stone_hammer` | t1_wpn_stone_hammer | 0.82 x 0.44 x 0.17 m |
| `stone_pickaxe` | t1_wpn_stone_pickaxe | 0.85 x 0.48 x 0.10 m |
| `stone_spear` | t1_wpn_stone_spear | 1.85 x 0.24 x 0.08 m |
| `stone_sword` | t1_wpn_stone_sword | 0.95 x 0.28 x 0.08 m |
| `wood_bow` | t1_wpn_wood_bow | 1.35 x 0.42 x 0.08 m |
| `wood_shield` | t1_arm_wood_shield | 0.78 x 0.78 x 0.14 m |

## 2. 순서 — 묶음 3개, 묶음마다 push
1. **묶음 1**: 1단계 9종(stone_axe, stone_pickaxe, stone_hammer, stone_sword, stone_spear, wood_bow, wood_shield, hide_helmet, hide_armor)
2. **묶음 2**: 2단계 9종(obsidian_axe, bone_obsidian_pickaxe, bone_obsidian_hammer, bone_obsidian_sword, obsidian_spear, bone_bow, bone_scale_helmet, bone_scale_armor, bone_scale_shield)
3. **묶음 3**: 3단계 9종(lava_*)

## 3. 만드는 법 (quality_plan 2절 순위대로)
1. TRELLIS.2: 시드 8개 × (1024_cascade, 1536_cascade) 후보 → `quality/tools` 지표로 상위 2개 자동 선정 → 1개 확정. 1536이 실제로 나은지는 묶음 1에서 비교해 보고서에 적어 주세요.
2. **정면 원화 투영 굽기**(2절 2번)로 정면 디테일 회복 — 투구 X자 바느질·징, 방패 무늬처럼 원화 장식이 살아야 합니다.
3. 그늘 빼기 + 원화 팔레트 맞춤(2절 3번).
4. forge로 마무리
   - **무기·도구**(도끼·곡괭이·망치·검·창·활): 원점 = 쥐는 자리, 자루 +Z, 날 +X(그쪽 규칙 그대로. 게임 쪽에서 180° 보정). 삼각형 300~800(활은 시위 포함).
   - **방패**: 새로 **왼손 `handslot.l`** 에 붙습니다. 원점 = 손잡이(팔뚝 안쪽 가운데), 앞면이 캐릭터 바깥(-Y 쪽이 아니라 왼팔 바깥)을 보게. forge에 handslot.l 지원이 없으면 추가해 주세요. 삼각형 ≤ 900. 막기 동작(`Block`, `Blocking`, `Block_Hit`)과 통과 기준 12동작에서 몸 뚫림 0.
   - **투구**: `head` 뼈, 삼각형 ≤ 1200. 몸에 쓰는 몸은 지금 게임 주인공 V1 리깅본입니다.
   - **갑옷**: `Armor_Chest`(chest) + `Armor_Shoulder.l/.r`(upperarm) 파츠, 합계 삼각형 ≤ 2500. 원화가 정면뿐이라 옆·뒤는 TRELLIS 추정 + forge 손질로 만듭니다.
   - 텍스처 512~1024 1장, 재질 ≤ 2.
5. 합격선: quality_plan 5절의 **장비 열**(실루엣 ≥ 0.80, ΔE ≤ 6, |dL| ≤ 4, 구운 그늘 ≤ 0.35, 선명도 ≥ 0.6, 뚫림 0). 떨어지면 2절 방법으로 고쳐서 다시 재고, 3바퀴 안에 안 되면 가장 나은 것과 실패 이유를 적어 주세요.

## 4. 나중에 몸이 바뀝니다
- 사용자가 새 **기본 몸 원화**(맨몸·반바지·민머리, 16칸 시트)를 만들었습니다. 원본 폴더 `conceptArt/characters/hero_base_body/`에 있습니다.
- A6에서 이 몸으로 새 주인공을 만들면 투구·갑옷·방패는 **forge 레시피만 다시 돌려 새 몸에 맞춥니다.** 그래서 레시피 JSON을 꼭 남겨 주세요.

## 5. 납품 (브랜치 `ai3d-equipment-a2`, 직접 push)
- `art/ai3d/equipment/<id>/<id>.glb`, `<id>_report.json`, `<id>_sheet.png`, forge 레시피
- 묶음마다 `art/ai3d/equipment/batchN_sheet.png`: 원화와 3D(게임 시점·정면·옆)를 나란히 놓은 시트, 그리고 `batchN_metrics.json`
- `art/ai3d/progress.md`에 한 줄

## 6. 같이 해 줄 것 (A1 후속, 작은 일)
- quality_plan 2절 **3번(그늘 빼기·팔레트)과 4번(바위 각진 저폴리)** 을 게임에 들어간 환경 18종에 일괄 적용 → 다시 측정 → 좋아진 것만 납품(브랜치 `ai3d-a1-fix`).
- **생존자 리깅본 6종** 색 보정: 정지 GLB에만 들어간 +15% 밝기 보정을 리깅본에도 적용합니다(뼈·동작은 그대로).
- 풀·고사리·야자(실루엣 0.3~0.4)는 AI 말고 다른 방법을 검토합니다(2절 7번: 절차 생성 카드 잎, 또는 KayKit Forest CC0). 어느 쪽이 나은지 시험 결과를 한 장으로 주세요.
