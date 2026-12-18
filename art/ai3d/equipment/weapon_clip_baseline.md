# 무기 뚫림 기준표 (`hero_base_v1.glb` 기준)

- **기준 몸**: `art/ai3d/rigged/hero_base_v1.glb` (Body+Head+Hair, 키 `2.2353` 리그 단위 = 게임 `1.65m`, `1cm = 0.013547` 리그 단위)
- **기준 무기**: KayKit `1H_Axe` (`unity/Assets/Game/Resources/Models/characters/Barbarian.glb`의 `handslot.r` 아래 원본 메시, 축·크기 무변경, `274 tris`, `[52.7, 13.7, 91.9]cm`)
- **검사 조건**: `forge.py` `weapon: true`, `handslot.r` 부착, `PASS_ANIMS` 12동작, `step=5`, `WEAPON_SKIP` (`hand.r`, `wrist.r`, `lowerarm.r`) 제외
- **합격 기준**: 12동작 각각에서 우리 무기의 뚫림 점 수가 KayKit `1H_Axe` 이하(`<=`)이면 합격.

## 1. KayKit `1H_Axe` vs `stone_axe` (핵심 기준 비교)

| 동작 (`PASS_ANIMS`) | KayKit `1H_Axe` (점@프레임) | `stone_axe` (점@프레임) | 판정 (`<= KayKit`) |
|---|---:|---:|:---:|
| `Idle` | 0 | 0 | PASS |
| `Walking_A` | 0 | 0 | PASS |
| `Running_A` | 4 @ 10 | 4 @ 10 | PASS |
| `Running_B` | 39 @ 15 (`head: 39`) | 28 @ 15 | PASS |
| `1H_Melee_Attack_Chop` | 0 | 0 | PASS |
| `1H_Melee_Attack_Slice_Horizontal` | 0 | 0 | PASS |
| `1H_Melee_Attack_Stab` | 0 | 0 | PASS |
| `1H_Ranged_Shoot` | 6 @ 0 | 0 | PASS |
| `PickUp` | 0 | 0 | PASS |
| `Hit_A` | 0 | 0 | PASS |
| `Death_A` | 0 | 0 | PASS |
| `Jump_Idle` | 0 | 0 | PASS |
| **종합** | **3동작 뚫림 (최악 Running_B 39)** | **2동작 뚫림 (최악 Running_B 28)** | **PASS (12/12 이하)** |

## 2. 묶음 1 무기 6종 전체 비교 (`hero_base_v1.glb`, 모델 무변경 `forge` 재검사)

(`*` 표시는 동일 동작에서 KayKit `1H_Axe`를 초과한 항목)

| 동작 (`PASS_ANIMS`) | KayKit `1H_Axe` | `stone_axe` | `stone_pickaxe` | `stone_hammer` | `stone_sword` | `stone_spear` | `wood_bow` |
|---|---:|---:|---:|---:|---:|---:|---:|
| `Idle` | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| `Walking_A` | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| `Running_A` | 4 | 4 | 3 | 3 | 6* | 23* | 6* |
| `Running_B` | 39 | 28 | 7 | 50* | 5 | 48* | 1 |
| `1H_Melee_Attack_Chop` | 0 | 0 | 0 | 11* | 2* | 0 | 0 |
| `1H_Melee_Attack_Slice_Horizontal` | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| `1H_Melee_Attack_Stab` | 0 | 0 | 0 | 7* | 0 | 2* | 0 |
| `1H_Ranged_Shoot` | 6 | 0 | 2 | 5 | 8* | 3 | 0 |
| `PickUp` | 0 | 0 | 0 | 0 | 0 | 8* | 2* |
| `Hit_A` | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| `Death_A` | 0 | 0 | 0 | 0 | 0 | 18* | 0 |
| `Jump_Idle` | 0 | 0 | 0 | 7* | 0 | 0 | 0 |
| **크기 (cm)** | 52.7×13.7×91.9 | 36.7×12.8×73.7 | 55.6×18.4×82.4 | 40.3×18.5×80.6 | 34.6×10.1×93.4 | 28.7×15.8×182.0 | 41.0×11.7×133.6 |
| **KayKit 기준 판정** | 기준 | **PASS** | **PASS** | **초과 (4동작)** | **초과 (3동작)** | **초과 (5동작)** | **초과 (2동작)** |

## 3. 요약
- `stone_axe`, `stone_pickaxe`: 12동작 전부 KayKit `1H_Axe` 이하로 **합격**.
- `stone_sword` (+2점 이내 소폭 초과 3동작), `wood_bow` (`Running_A` +2점, `PickUp` +2점; `1H_Ranged_Shoot` 0점): 비무장 달리기·줍기 포즈에서 끝단이 소폭 스침.
- `stone_hammer`: 넓은 망치 머리(두께 `18.5cm`)가 `Running_B`(50), `Chop`(11), `Stab`(7), `Jump_Idle`(7)에서 KayKit 도끼를 초과.
- `stone_spear`: `182cm` 장창을 1H `handslot.r` 동작에 장착해 `Running_A/B`, `PickUp`, `Death_A`에서 긴 자루가 몸·다리를 스침.
- 모든 무기 6종은 `rest`, `Idle`, `Walking_A`, `1H_Melee_Attack_Slice_Horizontal`, `Hit_A`에서 **0뚫림**.
