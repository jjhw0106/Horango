#!/usr/bin/env bash
# 작업 브랜치 폴더(git worktree) 관리 — main 은 직접 고치지 않고, 일마다 브랜치 폴더를 따로 만들어 PR 로 올린다.
#   tools/worktree.sh new <이름> [--base <기준>] [--no-library]
#                       origin/main(기본)에서 새 브랜치 <이름> + 폴더 .claude/worktrees/<이름>
#                       유니티 Library(약 1.3GB)를 원본에서 복사해 첫 실행을 빠르게 한다(--no-library 면 건너뜀)
#   tools/worktree.sh list            작업 폴더 목록 + 브랜치별 PR 상태
#   tools/worktree.sh sync [--reset]  원본 폴더의 main 을 origin/main 으로 갱신 (board.json 백업→복원)
#   tools/worktree.sh done <이름>     PR 이 머지됐는지 확인 → main 갱신(sync) → 작업 폴더·브랜치 정리
# 어디서 불러도(원본 폴더든 작업 폴더든) 원본 폴더를 찾아서 동작한다.
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
COMMON="$(git -C "$HERE" rev-parse --path-format=absolute --git-common-dir)"
MAIN="$(dirname "$COMMON")"            # 원본 폴더 (main 이 체크아웃된 곳)
WT_DIR="$MAIN/.claude/worktrees"
BOARD_REL="asset_board/board.json"
PR_PY="$HERE/pr.py"

say() { echo "[worktree] $*"; }
die() { echo "[worktree] $*" >&2; exit 1; }
g() { git -C "$MAIN" "$@"; }

valid_name() { [[ "$1" =~ ^[A-Za-z0-9][A-Za-z0-9._-]*$ ]] || die "이름은 영문·숫자·. _ - 만: $1"; }

copy_library() {
  local src="$MAIN/unity/Library" dst="$1/unity/Library"
  [[ -d "$src" ]] || { say "원본에 unity/Library 가 없어 복사 건너뜀(첫 실행 때 유니티가 새로 만든다)"; return 0; }
  say "유니티 Library 복사 중… ($(du -sh "$src" 2>/dev/null | cut -f1))"
  if command -v robocopy.exe >/dev/null 2>&1; then
    set +e
    robocopy.exe "$(wslpath -w "$src")" "$(wslpath -w "$dst")" /E /MT:16 /R:1 /W:1 /NFL /NDL /NJH /NJS /NP >/dev/null
    local rc=$?
    set -e
    (( rc < 8 )) || die "Library 복사 실패 (robocopy $rc)"
  else
    cp -r "$src" "$dst"
  fi
}

cmd_new() {
  local name="" base="origin/main" lib=1
  while (( $# )); do
    case "$1" in
      --base) base="$2"; shift 2 ;;
      --no-library) lib=0; shift ;;
      -*) die "모르는 옵션: $1" ;;
      *) name="$1"; shift ;;
    esac
  done
  [[ -n "$name" ]] || die "사용법: worktree.sh new <이름> [--base <기준>] [--no-library]"
  valid_name "$name"
  local path="$WT_DIR/$name"
  [[ ! -e "$path" ]] || die "이미 있음: $path"
  g show-ref --verify --quiet "refs/heads/$name" && die "브랜치가 이미 있음: $name"
  g fetch -q origin
  g worktree add -q -b "$name" "$path" "$base"
  git -C "$path" branch -q --unset-upstream 2>/dev/null || true   # origin/main 을 따라가지 않게(첫 push 때 자기 이름으로)
  (( lib )) && copy_library "$path"
  say "만듦: $path"
  say "브랜치 $name ← $base ($(git -C "$path" log -1 --format='%h %s'))"
  say "다 하면: 커밋 → python3 tools/pr.py create --title … --body-file … (그 폴더 안에서)"
}

cmd_list() {
  g worktree list
  if [[ -f "$PR_PY" ]]; then
    echo "--- PR"
    python3 "$PR_PY" list --state all --limit 10 || true
  fi
}

