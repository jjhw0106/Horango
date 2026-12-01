#!/usr/bin/env bash
# 유니티를 화면 없이(배치 모드) 돌린다. WSL에서 윈도우용 Unity.exe 를 부른다.
#   tools/unity.sh setup       프로젝트 설정·재질·씬 생성 (GameSetup)
#   tools/unity.sh test        EditMode 테스트 (섬 생성·이동·채집·제작·건축·전투·저장 규칙)
#   tools/unity.sh playtest    PlayMode 자동 시연 — 실제 게임으로 한 바퀴, 사진 unity/Build/demo/
#   tools/unity.sh shots       에디터 화면 캡처 → unity/Build/shots/*.png
#   tools/unity.sh build-win   PC 빌드 → unity/Build/Windows/PrimalIsle.exe
# 유니티 위치가 다르면 UNITY_EXE 환경변수로 지정.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY_EXE="${UNITY_EXE:-/mnt/c/workspace/00. tools/unity/Editor/6000.6.8f1/Editor/Unity.exe}"
PROJECT="$ROOT/unity"
LOGS="$PROJECT/Logs"
mkdir -p "$LOGS"

if [[ ! -f "$UNITY_EXE" ]]; then
  echo "Unity.exe 없음: $UNITY_EXE (UNITY_EXE 로 지정)" >&2
  exit 2
fi
win() { wslpath -w "$1"; }

cmd="${1:-}"
case "$cmd" in
  setup) args=(-quit -executeMethod Primal.EditorTools.GameSetup.Run) ;;
  test) args=(-runTests -testPlatform EditMode -testResults "$(win "$LOGS")\\editmode-results.xml") ;;
  playtest) args=(-runTests -testPlatform PlayMode -testResults "$(win "$LOGS")\\playmode-results.xml") ;;
  shots) args=(-quit -executeMethod Primal.EditorTools.GameShots.Capture) ;;
  build-win) args=(-quit -buildTarget Win64 -executeMethod Primal.EditorTools.GameBuild.Windows) ;;
  *) sed -n '2,9p' "$0"; exit 2 ;;
esac

log="$LOGS/$cmd.log"
echo "[unity] $cmd 실행 중… (로그: $log)"
set +e
"$UNITY_EXE" -batchmode -projectPath "$(win "$PROJECT")" -logFile "$(win "$log")" "${args[@]}"
code=$?
set -e

results="$LOGS/editmode-results.xml"; [[ "$cmd" == playtest ]] && results="$LOGS/playmode-results.xml"
if [[ "$cmd" == test* || "$cmd" == playtest ]] && [[ -f "$results" ]]; then
  python3 - "$results" <<'PY'
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
print(f"[unity] 테스트 {r.get('result')}: 통과 {r.get('passed')} / 실패 {r.get('failed')} / 전체 {r.get('total')}")
for tc in r.iter("test-case"):
    if tc.get("result") == "Failed":
        msg = tc.find("failure/message")
        print("  ✗", tc.get("fullname"), "-", (msg.text or "").strip()[:300] if msg is not None else "")
PY
fi
grep -E "\[primal\]" "$log" | tail -20 || true
if [[ $code -ne 0 ]]; then
  echo "[unity] 실패 (exit $code) — 로그 끝부분:" >&2
  grep -E "error|Error|Exception" "$log" | grep -v "^UnityEngine" | tail -25 >&2 || tail -25 "$log" >&2
fi
exit $code
