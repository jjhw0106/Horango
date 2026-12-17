# forge: AI용 장비 모델링 도구 (v0.1, 2026-12-17)

**Blender 화면을 직접 만지지 마라.** 원하는 모양을 **레시피(JSON)** 로 쓰고 실행하면, forge가 Blender를 화면 없이 돌린다. 결과는 아래 세 가지다.

- **GLB:** 파츠만 담는다. 원점은 붙을 뼈 위치다.
- **`<name>_report.json`:** 삼각형 수, 크기, 몸과의 간격, 동작별 뚫림 수와 그 프레임, 규칙 위반 경고.
- **`<name>_sheet.png`:** 고정 카메라로 찍은 렌더. 행은 자세, 열은 시점이다.

숫자와 사진을 보고 레시피를 한 줄 고친 뒤 다시 돌리면 된다. 레시피가 같으면 결과도 같다. 한 번 돌리는 데 약 7~15초 걸린다(파츠 5개, 통과 기준 12동작, 5프레임 간격).

## 실행
```bash
B="/mnt/c/workspace/00. tools/blender-4.5.17-windows-x64/blender.exe"
"$B" -b --python 'C:\workspace\model\tools\forge\forge.py' -- 'C:\경로\recipe.json' 2>&1 | grep "\[forge\]"
"$B" -b --python 'C:\workspace\model\tools\forge\forge.py' -- --landmarks 'C:\workspace\00. tools\work\equip\v1_rigged.glb'
```
경로는 Windows 형식(`C:\...` 또는 `C:/...`)으로 쓴다. 예시 레시피는 `examples/`에 있다. `armor_test.json`은 방어구 4종과 시험 무기, `weapon_import_test.json`은 TRELLIS GLB를 들여와 무기로 만드는 예시다.

## 좌표와 단위
- **좌표:** Blender 월드 기준이다. 위는 +Z, 캐릭터 앞은 **-Y**, 캐릭터 왼쪽은 +X다.
- **기준 자세:** `T-Pose` 동작의 첫 프레임이다.
- **단위:** 리그 단위로 V1의 키는 2.197이다. 레시피와 보고서의 **cm는 게임 cm**다(`game_height_m` = 1.65 기준으로 환산). 레시피에는 그냥 게임 cm로 쓰면 된다.
- **위치 값:** 숫자(리그 단위) 또는 `"기준점±cm"` 문자열로 쓴다. 예: `"head_center+2"`, `"neck-4"`, `"-shoulder_x-14"`(앞의 `-`는 좌우 반전).
- **기준점:** head_top/bottom/center/front/back/half_width, neck, chest_top, shoulder, shoulder_x, arm_half_thick, spine, chest_bone, hips, torso_front/back/half_width, crotch, hips_bottom, height. 값은 `--landmarks`로 확인한다.

## 레시피
```json
{
 "name": "hide_helmet",
 "body": "C:/workspace/00. tools/work/equip/v1_rigged.glb",
 "out": "C:/.../art/ai3d/equipment/hide_helmet/forge",
 "export": "hide_helmet.glb",
 "parts": [ {"name": "Helmet", "bone": "head", "color": "#9a6a3c", "tris_max": 1200, "gap_min_cm": 1.5,
             "ops": [ {"op": "hull", "bones": ["head"]}, {"op": "inflate", "cm": 2}, ... ]} ],
 "check": {"anims": "pass", "step": 5},
 "render": {"res": 300, "views": ["game50","front","side"], "poses": [["rest",0],["Idle","mid"],["worst","all"]]}
}
```
- **파츠 이름과 붙는 뼈:** `Helmet`→`head`, `Armor_Chest`→`chest`, `Armor_Shoulder.l/.r`→`upperarm.l/.r`, `Armor_Waist`→`hips`. 무기는 `"weapon": true`, 뼈는 `handslot.r`이다.
- **무기 위치:** 무기는 원래 `1H_Axe`가 있던 자리에 그 축 그대로 놓인다.
  - 손잡이는 +Z, 머리는 위쪽이다.
  - **날 방향은 지시서대로 +X로 통일한다**(호랑고 세션 확정, 12-17). 원래 `1H_Axe`는 날이 -X라서 forge 렌더에서는 새 무기의 날이 뒤를 향해 보일 수 있다. 게임 코드가 180° 돌려서 맞추니 **무기 파일은 돌리지 마라.** 19종 모두 원점은 쥐는 자리, 자루는 +Z(머리 쪽), 날은 +X로 같은 규칙을 지키는 게 중요하다.
