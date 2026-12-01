# 원시섬(가제, PrimalIsle) 아트 스타일 가이드

모든 `image-generator` 프롬프트는 이 문서를 최우선 기준으로 삼는다. 만들 목록은 같은 폴더의 `asset_manifest.json`.

## 0. 게임 소개 (그림 방향 잡는 용)
- 공룡이 사는 원시 섬에서 **자원을 캐고 → 기지를 짓고 → 공룡을 사냥해 희귀 재료를 얻어 → 무기·방어구·기지를 업그레이드**하는 생존·건축 게임.
- 섬 지역: 남쪽 해변·초원 야영지 / 서북쪽 울창한 숲 / 동쪽 회색 바위 언덕 / 북쪽 잿빛 황무지와 멀리 연기 나는 화산.
- 3D 모델은 이미 정해져 있다 — Quaternius "Stylized Nature MegaKit"(부드러운 손그림 질감의 저폴리 자연), KayKit Adventurers(둥글고 귀여운 저폴리 사람), Quaternius 공룡(단순한 저폴리). **2D는 이 3D 톤에 맞춘다.**

## 1. 기본 규격
- **게임 장르 / 엔진**: 3D 쿼터뷰 생존·건축 RPG / Unity 6 (URP)
- **아이콘 시점**: 살짝 위에서 본 3/4 시점, 물건 하나가 가운데
- **아트 스타일**: 스타일라이즈드 저폴리 + 손그림 질감, 둥글고 친근한 형태, 따뜻하고 부드러운 색 (사진풍·어두운 하드코어풍·픽셀아트 금지)
- **해상도 기준**: 아이콘 256x256 (생성은 1024 정사각) · UI 테두리 512x512 · 콘셉트 아트 1920x1080

## 2. 시각 일관성 규칙
- **외곽선**: 짙은 갈색 `#3A2A1E` 얇은 외곽선 (굵지 않게, 아이콘 크기 대비 약 1.5%)
- **조명 방향**: 왼쪽 위 45도, 부드러운 셀 셰이딩 2~3단계, 아래쪽에 은은한 반사광
- **핵심 팔레트**:
  - 주조색(자연): 풀 `#86A94E`, 숲 `#5D7F3B`, 흙 `#B39367`, 모래 `#E6D3A0`, 바위 `#8E8C78`
  - 보조색(재료): 나무 `#8A5A36`, 가죽 `#9C6B43`, 뼈 `#EDE3CC`, 돌 `#7D7F80`
  - 강조색(희귀): 비늘 청록 `#3FA7A0`, 호박 `#E8A33D`, 흑요석 `#3B2F4A`, 용암 `#FF7A1A`
- **단계별 느낌**: 1단계(돌·나무·가죽) 소박하고 투박하게 → 2단계(뼈·이빨·비늘·흑요석) 날카롭고 장식 추가 → 3단계(용암 핵·티렉스 이빨) 은은한 발광, 가장 화려하게
- **금지 요소**: 텍스트·숫자·로고·서명·워터마크, 포토리얼리즘, 피 표현, 과도한 노이즈, 프레임 잘림, **기존 게임(듀랑고·ARK·몬스터헌터·마인크래프트 등)의 캐릭터·아이템 디자인 모방**

## 3. `image-generator` 공통 프롬프트 규칙
- **공통 프리픽스**:
  > `stylized low-poly hand-painted game asset, soft rounded friendly shapes, warm gentle colors, thin dark brown outline, top-left lighting with soft cel shading, centered composition with generous padding, prehistoric island survival theme`
- **투명 배경 대상 서픽스** (아이콘·UI):
  > `isolated single object on a completely flat solid #FF00FF magenta background, no drop shadow on background, no gradient, no floor, no text`
  - 물건 자체에는 마젠타·분홍을 쓰지 않는다.
- **콘셉트 아트 서픽스**:
  > `full frame scene, elevated three-quarter view, soft sunlight, no borders, no text, no UI overlay`

## 4. 기준 레퍼런스 에셋 (Style Anchors)
- 콘셉트 기준: `final/concept/concept_island.png` (원본: `_raw/concept_island.png`, 확정 완료 1920x1080)
- 아이콘 기준: `final/icons/stone_axe.png` (원본: `_raw/stone_axe.png`, 확정 완료 256x256 — 나머지 아이콘은 이 그림을 레퍼런스로 넘겨 화풍·빛·외곽선 굵기를 맞춘다)
- UI 기준: `ui_panel`
