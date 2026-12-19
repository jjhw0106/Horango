"""보드 웹 판을 묶어서 올린다 — https://horango-board.pages.dev (Cloudflare Pages 무료 요금제).

  python3 asset_board/webpub.py build      # web/dist 만들기만
  python3 asset_board/webpub.py deploy     # 만들고 올리기 (wrangler 로그인 필요) → 끝에 보드 내용도 한 번 맞춤

웹 판에 올라가는 것: 보드 화면(index.html·viewer.js·vendor), 모델 목록·수치·썸네일·원화 정면 그림·3D 모델 파일의 "지금 사본".
모델·원화가 바뀌면 다시 deploy 해야 웹에 보인다. 메모·Todo·패치노트는 사본이 아니라 remote.py 가 수시로 맞춘다.
이 PC의 server.py 를 임시 포트로 띄워 같은 주소를 긁어 오므로 화면이 받는 내용이 이 PC와 같다. 표준 라이브러리만(PIL 이 있으면 원화를 줄여 넣음).
"""
import json
import os
import shutil
import subprocess
import sys
import time
import urllib.parse
import urllib.request

import boardlib as bl
import modelview as mv
import remote

HERE = bl.HERE
WEB = os.path.join(HERE, "web")
DIST = os.path.join(WEB, "dist")
PORT = 38431
WRANGLER = "/mnt/c/workspace/00. tools/wrangler_cli/node_modules/.bin/wrangler"
NODE_BIN = os.path.expanduser("~/.nvm/versions/node/v24.19.0/bin")
ART_MAX = 1024  # 웹에 넣는 원화 긴 변(픽셀) — 원본은 저장소에 있다


def get(path):
    with urllib.request.urlopen("http://127.0.0.1:%d%s" % (PORT, path), timeout=30) as r:
        return json.loads(r.read().decode("utf-8"))


def put(rel, obj):
    full = os.path.join(DIST, *rel.split("/"))
    os.makedirs(os.path.dirname(full), exist_ok=True)
    with open(full, "w", encoding="utf-8") as f:
        json.dump(obj, f, ensure_ascii=False, separators=(",", ":"))


def copy_image(src, dst):
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    try:
        from PIL import Image
        im = Image.open(src)
        if max(im.size) > ART_MAX:
            im.thumbnail((ART_MAX, ART_MAX))
            im.save(dst, optimize=True)
            return
    except Exception:  # noqa — PIL 이 없거나 못 읽는 그림이면 그대로
        pass
    shutil.copyfile(src, dst)


def build():
    project = os.path.dirname(HERE)
    shutil.rmtree(DIST, ignore_errors=True)
    os.makedirs(DIST)
    srv = subprocess.Popen([sys.executable, os.path.join(HERE, "server.py"), "--port", str(PORT)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        for _ in range(40):
            try:
                get("/api/ping")
                break
            except OSError:
                time.sleep(0.25)
        st = get("/api/state")
        put("_data/state.json", {k: st[k] for k in ("catalog_mtime", "thumbs_sig", "concept_sig", "data_sig") if k in st})
        put("_data/catalog.json", get("/api/catalog"))
        thumbs = get("/api/thumbs")
        put("_data/thumbs.json", thumbs)
        concepts = get("/api/concepts")
        concepts["root"] = ""
        put("_data/concepts.json", concepts)
        put("_data/gamedata.json", get("/api/gamedata"))
        srcs = [s for s in get("/api/mv/sources").get("sources", []) if s.get("key") == "self"]
        for s in srcs:
            s["root"] = ""
            s["label"] = "웹에 올린 사본 (%s)" % bl.today()
        put("_data/mv_sources.json", {"ok": True, "sources": srcs})
        put("_data/mv_info.json", get("/api/mv/info?src=self"))
        put("_data/mv_sig.json", get("/api/mv/info?sig=1&src=self"))
        board = get("/api/board")["board"]
    finally:
        srv.terminate()
    for name in ("index.html", "viewer.js"):
        shutil.copyfile(os.path.join(HERE, name), os.path.join(DIST, name))
    shutil.copytree(os.path.join(HERE, "vendor"), os.path.join(DIST, "vendor"))
    shutil.copyfile(os.path.join(WEB, "_routes.json"), os.path.join(DIST, "_routes.json"))
    with open(os.path.join(DIST, "404.html"), "w", encoding="utf-8") as fh:  # 없는 그림·파일 주소에 보드 화면이 대신 나가지 않게
        fh.write("<!doctype html><meta charset=utf-8><title>없음</title>없는 주소예요.")
    n = 0
    tdir = os.path.join(bl.BOARD_DIR, "thumbs") if os.path.isdir(os.path.join(bl.BOARD_DIR, "thumbs")) else os.path.join(HERE, "thumbs")
    for tid in thumbs.get("thumbs", {}):
        src = os.path.join(tdir, tid + ".png")
        if os.path.isfile(src):
            os.makedirs(os.path.join(DIST, "thumbs"), exist_ok=True)
            shutil.copyfile(src, os.path.join(DIST, "thumbs", tid + ".png"))
            n += 1
    croot = bl.concept_root(board, bl.DEFAULT_BOARD)
    a = 0
    for c in concepts.get("concepts", {}).values():
        if c.get("front") and os.path.isfile(os.path.join(croot, c["front"])):
            copy_image(os.path.join(croot, c["front"]), os.path.join(DIST, "art", *c["front"].split("/")))
            a += 1
    f = 0
    for d in list(board.get("assets", {}).values()) + list(board.get("custom", [])):
        p = (d.get("art") or "").replace("\\", "/").lstrip("/")
        if not p or ".." in p or not p.lower().endswith(bl.IMAGE_EXT):
            continue
        src = bl.find_art(p, project, croot)
        dst = os.path.join(DIST, "_file", *p.split("/"))
        if os.path.isfile(src) and not os.path.exists(dst):
            copy_image(src, dst)
            f += 1
    m = 0
    mroot = os.path.join(project, mv.ROOTS["models"])
    for base, _, files in os.walk(mroot):
        for name in files:
            if name.lower().endswith(mv.SERVE_EXT):
                src = os.path.join(base, name)
                dst = os.path.join(DIST, "mv", "file", "self", "models", os.path.relpath(src, mroot))
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                shutil.copyfile(src, dst)
                m += 1
    size = sum(os.path.getsize(os.path.join(b, x)) for b, _, fs in os.walk(DIST) for x in fs)
    print("dist: 썸네일 %d · 원화 %d · 메모에 붙인 그림 %d · 모델 파일 %d · 합계 %.0f MB" % (n, a, f, m, size / 1e6))


def deploy():
    build()
    env = dict(os.environ, PATH=NODE_BIN + os.pathsep + os.environ.get("PATH", ""))
    r = subprocess.run([WRANGLER, "pages", "deploy", "dist", "--project-name", "horango-board", "--branch", "main", "--commit-dirty=true"], cwd=WEB, env=env)
    if r.returncode:
        sys.exit("올리기 실패")
    print("보드 내용 맞추기:", remote.sync("webpub"))


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else ""
    if cmd == "build":
        build()
    elif cmd == "deploy":
        deploy()
    else:
        sys.exit(__doc__)
