#!/usr/bin/env bash
# 유니티를 화면 없이(배치 모드) 돌린다. WSL에서 윈도우용 Unity.exe 를 부른다.
#   tools/unity.sh setup         프로젝트 설정·재질·씬 생성 (GameSetup)
#   tools/unity.sh test          EditMode 테스트 (섬 생성·이동·채집·제작·건축·전투·저장 규칙 + 모델 목록)
#   tools/unity.sh playtest      PlayMode 자동 시연 — 실제 게임으로 한 바퀴, 사진 unity/Build/demo/
#   tools/unity.sh shots         에디터 화면 캡처 → unity/Build/shots/*.png
#   tools/unity.sh regions       야외 지역마다 같은 구도 사진(지역 색·조명·안개 비교) → unity/Build/region_look/
#   tools/unity.sh look          화면 실험 비교(카메라 A·B·C × 툰 끔·캐릭터·전부, PC·휴대폰) → unity/Build/look/ + 비교 시트
#   tools/unity.sh look-painted  화면 방식 비교(지금 화면 대 "그림 세상": 질감 바닥·어두운 분위기·외곽선 없음, 마을·숲·바위 언덕) → unity/Build/look_painted/ + 비교 시트
#   tools/unity.sh check-models  모델 점검 + 썸네일 → unity/Build/model_check/report.md, asset_board/thumbs/
#                  check-models --baseline   지금 썸네일을 기준 사진으로 저장 (모델 바꾸기 전에 한 번)
#   tools/unity.sh pose-shots    주인공 자세 사진(서기·달리기·막기·휘두르기 × 네 방향, 장비 붙는 자리 확인) → unity/Build/pose/ + 모음 한 장 (-poseTag 이름)
#   tools/unity.sh dungeon-shots 던전만 세워 방마다 사진 → unity/Build/dungeon/*.png (-dungeonSeed 숫자)
#   tools/unity.sh build-win     PC 빌드 → unity/Build/Windows/Horango.exe
# 유니티 위치가 다르면 UNITY_EXE 환경변수로 지정. 모아 보기 그림은 PIL_PYTHON(Pillow 있는 파이썬)으로.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY_EXE="${UNITY_EXE:-/mnt/c/workspace/00. tools/unity/Editor/6000.6.8f1/Editor/Unity.exe}"
PIL_PYTHON="${PIL_PYTHON:-/mnt/c/workspace/00. tools/crawler_venv/bin/python}"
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
  setup) args=(-quit -executeMethod Horango.EditorTools.GameSetup.Run) ;;
  test) args=(-runTests -testPlatform EditMode -testResults "$(win "$LOGS")\\editmode-results.xml") ;;
  playtest) args=(-runTests -testPlatform PlayMode -testResults "$(win "$LOGS")\\playmode-results.xml") ;;
  shots) args=(-quit -executeMethod Horango.EditorTools.GameShots.Capture) ;;
  check-models)
    args=(-quit -executeMethod Horango.EditorTools.ModelCheck.Run)
    [[ "${2:-}" == "--baseline" ]] && args+=(-horangoBaseline)
    ;;
  build-win) args=(-quit -buildTarget Win64 -executeMethod Horango.EditorTools.GameBuild.Windows) ;;
  look) args=(-quit -executeMethod Horango.EditorTools.LookCompare.Run) ;;
  look-painted) args=(-quit -executeMethod Horango.EditorTools.PaintedCompare.Run) ;;
  dungeon-shots) args=(-quit -executeMethod Horango.EditorTools.DungeonShots.Capture "${@:2}") ;;
  pose-shots) args=(-quit -executeMethod Horango.EditorTools.PoseShots.Run "${@:2}") ;;
  trial) args=(-executeMethod Horango.EditorTools.TrialCompare.Run) ;;
  regions) args=(-quit -executeMethod Horango.EditorTools.RegionShots.Run) ;;
  *) sed -n '2,15p' "$0"; exit 2 ;;
esac

if [[ "$cmd" == build-win ]]; then
  # glb 안에 든 텍스처는 압축 없이 빌드에 들어간다(한 장 5.6MB) — 처리 안 된 모델이 있으면 알려 준다
  python3 "$ROOT/tools/shrink_textures.py" --check >/dev/null 2>&1 \
    || echo "[unity] 경고: 텍스처 처리가 안 된 모델이 있음(빌드가 커진다) — python3 tools/shrink_textures.py 를 돌린 뒤 다시 빌드" >&2
fi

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
grep -E "\[horango\]" "$log" | tail -20 || true

if [[ "$cmd" == check-models ]]; then
  # 분류별 모아 보기(이름표 붙은 썸네일 판) — Pillow 가 있으면
  if [[ -x "$PIL_PYTHON" ]] && [[ -f "$PROJECT/Build/model_check/report.json" ]]; then
    "$PIL_PYTHON" -I "$ROOT/tools/model_sheets.py" "$ROOT" || echo "[unity] 모아 보기 그림 실패 (점검 결과는 그대로)" >&2
  else
    echo "[unity] Pillow 파이썬이 없어 모아 보기 그림은 건너뜀 (PIL_PYTHON 지정)"
  fi
  if [[ $code -eq 1 ]]; then
    echo "[unity] 모델 점검: 문제 있음 — unity/Build/model_check/report.md 의 '문제'부터 볼 것" >&2
    exit 1
  fi
fi

if [[ "$cmd" == pose-shots && $code -eq 0 && -x "$PIL_PYTHON" ]]; then
  tag=pose; for ((i=2; i<$#; i++)); do [[ "${!i}" == -poseTag ]] && { j=$((i+1)); tag="${!j}"; }; done
  "$PIL_PYTHON" -I "$ROOT/tools/pose_sheet.py" "$PROJECT/Build/pose" "$tag" || echo "[unity] 모음 그림 실패 (사진은 그대로)" >&2
fi

if [[ "$cmd" == look && $code -eq 0 ]]; then
  if [[ -x "$PIL_PYTHON" ]]; then
    "$PIL_PYTHON" -I "$ROOT/tools/look_sheet.py" "$PROJECT/Build/look" || echo "[unity] 비교 시트 실패 (사진은 그대로)" >&2
  else
    echo "[unity] Pillow 파이썬이 없어 비교 시트는 건너뜀 (PIL_PYTHON 지정)"
  fi
fi

if [[ "$cmd" == look-painted && $code -eq 0 && -x "$PIL_PYTHON" ]]; then
  "$PIL_PYTHON" -I "$ROOT/tools/look_painted_sheet.py" "$PROJECT/Build/look_painted" || echo "[unity] 비교 시트 실패 (사진은 그대로)" >&2
fi

if [[ $code -ne 0 ]]; then
  echo "[unity] 실패 (exit $code) — 로그 끝부분:" >&2
  grep -E "error|Error|Exception" "$log" | grep -v "^UnityEngine" | tail -25 >&2 || tail -25 "$log" >&2
fi
exit $code
