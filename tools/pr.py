#!/usr/bin/env python3
"""GitHub PR 도구 (gh 없이, 표준 라이브러리만). WSL·윈도우 파이썬 어디서나.

    python3 tools/pr.py create --title "제목" --body-file 본문.md [--base main] [--draft]
                        지금 브랜치를 push(-u)하고 PR 을 연다. 이미 열린 PR 이 있으면 그 주소만 알려 준다.
    python3 tools/pr.py edit [번호|브랜치] [--title …] [--body-file …]
    python3 tools/pr.py list [--state open|closed|all] [--limit 20]
    python3 tools/pr.py view [번호|브랜치]          상태·머지 여부·본문 앞부분
    python3 tools/pr.py comments [번호|브랜치]      사용자가 남긴 댓글·리뷰(줄 댓글 포함) 전부
    python3 tools/pr.py comment [번호|브랜치] --body "…" | --body-file …
    python3 tools/pr.py merged <브랜치>             머지된 PR 이 있으면 종료 코드 0 (worktree.sh done 이 씀)
    python3 tools/pr.py retarget <옛 기준> <새 기준>   그 브랜치를 기준으로 쌓인 열린 PR 의 기준을 바꿈
                        (쌓은 PR 의 기준 브랜치를 지우면 GitHub 가 그 PR 을 닫을 수 있어서 — worktree.sh done 이 지우기 전에 부름)
    python3 tools/pr.py template                    PR 본문 양식(.github/pull_request_template.md) 출력

번호·브랜치를 빼면 지금 브랜치의 PR. 토큰은 `git credential fill`(윈도우 Git 로그인 관리자)로 받고 화면에 찍지 않는다.
PR 머지는 사용자가 GitHub 에서 한다 — 이 도구에는 머지 명령이 없다.
"""
import argparse
import json
import os
import re
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEMPLATE = os.path.join(ROOT, ".github", "pull_request_template.md")
API = "https://api.github.com"
# 본문에 꼭 있어야 하는 제목(양식과 같은 순서) — 빠지면 경고
REQUIRED = ["한 줄 요약", "왜 했나", "눈에 보이는 변화", "한 일", "바뀐 것", "확인한 것", "모바일 영향",
            "확인·결정할 것", "남은 일"]

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")


def die(msg, code=1):
    print("[pr] " + msg, file=sys.stderr)
    sys.exit(code)


def git(*args, check=True, inp=None, env=None, where=None):
    r = subprocess.run(["git", "-C", where or ROOT, *args], input=inp, capture_output=True, text=True,
                       encoding="utf-8", errors="replace", env=env, timeout=120)
    if check and r.returncode != 0:
        die("git %s 실패: %s" % (" ".join(args[:2]), (r.stderr or r.stdout).strip()))
    return r.stdout.strip()


def main_root():
    """원본 폴더. 작업 폴더(.claude/worktrees/…)의 .git 은 WSL 경로를 가리키는 파일이라
    윈도우 Git 로그인 관리자(GCM)가 못 읽는다 → 로그인 조회·push 는 원본 폴더에서 한다."""
    return os.path.dirname(git("rev-parse", "--path-format=absolute", "--git-common-dir"))


def repo_slug():
    url = git("remote", "get-url", "origin")
    m = re.search(r"github\.com[:/]+([^/]+)/([^/]+?)(?:\.git)?/?$", url)
    if not m:
        die("origin 이 GitHub 주소가 아님: " + url)
    return m.group(1), m.group(2)


_TOKEN = None


def token():
    global _TOKEN
    if _TOKEN:
        return _TOKEN
    env = dict(os.environ, GIT_TERMINAL_PROMPT="0")
    out = git("credential", "fill", inp="protocol=https\nhost=github.com\n\n", env=env, check=False,
              where=main_root())
    for line in out.splitlines():
        if line.startswith("password="):
            _TOKEN = line[len("password="):]
    if not _TOKEN:
        die("GitHub 로그인 정보를 못 받음 — 윈도우에서 git push 를 한 번 해서 로그인해 둘 것")
    return _TOKEN


def call(method, path, body=None, query=None):
    url = API + path
    if query:
        url += "?" + urllib.parse.urlencode(query)
    data = json.dumps(body, ensure_ascii=False).encode("utf-8") if body is not None else None
    req = urllib.request.Request(url, data=data, method=method, headers={
        "Authorization": "Bearer " + token(),
        "Accept": "application/vnd.github+json",
        "X-GitHub-Api-Version": "2022-11-28",
        "User-Agent": "horango-pr-tool",
        "Content-Type": "application/json; charset=utf-8",
    })
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            raw = r.read().decode("utf-8")
            return json.loads(raw) if raw else None
    except urllib.error.HTTPError as e:
        detail = e.read().decode("utf-8", "replace")
        try:
            j = json.loads(detail)
            detail = j.get("message", "") + " " + json.dumps(j.get("errors", ""), ensure_ascii=False)
        except ValueError:
            pass
        die("GitHub %s %s → %d %s" % (method, path, e.code, detail.strip()[:400]))
    except urllib.error.URLError as e:
        die("GitHub 접속 실패: %s" % e.reason)


