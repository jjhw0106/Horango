# Horango — 묶음 C: 화산 지역 '잿불 산' 원화 세트 (총 13장)

## 포함 파일 목록 및 3D 모델링 정리 메모

### C1. 불꽃 도깨비 (`creatures/ember_imp`) — 3면
- 파일: `ember_imp_front.png`, `ember_imp_side.png`, `ember_imp_back.png`
- 분류: creatures
- 게임 속 크기: 키 약 1.0m (인간 리깅 공유)
- 주요 색: `#36353B`, `#FF7A1A`, `#FFD24C`, `#6E5A4F`
- 3D 주의점: 머리 위 불꽃은 굵은 덩어리 메쉬로 고정하고, 주변에 떠 있는 작은 불티는 모델에 넣지 말고 게임 엔진 파티클로 처리.

### C2. 불 사냥개 (`creatures/fire_hound`) — 옆·정면·위 3면
- 파일: `fire_hound_side.png`, `fire_hound_front.png`, `fire_hound_top.png`
- 분류: creatures
- 게임 속 크기: 몸길이 약 1.8m
- 주요 색: `#36353B`, `#4A4E54`, `#FF7A1A`, `#FFD24C`
- 3D 주의점: 등과 꼬리의 불꽃은 2~3겹의 단순한 알파 플레인 또는 로우폴리 불꽃 덩어리로 분리해 흔들림 셰이더를 적용.

### C3. 용암 트롤 (`creatures/lava_troll`) — 3면
- 파일: `lava_troll_front.png`, `lava_troll_side.png`, `lava_troll_back.png`
- 분류: creatures
- 게임 속 크기: 키 약 3.8m (인간 리깅 공유)
- 주요 색: `#7D7F80`, `#3B2F4A`, `#FF7A1A`, `#6E5A4F`
- 3D 주의점: 용암 균열은 메쉬를 파지 말고 에미시브(발광) 텍스처로 표현하며, 흑요석 가시는 각진 저폴리 결정체로 단순화.

### C4. 불의 거인 (`creatures/fire_giant`) — 3면
- 파일: `fire_giant_front.png`, `fire_giant_side.png`, `fire_giant_back.png`
- 분류: creatures (지역 보스)
- 게임 속 크기: 키 약 5.0m (인간 리깅 공유)
- 주요 색: `#36353B`, `#4A4E54`, `#FF7A1A`, `#FFD24C`, `#6E5A4F`
- 3D 주의점: 가슴 중앙 불씨 코어와 갑옷 이음새는 에미시브 마스크로 분리해 공격 시 밝아지는 연출을 쉽게 적용.

### C5. 불의 거인 검 (`equipment/fire_giant_sword`) — 정면
- 파일: `fire_giant_sword_front.png`
- 분류: equipment
- 게임 속 크기: 전체 길이 약 3.4m
- 주요 색: `#3B2F4A`, `#FF7A1A`, `#FFD24C`, `#8A5A36`
- 3D 주의점: 검날의 용암 균열과 타오르는 날 끝은 발광 텍스처로 처리하고, 손잡이 중심축을 피벗(Pivot)으로 설정.