# main 의 변경 파일 내용이 어느 커밋에 그대로 들어 있으면 되돌려도 잃는 게 없다.
#   kept_in <파일> origin/main          → 이미 머지된 내용
#   kept_in <파일> --branches --remotes → 다른 브랜치(로컬·GitHub)에 보존된 내용 (squash 머지 때 중간 판)
kept_in() {
  local f="$1" have c; shift
  [[ -f "$MAIN/$f" ]] || return 1
  have="$(g hash-object -- "$f")"
  while read -r c; do
    [[ "$(g rev-parse -q --verify "$c:$f" 2>/dev/null)" == "$have" ]] && return 0
  done < <(g rev-list "$@" -- "$f")
  return 1
}

SYNC_BOARD=""; SYNC_SAVED=""; SYNC_TRACKED=0
restore_board() {
  # 받는 동안 git 이 지웠거나(추적 → 무시로 바뀐 첫 회) 되돌린 board.json 을 받기 전 내용으로 돌려 놓는다
  if [[ -n "$SYNC_SAVED" ]] && { (( SYNC_TRACKED )) || [[ ! -f "$SYNC_BOARD" ]]; }; then
    cp -p "$SYNC_SAVED" "$SYNC_BOARD"
  fi
}

cmd_sync() {
  local force_reset=0
  [[ "${1:-}" == "--reset" ]] && force_reset=1
  local cur; cur="$(g symbolic-ref --short HEAD)"
  [[ "$cur" == main ]] || die "원본 폴더가 main 이 아님($cur) — 손으로 확인할 것"
  g fetch -q --prune origin

  # 1) 막히는 것부터 전부 확인(아직 아무것도 안 바꿈)
  local -a revert=() blocked=() elsewhere=()
  local f
  while IFS= read -r -d '' f; do
    [[ "$f" == "$BOARD_REL" ]] && continue
    if kept_in "$f" origin/main; then revert+=("$f")
    elif kept_in "$f" --branches --remotes; then
      if (( force_reset )); then revert+=("$f"); else elsewhere+=("$f"); fi
    else blocked+=("$f"); fi
  done < <(g diff --name-only -z HEAD)
  if (( ${#blocked[@]} )); then
    say "main 에 아직 올리지 않은 변경이 있어 멈춤(이 파일들을 먼저 브랜치로 옮길 것):"
    printf '  %s\n' "${blocked[@]}" >&2
    exit 1
  fi
  if (( ${#elsewhere[@]} )); then
    say "main 의 변경이 origin/main 엔 없지만 다른 브랜치에 보존돼 있음(squash 머지 등):"
    printf '  %s\n' "${elsewhere[@]}" >&2
    say "PR 로 머지된 게 맞으면: tools/worktree.sh sync --reset"
    exit 1
  fi
  local -a ahead=()
  mapfile -t ahead < <(g rev-list origin/main..HEAD)
  local mode=ff
  if (( ${#ahead[@]} )); then
    # main 에만 있는 커밋: 그 커밋들이 고친 파일이 origin/main 과 같으면(이미 머지됨) 되돌려도 된다
    local -a touched=()
    mapfile -t touched < <(g diff --name-only "origin/main...HEAD")
    if g diff --quiet origin/main HEAD -- "${touched[@]}"; then
      mode=reset
    elif (( force_reset )); then
      local c
      for c in "${ahead[@]}"; do
        g branch -a --contains "$c" --format='%(refname:short)' | grep -qvxE 'main|origin/main|origin/HEAD' \
          || die "커밋 $(g log -1 --format='%h %s' "$c") 이 main 에만 있음 — 되돌리면 잃어버림"
      done
      mode=reset
    else
      say "main 에만 있는 커밋이 있어 멈춤:"
      g log --format='  %h %s' origin/main..HEAD >&2
      say "다른 브랜치에도 들어 있고 PR 로 머지됐다면: tools/worktree.sh sync --reset"
      exit 1
    fi
  fi

  # 2) board.json 백업 (git 에서 빠진 뒤 처음 받을 때 git 이 지우므로 복원까지)
  SYNC_BOARD="$MAIN/$BOARD_REL"; SYNC_SAVED=""; SYNC_TRACKED=0
  if [[ -f "$SYNC_BOARD" ]]; then
    mkdir -p "$MAIN/asset_board/backups"
    SYNC_SAVED="$MAIN/asset_board/backups/sync-board-$(date +%Y%m%d-%H%M%S).json"
    cp -p "$SYNC_BOARD" "$SYNC_SAVED"
    g ls-files --error-unmatch "$BOARD_REL" >/dev/null 2>&1 && SYNC_TRACKED=1
  fi
  trap restore_board EXIT

  # 3) 이미 머지된 변경을 되돌리고 받는다
  (( ${#revert[@]} )) && { say "이미 origin/main 에 있는 변경 ${#revert[@]}개를 되돌림"; g checkout -q -- "${revert[@]}"; }
  (( SYNC_TRACKED )) && g checkout -q -- "$BOARD_REL"
  local before; before="$(g rev-parse --short HEAD)"
  if [[ $mode == ff ]]; then
    g merge -q --ff-only origin/main
  else
    say "main 에만 있던 커밋 ${#ahead[@]}개는 이미 머지됨 → origin/main 으로 맞춤"
    g reset -q --keep origin/main
  fi
  restore_board
  trap - EXIT
  say "main: $before → $(g log -1 --format='%h %s')"
  [[ -n "$SYNC_SAVED" ]] && say "board.json 백업: ${SYNC_SAVED#$MAIN/}"
  return 0
}

is_merged() {
  local br="$1"
  if g rev-parse -q --verify "refs/heads/$br" >/dev/null && g merge-base --is-ancestor "$br" origin/main; then
    return 0
  fi
  [[ -f "$PR_PY" ]] && python3 "$PR_PY" merged "$br" >/dev/null 2>&1
}

cmd_done() {
  local name="${1:-}"
  [[ -n "$name" ]] || die "사용법: worktree.sh done <이름>"
  valid_name "$name"
  local path="$WT_DIR/$name"
  [[ -d "$path" ]] || die "작업 폴더 없음: $path"
  local br; br="$(git -C "$path" symbolic-ref --short HEAD)"
  [[ -z "$(git -C "$path" status --porcelain)" ]] || die "$name 폴더에 커밋 안 한 변경이 있음"
  g fetch -q --prune origin
  is_merged "$br" || die "브랜치 $br 이 아직 머지되지 않음 (python3 tools/pr.py view $br)"
  cmd_sync
  # 이 스크립트가 지울 폴더 안에 있으면 원본 폴더의 것으로 넘겨서 지운다(실행 중인 파일을 지우지 않게)
  case "$HERE/" in
    "$path/"*) exec bash "$MAIN/tools/worktree.sh" _cleanup "$name" "$br" ;;
  esac
  cmd_cleanup "$name" "$br"
}

cmd_cleanup() {
  local name="$1" br="$2" path="$WT_DIR/$1"
  cd "$MAIN"
  say "작업 폴더 지우는 중… (유니티 Library 포함이라 시간이 걸림)"
  if [[ -d "$path/unity/Library" ]] && command -v cmd.exe >/dev/null 2>&1; then
    cmd.exe /c rmdir /s /q "$(wslpath -w "$path/unity/Library")" >/dev/null 2>&1 || true
  fi
  g worktree remove --force "$path"
  g branch -q -D "$br"
  if g ls-remote --exit-code --heads origin "$br" >/dev/null 2>&1; then
    # 이 브랜치를 기준으로 쌓인 열린 PR 이 있으면 먼저 기준을 main 으로 옮긴다(안 그러면 GitHub 가 닫을 수 있음)
    [[ -f "$PR_PY" ]] && { python3 "$PR_PY" retarget "$br" main || die "쌓인 PR 기준 바꾸기 실패 — 원격 브랜치 $br 은 남겨 둠"; }
    g push -q origin --delete "$br" && say "원격 브랜치 $br 지움"
  fi
  say "정리 끝: $name"
}

case "${1:-}" in
  new) shift; cmd_new "$@" ;;
  list) cmd_list ;;
  sync) shift; cmd_sync "$@" ;;
  done) shift; cmd_done "$@" ;;
  _cleanup) shift; cmd_cleanup "$@" ;;
  *) sed -n '2,9p' "$0"; exit 2 ;;
esac
