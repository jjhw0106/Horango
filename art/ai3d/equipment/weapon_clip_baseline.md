# 무기 뚫림 기준표 (`hero_base_v1.glb` 기준, 2차 판정 규칙 반영)
- **기준 몸**: `art/ai3d/rigged/hero_base_v1.glb` (`1.65m`, `1cm = 0.013547`)
- **기준 무기**: KayKit `1H_Axe` (`Barbarian.glb` `handslot.r`, `274 tris`, `52.7×13.7×91.9cm`)
- **허용 기준 (Claude 확정)**: 동작마다 **`<= max(KayKit 1H_Axe, 10점)`** 이면 합격.

| 동작 (`PASS_ANIMS`) | KayKit `1H_Axe` | 허용 상한 | `stone_axe` | `stone_pickaxe` | `stone_hammer` (z=0.17, 76cm) | `stone_sword` | `stone_spear` (z=0.40, 182cm) | `wood_bow` |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `Idle` | 0 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| `Walking_A` | 0 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| `Running_A` | 4 | 10 | 4 | 3 | 1 | 6 | 6 | 6 |
| `Running_B` | 39 | 39 | 28 | 7 | 35 | 5 | 100* | 1 |
| `1H_Melee_Attack_Chop` | 0 | 10 | 0 | 0 | 3 | 2 | 0 | 0 |
| `1H_Melee_Attack_Slice_Horizontal` | 0 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| `1H_Melee_Attack_Stab` | 0 | 10 | 0 | 0 | 7 | 0 | 3 | 0 |
| `1H_Ranged_Shoot` | 6 | 10 | 0 | 2 | 6 | 8 | 8 | 0 |
| `PickUp` | 0 | 10 | 0 | 0 | 0 | 0 | 1 | 2 |
| `Hit_A` | 0 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| `Death_A` | 0 | 10 | 0 | 0 | 0 | 0 | 10 | 0 |
| `Jump_Idle` | 0 | 10 | 0 | 0 | 6 | 0 | 0 | 0 |
| **판정 (`<= max(KayKit,10)`)** | 기준 | 상한 | **PASS** | **PASS** | **PASS** | **PASS** | **초과 (Running_B 100*)** | **PASS** |
