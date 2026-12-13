#!/usr/bin/env bash
# 하이라이트 영상: 빌드된 exe 로 티라노 전투(치고 빠지기)를 자동으로 찍어 mp4(1080p·720p)와 GIF(16MB·10MB 이하)로 만든다.
#   tools/unity.sh build-win      # 먼저 exe
#   tools/highlight.sh [--showcase] [출력폴더]   # 기본 unity/Build/highlight
#   --showcase: 싸움 앞에 모델 점검 장면(무기 5종 바꿔 휘두르기·걷기·달리기·구르기, 약 15초)을 붙임 — 캐릭터 모델을 바꿨을 때
# 연출은 unity/Assets/Game/Scripts/HighlightDirector.cs (영상용으로만 치명타 0.3).
# ffmpeg 위치가 다르면 FFMPEG 환경변수로 지정 (윈도우 exe).
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
EXE="$ROOT/unity/Build/Windows/Horango.exe"
EXTRA=()
if [[ "${1:-}" == "--showcase" ]]; then EXTRA=(-showcase); shift; fi
OUT="${1:-$ROOT/unity/Build/highlight}"
FFMPEG="${FFMPEG:-}"
if [[ -z "$FFMPEG" ]]; then
  for c in "$(command -v ffmpeg.exe 2>/dev/null || true)" \
           /mnt/c/Users/*/AppData/Local/Microsoft/WinGet/Packages/Gyan.FFmpeg*/ffmpeg-*/bin/ffmpeg.exe; do
    [[ -n "$c" && -f "$c" ]] && { FFMPEG="$c"; break; }
  done
fi
[[ -f "$EXE" ]] || { echo "exe 없음: $EXE (tools/unity.sh build-win 먼저)" >&2; exit 2; }
[[ -n "$FFMPEG" && -f "$FFMPEG" ]] || { echo "ffmpeg 없음 — FFMPEG 환경변수로 지정" >&2; exit 2; }

FR="$OUT/frames"
mkdir -p "$FR"
echo "[highlight] 녹화 중… (1~3분)"
"$EXE" -batchmode -highlight "$(wslpath -w "$FR")" "${EXTRA[@]}" -logFile "$(wslpath -w "$FR/exe.log")" >/dev/null 2>&1 || true
[[ -f "$FR/highlight_report.txt" ]] || { echo "녹화 실패 — $FR/exe.log 확인" >&2; exit 1; }
cat "$FR/highlight_report.txt"

cd "$FR"   # 윈도우 ffmpeg 에 한글·공백 경로를 넘기지 않게 상대 경로로
ff() { "$FFMPEG" -y -loglevel error "$@"; }
PAL="split[a][b];[a]palettegen=max_colors=%s:stats_mode=diff[p];[b][p]paletteuse=dither=none:diff_mode=rectangle"
ff -framerate 30 -i f_%04d.jpg -vf "scale=in_range=pc:out_range=tv,format=yuv420p" -c:v libx264 -preset slow -crf 18 -movflags +faststart hq.mp4
ff -framerate 30 -i f_%04d.jpg -vf "scale=1280:720:in_range=pc:out_range=tv,format=yuv420p" -c:v libx264 -preset slow -crf 24 -movflags +faststart share.mp4
ff -i hq.mp4 -vf "fps=12,scale=720:-1:flags=lanczos,$(printf "$PAL" 128)" -loop 0 g720.gif
ff -i hq.mp4 -vf "fps=10,scale=600:-1:flags=lanczos,$(printf "$PAL" 112)" -loop 0 g600.gif
mv -f hq.mp4 "$OUT/highlight_1080p.mp4"
mv -f share.mp4 "$OUT/highlight_720p.mp4"
mv -f g720.gif "$OUT/highlight_720.gif"
mv -f g600.gif "$OUT/highlight_600_light.gif"
cd "$OUT"
ls -la highlight_* | awk '{printf "[highlight] %6.1fMB  %s\n", $5/1048576, $9}'
