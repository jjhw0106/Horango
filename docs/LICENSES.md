# 외부 에셋 출처·라이선스

외부에서 받은 파일은 합치기 전에 바이러스 검사(Windows Defender)를 하고 여기에 적는다.
받은 원본 전체는 `C:\workspace\00. tools\unity\_assets_download`에 있고, 쓰는 것만 `tools/import_assets.py`로 골라 복사한다.

| 프로젝트 안 위치 | 출처 | 라이선스 | 받은 날 · 검사 |
|---|---|---|---|
| `unity/Assets/Game/Resources/Models/nature/*` (나무·바위·풀·꽃 등 68종 + 텍스처) | Quaternius **Stylized Nature MegaKit** 무료판 — quaternius.com (OpenGameArt 배포본) | CC0 1.0 | 2026-12-01 · Defender 이상 없음 |
| `unity/Assets/Game/Resources/Models/chars/*.glb` (동작 76개 포함) | KayKit **Character Pack: Adventurers 1.0** — Kay Lousberg (GitHub KayKit-Game-Assets) | CC0 1.0 | 2026-12-01 · Defender 이상 없음 |
| `unity/Assets/Game/Resources/Models/gear/*` (도끼·검·방패 등) | 위와 같은 KayKit Adventurers | CC0 1.0 | 2026-12-01 · Defender 이상 없음 |
| `unity/Assets/Game/Resources/Models/dinos/*.glb` (공룡 6종, 동작 포함) | Quaternius **Animated Dinosaurs** — poly.pizza (개별 주소는 원본 폴더 `SOURCES.txt`) | CC0 1.0 | 2026-11-12 · Defender 이상 없음 (Plaza에서 받음) |
| `unity/Assets/Game/Resources/Fonts/NanumGothic-*.ttf` | Google Fonts `ofl/nanumgothic` (NAVER 나눔고딕) | SIL OFL 1.1 (`NanumGothic-OFL.txt` 동봉) | 2026-11-12 · Plaza에서 복사 |

직접 만든 것: 섬 지형·색 텍스처·모닥불(코드 생성). `art/`의 2D(콘셉트·아이콘·UI)는 안티그래비티 생성물.
