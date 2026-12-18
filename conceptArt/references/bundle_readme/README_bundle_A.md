# Horango — 묶음 A: 던전 1 '드라우그 무덤' 원화 세트 (총 14장)

## 포함 파일 목록 및 3D 모델링 정리 메모

### A1. 드라우그 (`creatures/draugr`) — 3면
- 파일: `draugr_front.png`, `draugr_side.png`, `draugr_back.png`
- 분류: creatures
- 게임 속 크기: 키 약 1.7m (생존자 기본 체형과 동일 4.5등신, 인간 리깅 공유)
- 주요 색: `#7A8B7E`, `#EDE3CC`, `#6E5A4F`, `#4A4E54`, `#8FE3FF`
- 3D 주의점: 가슴·팔·무릎 노출 뼈는 덩어리 메쉬로 단순화하고, 사슬갑옷은 텍스처로 처리해 리깅 안정성을 확보.

### A2. 드라우그 장수 (`creatures/draugr_brute`) — 3면
- 파일: `draugr_brute_front.png`, `draugr_brute_side.png`, `draugr_brute_back.png`
- 분류: creatures
- 게임 속 크기: 키 약 2.0m (인간 리깅 공유)
- 주요 색: `#7A8B7E`, `#6E5A4F`, `#8A5A36`, `#EDE3CC`, `#8FE3FF`
- 3D 주의점: 등에 멘 둥근 방패는 본체와 분리된 별도 부착 파츠로 모델링해 팔·어깨 변형 시 뚫림 방지.

### A3. 무덤왕 (`creatures/barrow_king`) — 3면
- 파일: `barrow_king_front.png`, `barrow_king_side.png`, `barrow_king_back.png`
- 분류: creatures (던전 보스)
- 게임 속 크기: 키 약 2.4m (인간 리깅 공유)
- 주요 색: `#7D7F80`, `#3B2F4A`, `#EDE3CC`, `#8FE3FF`, `#6E5A4F`
- 3D 주의점: 긴 왕실 망토는 다리 본과 겹치지 않게 별도 천 본(bone)을 두거나 하단을 단순 평면 덩어리로 처리.

### A4. 무덤왕 양손검 (`equipment/barrow_king_sword`) — 정면
- 파일: `barrow_king_sword_front.png`
- 분류: equipment
- 게임 속 크기: 전체 길이 약 1.9m
- 주요 색: `#7D7F80`, `#6E5A4F`, `#8A5A36`, `#8FE3FF`
- 3D 주의점: 검날 중앙 푸른 룬 문양은 폴리곤을 파지 말고 에미시브(발광) 텍스처로 표현.

### A5. 룬 제단 (`buildings/rune_altar`) — 3면
- 파일: `rune_altar_front.png`, `rune_altar_side.png`, `rune_altar_back.png`
- 분류: buildings
- 게임 속 크기: 높이 약 1.0m, 지름 약 1.2m
- 주요 색: `#7D7F80`, `#8E8C78`, `#5D7F3B`, `#8FE3FF`
- 3D 주의점: 원형 대칭 구조이므로 기본 원기둥 실루엣에 큼직한 각진 돌 블록과 발광 룬 텍스처로 마감.

### A6. 무덤 돌문 (`buildings/grave_door`) — 정면
- 파일: `grave_door_front.png`
- 분류: buildings
- 게임 속 크기: 높이 약 3.0m, 폭 약 2.6m
- 주요 색: `#7D7F80`, `#8E8C78`, `#5D7F3B`, `#7CE8A8`
- 3D 주의점: 문틀 기둥과 좌우 문짝 2개를 별도 오브젝트로 분리해 여닫힘 애니메이션 적용이 가능하게 구성.
