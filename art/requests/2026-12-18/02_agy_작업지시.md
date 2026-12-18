# 6000 PC(모델링PC) 작업 지시 — A2 다음 차례 (2026-12-18, 99-1 → G6000_모델링PC)

아래 상자 안을 그대로 6000 PC의 Claude 세션(또는 agy)에 붙여 넣으면 됩니다.

```
[Horango 3D 작업 지시 — A2 다음 차례]
지금 하는 A2(장비 27종, 브랜치 ai3d-equipment-a2)를 먼저 끝내고 아래를 순서대로 진행해 줘. 묶음마다 끝나면 같은 방식으로 push하고 99-1에 한 줄로 알려 줘. 공통 규칙은 A2와 같아:
- TRELLIS.2 로컬, Hunyuan3D 금지, 유료 도구 금지
- 평평한 조명 원화 → 투영 bake·그늘 빼기·팔레트
- 면 수: 소품 수백 / 캐릭터·몬스터 수천 삼각형
- 합격선 미달이면 후보 seed를 늘려 다시

■ A3 — 주인공 새 기본 몸 (가장 중요)
- 원화: conceptArt/characters/hero_base_body/hero_base_body_sheet16.webp
  (16칸 시트: 정면·3/4·옆·뒤·위·얼굴. 맨몸·반바지·민머리, A자세)
- 결과: 머리·투구·갑옷·무기를 갈아 끼우는 공통 몸.
- 메시는 셋으로 나눔:
  - Body: 몸통·팔·다리
  - Head: 민머리 얼굴
  - Hair: 머리카락. 원화엔 없으니 짧은 머리 1종을 단순한 덩어리로 만들기. 투구를 쓰면 숨김.
- 뼈대 규칙 (어기면 게임이 깨짐):
  - Barbarian.glb의 뼈 41개(이름·부모·순서)와 동작 76개 이름을 그대로 둔다. Legacy 애니메이션이다.
  - 관절 위치를 옮기지 말고 메시를 뼈에 맞춘다.
  - 키 1.60~1.70m, 발바닥 높이 0.
  - handslot.r 아래 1H_Axe 자리와, 이름 Barbarian_Hat·Barbarian_Cape 오브젝트를 유지한다. 비어 있어도 된다.
  - 재현 스크립트는 art/ai3d/tools/rig/rig_character.py, 이전 문제 기록은 art/ai3d/rigged/report.md 7절.
- 검사: Idle·Running_A·1H_Melee_Attack_Chop·Dodge 계열·Hit_A·Death_A 자세에서 겨드랑이·가랑이 찢어짐이 없는지, 손가락이 뭉개지지 않는지. A2 투구·갑옷을 입혀 뚫림 자동검사(A2 기준).
- 결과물: art/ai3d/rigged/hero_base_v1.glb + 비교 렌더 + report 한 절.

■ A4 — 건물·소품 4종
- 원화:
  - conceptArt/buildings/campfire, conceptArt/buildings/workbench
  - conceptArt/props/leather_backpack, conceptArt/props/wood_torch
- A2와 같은 공정. 건물은 바닥 0·가운데 원점, 실제 크기 m로 맞춤. 횃불 불꽃은 메시 대신 빈 오브젝트 Flame 자리만 남김(게임이 효과로 그림).

■ A5 — 몬스터 (원화가 오는 대로)
- 사용자가 제미나이로 원화를 뽑는 중: draugr, draugr_brute, barrow_king, bog_draugr, bog_troll, fire_giant 등. conceptArt/creatures/<이름>에 들어오면 시작.
- 사람형 몬스터는 A3와 같은 41뼈 리깅으로 동작 76개를 그대로 쓴다. 트롤·거인은 같은 뼈를 비율째 키운다(뼈 이름·순서 유지, 키만 2.5~4m).
- 네발짐승(scale_lizard, fire_hound)은 기존 공룡 모델처럼 자체 뼈 + idle/walk/run/attack/death 5동작.

■ 품질 메모 (99-1이 게임 화면에서 본 것)
- 텍스처에 그늘이 구워지면 게임 툰 셰이더가 한 번 더 어둡게 만든다 → 그늘 빼기는 필수.
- 모서리 법선이 갈라지면 외곽선이 끊긴다 → Shade Smooth(필요한 곳만 Auto Smooth).
- 무기는 날이 +X 방향 기준. 방패는 handslot.l, KayKit 방패 행렬 기준.
```