- **`check.anims`:** `"pass"`(통과 기준 12동작), `"all"`(76동작), 또는 이름 목록.
- **`render.poses`:** `["동작", 프레임 | "mid"]`, `["rest", 0]`, `["worst", "<파츠>" | "all"]`. `worst`를 쓰면 검사에서 가장 많이 뚫린 프레임이 자동으로 렌더된다.

### 만들기 op (파츠의 첫 op)
| op | 뜻 | 인자 |
|---|---|---|
| `hull` | 고른 뼈에 주로 붙은 몸 정점을 감싸는 볼록 껍질 | `bones`, `z_min`/`z_max`/`x_min`/`x_max`(기준점 문자열 가능), `mirror_x` |
| `box` | 상자 | `center` [x,y,z], `size_cm` [x,y,z] |
| `import` | GLB 들여오기(TRELLIS 결과). 정점을 이어 붙이고 작은 조각을 지운다. 텍스처는 유지 | `path`, `floater_ratio`(기본 0.02), `drop_floaters`(기본 true), `origin_at_bone`(완성 방어구 GLB처럼 '원점 = 붙을 뼈'인 파일을 검사할 때 true. 무기 파일은 원점=쥐는 자리라 그대로) |

### 다듬기 op
| op | 뜻 | 인자 |
|---|---|---|
| `remesh` | 복셀로 다시 짜기(고르게) | `cm` |
| `smooth` | 매끄럽게 | `iter`, `factor` |
| `inflate` | 법선 방향으로 부풀리기 = 몸과의 간격 | `cm` |
| `scale` | 중심 기준 배율 | `k` 또는 `xyz` |
| `cut` | 평면으로 잘라 한쪽만 남김 | `keep`: above·below·front·back·left·right, `at` |
| `cutout` | 상자 안의 면 지우기(얼굴 창, 겨드랑이 홈 등) | `center`, `size_cm` |
| `mirror_copy` | X 반대편에 복사 | |
| `decimate` | 삼각형 줄이기 | `tris` |
| `solidify` | 바깥쪽으로 두께(안쪽 면 = 간격 유지) | `cm` |
| `rotate` | 메쉬 회전 | `deg` [x,y,z] |
| `move` | 메쉬 이동 | `cm` [x,y,z] |
| `push_out` | 몸에 간격보다 가까운(또는 안에 든) 정점을 몸에서 간격만큼 밀어냄 | `bones`, `gap_cm`(2), `against`: hull·surface, `iter`, `smooth` |
| `fit_around` | 들여온 메쉬를 몸 부위 경계상자+간격에 맞춰 놓기(TRELLIS 투구·갑옷) | `bones`, `z_min`/`z_max`, `gap_cm`(2), `uniform`(true), `anchor`: center·bottom·top |
| `scale_to` | 한 축 길이를 맞춤(무기) | `axis`, `length_cm` |
| `origin_frac` | 경계상자 비율 위치를 원점으로(무기 쥐는 자리) | `frac` [0~1 ×3] |

**순서 권장:** 방어구는 직접 만들 때 `hull → remesh → smooth → inflate → cut… → decimate → solidify`, TRELLIS 결과를 쓸 때 `import → rotate(필요 시) → fit_around → cut/cutout → move·scale로 미세 조정 → decimate`, 무기는 `import → decimate → rotate → scale_to → origin_frac`. 색은 `color`(단색 512 텍스처)를 쓰고, `import`한 것은 원래 텍스처를 유지한다.