def current_branch():
    b = git("symbolic-ref", "--short", "HEAD")
    if b == "main":
        die("지금 main 에 있음 — PR 은 작업 브랜치(tools/worktree.sh new)에서")
    return b


def find_pr(ref, state="all"):
    """번호·브랜치·빈칸(지금 브랜치) → PR dict"""
    owner, repo = repo_slug()
    if ref and str(ref).lstrip("#").isdigit():
        return call("GET", "/repos/%s/%s/pulls/%s" % (owner, repo, str(ref).lstrip("#")))
    br = ref or current_branch()
    rows = call("GET", "/repos/%s/%s/pulls" % (owner, repo),
                query={"head": "%s:%s" % (owner, br), "state": state, "per_page": 10})
    if not rows:
        return None
    # 열린 것 우선, 없으면 가장 최근
    rows.sort(key=lambda p: (p["state"] != "open", -p["number"]))
    return rows[0]


def read_body(a):
    if getattr(a, "body_file", None):
        with open(a.body_file, encoding="utf-8") as f:
            return f.read()
    return getattr(a, "body", None)


def check_body(body):
    missing = [h for h in REQUIRED if h not in body]
    if missing:
        print("[pr] 경고: 본문에 빠진 칸 — " + ", ".join(missing) + " (양식: python3 tools/pr.py template)",
              file=sys.stderr)


def state_label(p):
    if p.get("merged_at"):
        return "머지됨"
    if p["state"] == "closed":
        return "닫힘"
    return "초안" if p.get("draft") else "열림"


def cmd_create(a):
    br = current_branch()
    body = read_body(a)
    if not body:
        die("--body-file 또는 --body 가 필요함")
    check_body(body)
    if git("status", "--porcelain", "--untracked-files=no"):
        print("[pr] 경고: 커밋 안 한 변경이 있음 — PR 에는 커밋된 것만 올라감", file=sys.stderr)
    r = subprocess.run(["git", "-C", main_root(), "push", "-u", "origin", br], capture_output=True, text=True,
                       encoding="utf-8", errors="replace", timeout=300)
    if r.returncode != 0:
        die("push 실패: " + (r.stderr or r.stdout).strip())
    old = find_pr(br, state="open")
    if old:
        print("[pr] 이미 열린 PR #%d — push 만 함 (본문 고치기: pr.py edit --body-file …)" % old["number"])
        print(old["html_url"])
        return
    owner, repo = repo_slug()
    p = call("POST", "/repos/%s/%s/pulls" % (owner, repo),
             {"title": a.title, "head": br, "base": a.base, "body": body, "draft": bool(a.draft)})
    print("[pr] PR #%d 만듦 (%s → %s)" % (p["number"], br, a.base))
    print(p["html_url"])


def cmd_edit(a):
    p = find_pr(a.ref, state="open") or die("열린 PR 이 없음")
    patch = {}
    if a.title:
        patch["title"] = a.title
    body = read_body(a)
    if body:
        check_body(body)
        patch["body"] = body
    if not patch:
        die("--title 이나 --body-file 을 줄 것")
    owner, repo = repo_slug()
    p = call("PATCH", "/repos/%s/%s/pulls/%d" % (owner, repo, p["number"]), patch)
    print("[pr] PR #%d 고침" % p["number"])
    print(p["html_url"])


def cmd_list(a):
    owner, repo = repo_slug()
    rows = call("GET", "/repos/%s/%s/pulls" % (owner, repo),
                query={"state": a.state, "per_page": a.limit, "sort": "created", "direction": "desc"})
    if not rows:
        print("(PR 없음)")
    for p in rows:
        print("#%d [%s] %s → %s  %s  %s" % (p["number"], state_label(p), p["head"]["ref"], p["base"]["ref"],
                                           p["title"], p["html_url"]))


