# Horango — 묶음 D: 마을 건물 원화 세트 (총 16장)

## 포함 파일 목록 및 3D 모델링 정리 메모

### D1. 출정 문 (`buildings/expedition_gate`) — 3면
- 파일: `expedition_gate_front.png`, `expedition_gate_side.png`, `expedition_gate_back.png`
- 분류: buildings
- 게임 속 크기: 높이 약 3.6m, 폭 약 4.5m
- 주요 색: `#8A5A36`, `#7D7F80`, `#8FE3FF`, `#FFB84D`
- 3D 주의점: 양쪽 기둥과 용머리 장식은 좌우 대칭(Mirror) 모델링으로 제작하고, 매달린 표지판과 랜턴은 별도 파츠로 분리해 흔들림 연출에 활용.

### D2. 지역 화톳불 (`props/waystone_bonfire`) — 정면
- 파일: `waystone_bonfire_front.png`
- 분류: props
- 게임 속 크기: 지름 약 1.6m, 높이 약 1.1m
- 주요 색: `#7D7F80`, `#8A5A36`, `#FF7A1A`, `#8FE3FF`
- 3D 주의점: 불꽃 메쉬는 참고용이며 실제 인게임에서는 장작과 룬스톤만 모델링하고 불꽃·불티는 파티클과 포인트 라이트로 처리.

### D3. 화로 (`buildings/stone_forge`) — 3면
- 파일: `stone_forge_front.png`, `stone_forge_side.png`, `stone_forge_back.png`
- 분류: buildings
- 게임 속 크기: 높이 약 2.2m, 폭 약 2.0m
- 주요 색: `#7D7F80`, `#8E8C78`, `#8A5A36`, `#9C6B43`, `#FF7A1A`
- 3D 주의점: 오른쪽 가죽 풀무는 별도 오브젝트로 분리해 제작 시 펌핑 애니메이션 적용이 가능하게 구성.

### D4. 모루 (`buildings/bone_anvil`) — 3면
- 파일: `bone_anvil_front.png`, `bone_anvil_side.png`, `bone_anvil_back.png`
- 분류: buildings
- 게임 속 크기: 높이 약 1.0m, 폭 약 0.9m
- 주요 색: `#7D7F80`, `#8A5A36`, `#4A4E54`
- 3D 주의점: 통나무 받침에 기댄 망치와 집게는 모루 본체와 분리해 두면 제작 모션 소품으로 재활용 가능.

### D5. 보관 상자 (`buildings/storage_chest`) — 3면
- 파일: `storage_chest_front.png`, `storage_chest_side.png`, `storage_chest_back.png`
- 분류: buildings
- 게임 속 크기: 폭 약 1.2m, 높이 약 0.85m
- 주요 색: `#8A5A36`, `#7D7F80`, `#4A4E54`, `#9C6B43`
- 3D 주의점: 상단 둥근 뚜껑과 하단 몸체를 뒷면 경첩 축 기준으로 분리해 열림·닫힘 애니메이션이 자연스럽게 동작하도록 피벗(Pivot) 설정.

### D6. 용병 숙소 (`buildings/merc_lodge`) — 3면
- 파일: `merc_lodge_front.png`, `merc_lodge_side.png`, `merc_lodge_back.png`
- 분류: buildings
- 게임 속 크기: 폭 약 6.5m, 깊이 약 5.0m, 높이 약 4.5m
- 주요 색: `#8A5A36`, `#86A94E`, `#B39367`, `#7D7F80`, `#EDE3CC`
- 3D 주의점: 방패·무기 거치대·배럴·벤치·장작 더미 등 외부 소품은 별도 모듈 파츠로 분리해 마을 곳곳에 재사용하고, 초가 지붕은 큰 덩어리 메쉬 + 텍스처로 폴리곤을 절약.