## 보고서 읽는 법
- **`rest_inside`:** 기준 자세에서 파츠 안에 들어간 몸 정점 수다. 0이어야 한다. `rest_where`는 그 정점들이 어디인지 알려 준다.
- **`worst`:** 검사한 동작 중 가장 많이 뚫린 순간이다(동작, 프레임, 수, 위치).
- **`gap_cm.min` / `p10`:** 파츠 표면에서 6cm 안에 있는 몸 정점까지의 최소 거리와 하위 10% 거리다. 지시서 기준은 1.5~3cm다.
- **`clip[동작] = {max, frame}`:** 5프레임 간격으로 본 최대 뚫림 정점 수와 그 프레임이다.
  - `clip_pass_fail`은 통과 기준 동작 중 0이 아닌 것의 목록이다.
  - 무기는 손·손목·handslot 정점을 빼고 센다.
- **`warnings`:** 삼각형 상한 초과, 간격 부족, 통과 기준 동작에서의 뚫림. **모두 비어야 통과다.**
- **시트:** `sheet_layout.rows`/`cols`에 각 칸이 어떤 자세와 시점인지 적혀 있다.

## 고칠 때 요령
- **어깨받이가 팔과 같이 뚫리면:** `cut above`를 `shoulder+3`처럼 더 높이 두고, `inflate`를 키워라. `hull`의 `x_max`를 줄여 팔 쪽 범위를 짧게 하는 것도 방법이다.
- **허리띠가 달리기에서 뚫리면:** 허벅지가 원인이다. 아래쪽 `cut below`를 올리고(`hips+9` → `hips+7`), `inflate`를 2.5cm로 키워라.
- **가슴판 옆이 팔에 걸리면:** `cut right/left`를 몸 쪽으로 더 들여라(`shoulder_x-6`).
- **TRELLIS 투구를 쓸 때:** 아래 '들여온 메쉬' 절의 순서를 따르라.

## 들여온 메쉬(TRELLIS) 주의
- 뚫림 검사는 '광선이 파츠 면을 몇 번 지나는가(홀짝)'로 안쪽을 판단한다. 그래서 **파츠는 닫힌 한 덩어리**여야 숫자가 맞는다. 서로 겹친 조각(돌 속에 박힌 파편 등)이 있으면 엉뚱한 뚫림이 잡힌다.
  - 예시: 시험용 부싯돌을 투구로 쓰니 겹친 파편 때문에 16점이 나왔다. `floater_ratio: 0.9`로 큰 덩어리만 남기니 3점이 됐다.
- **TRELLIS 투구·갑옷은 속이 꽉 찬 덩어리다.** 머리에 씌우면 머리 전체가 '안'으로 잡힌다. 그래서 `fit_around → cut(아랫면 제거) → push_out(안쪽 면을 몸에서 간격만큼 밀어냄) → solidify(두께)` 순서로 껍질을 만든다.
- **`push_out`**은 기본으로 고른 부위의 볼록 껍질을 기준으로 민다. 삐죽 머리 끝까지 덮는 대신 머리 모양에 딱 붙지는 않는다. 딱 붙여야 하면 `"against": "surface"`를 쓴다.
- **위치를 찾을 때:** 보고서의 `rest_where`와 `worst.where`를 본다. 뚫린 정점의 주인 뼈, 그리고 파츠 원점 기준의 중심·높이 범위(게임 cm, 위 +z, 앞 -y, 왼쪽 +x)가 나온다. 그걸 보고 `cut`, `cutout`, `move`로 고친다.

## 한계 (v0.1)
- 파츠는 뼈 하나에 단단히 붙는다(가중치 없음). 지시서 규칙과 같다.
- **`hull`의 한계:** 볼록 껍질이라 오목한 모양(목 뒤 홈 등)은 `cutout`이나 `cut`으로 만들어야 한다. `hull`은 삐죽 머리까지 감싸서 투구가 커진다. 머리 모양이 다르면 `z_min`과 `scale`로 다듬어라.
- **검사 방식:** 뚫림은 몸 정점이 파츠 안에 들어갔는지로 센다. 파츠가 얇아서 몸을 '관통'만 하는 경우는 정점이 안에 없으면 안 잡힐 수 있다. 그래서 시트로 눈 확인도 해라.
- **좌표계:** 내보낸 GLB의 좌표는 V1 리그 단위이고, 원점은 뼈 위치(T-Pose 기준), 회전은 없다.