def cmd_view(a):
    p = find_pr(a.ref) or die("PR 이 없음")
    owner, repo = repo_slug()
    p = call("GET", "/repos/%s/%s/pulls/%d" % (owner, repo, p["number"]))  # mergeable 등 자세한 칸
    print("#%d [%s] %s" % (p["number"], state_label(p), p["title"]))
    print("%s → %s · 커밋 %s · 파일 %s · +%s −%s · 댓글 %s+%s" % (
        p["head"]["ref"], p["base"]["ref"], p.get("commits"), p.get("changed_files"), p.get("additions"),
        p.get("deletions"), p.get("comments"), p.get("review_comments")))
    if p["state"] == "open":
        print("머지 가능: %s" % {True: "예", False: "아니오(충돌)", None: "계산 중"}[p.get("mergeable")])
    print(p["html_url"])
    body = (p.get("body") or "").strip().splitlines()
    if body:
        print("---")
        print("\n".join(body[:a.lines]) + ("\n…" if len(body) > a.lines else ""))


def cmd_comments(a):
    p = find_pr(a.ref) or die("PR 이 없음")
    owner, repo = repo_slug()
    n = p["number"]
    items = []
    for c in call("GET", "/repos/%s/%s/issues/%d/comments" % (owner, repo, n), query={"per_page": 100}) or []:
        items.append((c["created_at"], c["user"]["login"], "댓글", c["body"] or ""))
    for r in call("GET", "/repos/%s/%s/pulls/%d/reviews" % (owner, repo, n), query={"per_page": 100}) or []:
        if (r.get("body") or "").strip() or r["state"] in ("APPROVED", "CHANGES_REQUESTED"):
            kind = {"APPROVED": "리뷰(승인)", "CHANGES_REQUESTED": "리뷰(수정 요청)"}.get(r["state"], "리뷰")
            items.append((r.get("submitted_at") or "", r["user"]["login"], kind, r.get("body") or ""))
    for c in call("GET", "/repos/%s/%s/pulls/%d/comments" % (owner, repo, n), query={"per_page": 100}) or []:
        where = "%s:%s" % (c.get("path"), c.get("line") or c.get("original_line") or "")
        items.append((c["created_at"], c["user"]["login"], "줄 댓글 " + where, c["body"] or ""))
    if not items:
        print("(댓글 없음) #%d %s" % (n, p["html_url"]))
        return
    for at, who, kind, body in sorted(items):
        print("== %s %s [%s]" % (at.replace("T", " ").rstrip("Z"), who, kind))
        print(body.strip() or "(내용 없음)")


def cmd_comment(a):
    p = find_pr(a.ref) or die("PR 이 없음")
    body = read_body(a) or die("--body 또는 --body-file 이 필요함")
    owner, repo = repo_slug()
    c = call("POST", "/repos/%s/%s/issues/%d/comments" % (owner, repo, p["number"]), {"body": body})
    print("[pr] 댓글 남김: " + c["html_url"])


def cmd_merged(a):
    p = find_pr(a.branch, state="closed")
    if p and p.get("merged_at"):
        print("#%d 머지됨 %s" % (p["number"], p["merged_at"]))
        return
    sys.exit(1)


def cmd_retarget(a):
    owner, repo = repo_slug()
    rows = call("GET", "/repos/%s/%s/pulls" % (owner, repo), query={"base": a.old, "state": "open", "per_page": 50}) or []
    for p in rows:
        call("PATCH", "/repos/%s/%s/pulls/%d" % (owner, repo, p["number"]), {"base": a.new})
        print("[pr] #%d 기준 %s → %s" % (p["number"], a.old, a.new))


def cmd_template(_a):
    with open(TEMPLATE, encoding="utf-8") as f:
        sys.stdout.write(f.read())


def main():
    ap = argparse.ArgumentParser(description="Horango GitHub PR 도구")
    sub = ap.add_subparsers(dest="cmd", required=True)
    c = sub.add_parser("create")
    c.add_argument("--title", required=True)
    c.add_argument("--body-file")
    c.add_argument("--body")
    c.add_argument("--base", default="main")
    c.add_argument("--draft", action="store_true")
    e = sub.add_parser("edit")
    e.add_argument("ref", nargs="?")
    e.add_argument("--title")
    e.add_argument("--body-file")
    e.add_argument("--body")
    ls = sub.add_parser("list")
    ls.add_argument("--state", default="open", choices=["open", "closed", "all"])
    ls.add_argument("--limit", type=int, default=20)
    v = sub.add_parser("view")
    v.add_argument("ref", nargs="?")
    v.add_argument("--lines", type=int, default=15)
    cs = sub.add_parser("comments")
    cs.add_argument("ref", nargs="?")
    cm = sub.add_parser("comment")
    cm.add_argument("ref", nargs="?")
    cm.add_argument("--body")
    cm.add_argument("--body-file")
    m = sub.add_parser("merged")
    m.add_argument("branch")
    rt = sub.add_parser("retarget")
    rt.add_argument("old")
    rt.add_argument("new")
    sub.add_parser("template")
    a = ap.parse_args()
    globals()["cmd_" + a.cmd](a)


if __name__ == "__main__":
    main()
