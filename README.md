# 원시섬 (가제, PrimalIsle)

공룡 섬에서 자원을 캐고 기지를 지어, 사냥한 희귀 재료로 무기·방어구·기지를 키우는 3D 쿼터뷰 생존·건축 게임. 설계는 [SPEC.md](SPEC.md), 결정 기록은 [docs/decisions.md](docs/decisions.md).

## 명령 (WSL)
```bash
tools/unity.sh setup      # 프로젝트 설정·재질·씬
tools/unity.sh test       # EditMode 테스트 (규칙 15개)
tools/unity.sh playtest   # 자동 시연: 실제 게임으로 한 바퀴 + 사진 → unity/Build/demo/
tools/unity.sh shots      # 화면 캡처 → unity/Build/shots/
tools/unity.sh build-win  # PC 빌드 → unity/Build/Windows/PrimalIsle.exe
python3 tools/import_assets.py        # CC0 에셋 원본에서 필요한 것만 복사
python3 tools/make_asset_manifest.py  # 안티그래비티 2D 에셋 주문서(art/asset_manifest.json)
"/mnt/c/workspace/00. tools/crawler_venv/bin/python" tools/import_agy_art.py  # 납품된 아이콘·UI를 게임으로
```
- 유니티 6.6(6000.6.8f1): `C:\workspace\00. tools\unity\Editor\6000.6.8f1` (다른 곳이면 `UNITY_EXE`).
- ⚠️ 라이선스 오류(exit 198, "No valid Unity Editor license")가 나면 Unity Hub를 한 번 띄워 로그인 토큰을 갱신할 것.
- 에디터에서 열 때: Unity Hub → Add → `unity` 폴더, 씬 `Assets/Game/Scenes/Main.unity`.

## 해 보기
`unity\Build\Windows\PrimalIsle.exe` 더블클릭. 조작은 SPEC.md 6-1. 저장 파일: `%USERPROFILE%\AppData\LocalLow\PrimalIsle\PrimalIsle\save.json`

## 구조
- `unity/Assets/Game/Scripts/Core` — 규칙(순수 C#, 테스트 대상): 섬 생성, 칸 지도, 이동 …
- `unity/Assets/Game/Scripts` — 화면·입력·UI
- `unity/Assets/Game/Editor` — 설정·캡처·빌드
- `art/` — 안티그래비티가 만드는 2D(`style_brief.md`, `asset_manifest.json`, `final/`). 규칙은 루트 `GEMINI.md`
