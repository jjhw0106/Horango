"""Horango Dev Board — 작은 로컬 서버 (윈도우 파이썬 3.12, 표준 라이브러리만).

    pythonw server.py --open            # 서버를 띄우고 브라우저로 연다(이미 떠 있으면 브라우저만)
    python  server.py --port 38418 --board X --catalog Y --thumbs Z   # 시험용

127.0.0.1 에만 열고, 15분 동안 아무 요청이 없으면 스스로 꺼진다(페이지가 열려 있으면 3초마다 확인하므로 안 꺼짐).
"""
import argparse
import json
import mimetypes
import os
import socket
import sys
import threading
import time
import traceback
import urllib.error
import urllib.parse
import urllib.request
import webbrowser
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boardlib as bl  # noqa: E402
import gamedata as gd  # noqa: E402
import modelview as mv  # noqa: E402

IDLE_SEC = int(os.environ.get("ASSET_BOARD_IDLE_SEC") or 15 * 60)  # 시험할 때만 줄여 씀


class Ctx:
    board = bl.DEFAULT_BOARD
    catalog_override = None
    thumbs = os.path.join(bl.HERE, "thumbs")
    concept_override = None
    project_root = os.path.dirname(bl.HERE)
    last_hit = time.time()
    log_path = os.path.join(bl.HERE, "server.log")
    gamedata = None    # 원본 수치 game_data.json (기본: 이 폴더 옆 unity/…)
    overrides = None   # 보드에서 고친 수치 data_overrides.json (기본: 게임 저장 폴더)
    data_lock = threading.Lock()


def main_root():
    """원본(main) 폴더 — 작업 브랜치 폴더에서 돌아도 원본 asset_board 의 위."""
    return os.path.dirname(bl.BOARD_DIR)


STATIC_JS = {"/viewer.js": "viewer.js"}  # 화면이 따로 불러 쓰는 파일 (3D 모델 탭)


def gamedata_file():
    return Ctx.gamedata or gd.game_data_path(Ctx.project_root)


def overrides_file():
    if not Ctx.overrides:
        Ctx.overrides = gd.overrides_path()
    return Ctx.overrides


def data_payload():
    base = gd.load_json(gamedata_file())
    if base is None:
        return {"ok": False, "error": "게임 수치 파일을 못 읽었어요: " + gamedata_file()}
    ov = gd.load_overrides(overrides_file())
    merged, missing = gd.merge(base, ov)
    return {"ok": True, "base": base, "overrides": ov, "errors": gd.validate(merged), "missing": missing,
            "cells": gd.count_overrides(ov), "path": gamedata_file(), "overrides_path": overrides_file(),
            "sig": data_sig()}


def data_sig():
    return "%d:%d" % (mtime(gamedata_file()), mtime(overrides_file() or ""))


def log(msg):
    try:
        with open(Ctx.log_path, "a", encoding="utf-8") as f:
            f.write("%s %s\n" % (time.strftime("%Y-%m-%d %H:%M:%S"), msg))
    except OSError:
        pass


def message_box(text):
    """콘솔 없이(pythonw) 돌 때 사용자에게 알리는 창."""
    try:
        import ctypes
        ctypes.windll.user32.MessageBoxW(0, text, "Horango Dev Board", 0x30)
    except Exception:  # noqa
        print(text)


def catalog_file():
    return bl.catalog_path(bl.load_board(Ctx.board), Ctx.board, Ctx.catalog_override)


def concept_dir():
    return bl.concept_root(bl.load_board(Ctx.board), Ctx.board, Ctx.concept_override)


def inside(path, root):
    root = os.path.normcase(os.path.abspath(root))
    return os.path.normcase(os.path.abspath(path)).startswith(root + os.sep)


def mtime(p):
    try:
        return int(os.path.getmtime(p) * 1000)
    except OSError:
        return 0


def thumbs_index():
    out = {}
    try:
        for e in os.scandir(Ctx.thumbs):
            if e.is_file() and e.name.lower().endswith(".png"):
                out[e.name[:-4]] = int(e.stat().st_mtime)
    except OSError:
        pass
    return out


class Handler(BaseHTTPRequestHandler):
    server_version = "AssetBoard/1"

    def log_message(self, fmt, *args):  # 요청마다 기록하지 않는다
        pass

    # ---- 응답 도우미 ----
    def send_json(self, obj, code=200):
        body = json.dumps(obj, ensure_ascii=False).encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def send_file(self, path, ctype=None, cache="no-store"):
        try:
            with open(path, "rb") as f:
                data = f.read()
        except OSError:
            return self.send_json({"ok": False, "error": "없어요"}, 404)
        self.send_response(200)
        self.send_header("Content-Type", ctype or mimetypes.guess_type(path)[0] or "application/octet-stream")
        self.send_header("Cache-Control", cache)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def send_cached_file(self, path):
        """모델 파일용: 브라우저가 가진 것과 같으면 내용 없이 304 (큰 텍스처를 볼 때마다 다시 받지 않게).
        매번 물어보게(no-cache) 하므로 파일이 바뀌면 바로 새것이 나간다."""
        try:
            st = os.stat(path)
        except OSError:
            return self.send_json({"ok": False, "error": "없어요"}, 404)
        tag = '"%d-%d"' % (int(st.st_mtime * 1000), st.st_size)
        if self.headers.get("If-None-Match") == tag:
            self.send_response(304)
            self.send_header("ETag", tag)
            self.send_header("Cache-Control", "no-cache")
            self.end_headers()
            return
        try:
            with open(path, "rb") as f:
                data = f.read()
        except OSError:
            return self.send_json({"ok": False, "error": "없어요"}, 404)
        self.send_response(200)
        self.send_header("Content-Type", mimetypes.guess_type(path)[0] or "application/octet-stream")
        self.send_header("ETag", tag)
        self.send_header("Cache-Control", "no-cache")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def _local_only(self):
        host = (self.headers.get("Host") or "").split(":")[0]
        if host not in ("127.0.0.1", "localhost"):  # 다른 사이트가 이 주소를 빌려 쓰는 것 막기
            self.send_json({"ok": False, "error": "host"}, 403)
            return False
        return True

    # ---- GET ----
    def do_GET(self):
        Ctx.last_hit = time.time()
        if not self._local_only():
            return
        u = urllib.parse.urlparse(self.path)
        p = u.path
        q = urllib.parse.parse_qs(u.query)
        try:
            if p in ("/", "/index.html"):
                return self.send_file(os.path.join(bl.HERE, "index.html"), "text/html; charset=utf-8")
            if p == "/api/ping":
                return self.send_json({"app": bl.APP_ID, "ok": True, "pid": os.getpid(), "supports_releases": True, "supports_data": True,
                                       "supports_models": True})
            if p in STATIC_JS:
                return self.send_file(os.path.join(bl.HERE, STATIC_JS[p]), "text/javascript; charset=utf-8")
            if p.startswith("/vendor/"):  # 같이 넣어 둔 three.js (인터넷 없이 동작)
                root = os.path.join(bl.HERE, "vendor")
                full = os.path.normpath(os.path.join(root, urllib.parse.unquote(p[len("/vendor/"):])))
                if not inside(full, root) or not full.lower().endswith(".js"):
                    return self.send_json({"ok": False}, 404)
                return self.send_file(full, "text/javascript; charset=utf-8", "max-age=3600")
            if p == "/api/mv/sources":
                return self.send_json({"ok": True, "sources": mv.sources(Ctx.project_root, main_root())})
            if p == "/api/mv/info":
                root = mv.source_root((q.get("src") or ["self"])[0], Ctx.project_root, main_root())
                if not root:
                    return self.send_json({"ok": False, "error": "그런 폴더가 없어요"}, 404)
                if (q.get("sig") or [""])[0] == "1":  # 바뀌었는지만
                    return self.send_json({"ok": True, "sig": mv.signature(root)})
                return self.send_json(mv.info(root))
            if p.startswith("/mv/file/"):  # 모델 파일(읽기만): /mv/file/<폴더>/<models|ai3d>/<경로>
                src, _, rel = urllib.parse.unquote(p[len("/mv/file/"):]).partition("/")
                root = mv.source_root(src, Ctx.project_root, main_root())
                full = mv.resolve_file(root, rel) if root else None
                if not full:
                    return self.send_json({"ok": False, "error": "없어요"}, 404)
                return self.send_cached_file(full)
            if p == "/api/state":
                b = bl.load_board(Ctx.board)
                cat = bl.catalog_path(b, Ctx.board, Ctx.catalog_override)
                th = thumbs_index()
                ci = bl.concept_index(bl.concept_root(b, Ctx.board, Ctx.concept_override))
                return self.send_json({"ok": True, "rev": b["rev"], "updated_by": b["updated_by"],
                                       "catalog_mtime": mtime(cat),
                                       "thumbs_sig": "%d:%d" % (len(th), max(th.values()) if th else 0),
                                       "concept_sig": "%d:%d" % (len(ci), max([x["v"] for x in ci.values()] or [0])),
                                       "data_sig": data_sig()})
            if p == "/api/board":
                return self.send_json({"ok": True, "board": bl.load_board(Ctx.board)})
            if p == "/api/catalog":
                cat = catalog_file()
                c, err = bl.load_catalog(cat)
                return self.send_json({"ok": c is not None, "error": err, "path": cat,
                                       "mtime": mtime(cat), "catalog": c})
            if p == "/api/gamedata":
                return self.send_json(data_payload())
            if p == "/api/thumbs":
                return self.send_json({"ok": True, "thumbs": thumbs_index()})
            if p == "/api/concepts":
                root = concept_dir()
                return self.send_json({"ok": True, "root": root, "concepts": bl.concept_index(root)})
            if p.startswith("/art/"):  # 원화 폴더(읽기만): 그림 파일만
                root = concept_dir()
                full = os.path.normpath(os.path.join(root, urllib.parse.unquote(p[len("/art/"):])))
                if not inside(full, root) or not full.lower().endswith(bl.IMAGE_EXT):
                    return self.send_json({"ok": False}, 404)
                return self.send_file(full, cache="max-age=60")
            if p.startswith("/thumbs/"):
                name = os.path.basename(urllib.parse.unquote(p[len("/thumbs/"):]))
                if not name.lower().endswith(".png"):
                    return self.send_json({"ok": False}, 404)
                return self.send_file(os.path.join(Ctx.thumbs, name), "image/png", "max-age=60")
            if p == "/api/file":  # 원화 미리보기: Horango 폴더나 원화 폴더 안의 그림만
                croot = concept_dir()
                full = bl.find_art((q.get("p") or [""])[0], Ctx.project_root, croot)
                if (not full or not (inside(full, Ctx.project_root) or inside(full, croot))
                        or not full.lower().endswith(bl.IMAGE_EXT)):
                    return self.send_json({"ok": False, "error": "Horango 폴더나 원화 폴더 안의 그림 파일만 볼 수 있어요"}, 403)
                return self.send_file(full)
            return self.send_json({"ok": False, "error": "없는 주소"}, 404)
        except Exception as e:  # noqa
            log("GET %s 오류: %s" % (p, traceback.format_exc()))
            return self.send_json({"ok": False, "error": str(e)}, 500)

    # ---- PUT /api/board  {base_rev, board} ----
    def do_PUT(self):
        Ctx.last_hit = time.time()
        if not self._local_only():
            return
        path = urllib.parse.urlparse(self.path).path
        if path == "/api/gamedata":
            return self.put_gamedata()
        if path != "/api/board":
            return self.send_json({"ok": False, "error": "없는 주소"}, 404)
        try:
            n = int(self.headers.get("Content-Length") or 0)
            if n <= 0 or n > 8 * 1024 * 1024:
                return self.send_json({"ok": False, "error": "크기"}, 400)
            req = json.loads(self.rfile.read(n).decode("utf-8"))
            if not isinstance(req, dict) or not isinstance(req.get("board"), dict) or "base_rev" not in req:
                return self.send_json({"ok": False, "error": "base_rev 와 board 가 필요해요"}, 400)
            saved = bl.write_board(Ctx.board, req["board"], "page", base_rev=int(req["base_rev"]))
            return self.send_json({"ok": True, "rev": saved["rev"], "board": saved})
        except bl.Conflict as c:
            return self.send_json({"ok": False, "error": "conflict", "rev": c.current["rev"], "board": c.current}, 409)
        except Exception as e:  # noqa
            log("PUT 오류: %s" % traceback.format_exc())
            return self.send_json({"ok": False, "error": str(e)}, 500)

    # ---- PUT /api/gamedata  {sig, overrides} → 검사 통과하면 data_overrides.json 에 저장 ----
    def put_gamedata(self):
        try:
            n = int(self.headers.get("Content-Length") or 0)
            if n <= 0 or n > 4 * 1024 * 1024:
                return self.send_json({"ok": False, "error": "크기"}, 400)
            req = json.loads(self.rfile.read(n).decode("utf-8"))
            if not isinstance(req, dict) or not isinstance(req.get("overrides"), dict):
                return self.send_json({"ok": False, "error": "overrides 가 필요해요"}, 400)
            with Ctx.data_lock:
                if req.get("sig") and req["sig"] != data_sig():  # 그새 Claude(board.py)나 다른 창이 고침
                    out = data_payload()
                    out.update(ok=False, error="conflict")
                    return self.send_json(out, 409)
                base = gd.load_json(gamedata_file())
                old = gd.load_overrides(overrides_file())
                new, errs, changes = gd.update(base, old, req["overrides"], "보드")
                if errs:
                    return self.send_json({"ok": False, "error": "check", "errors": errs}, 400)
                gd.save_overrides(new, overrides_file())
            out = data_payload()
            out["changes"] = changes
            return self.send_json(out)
        except Exception as e:  # noqa
            log("PUT gamedata 오류: %s" % traceback.format_exc())
            return self.send_json({"ok": False, "error": str(e)}, 500)

    def do_POST(self):
        return self.do_PUT()


class Server(ThreadingHTTPServer):
    allow_reuse_address = False  # 윈도우에서 True 면 같은 포트를 두 번 잡을 수 있음
    daemon_threads = True

    def server_bind(self):
        if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):
            self.socket.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        super().server_bind()


def ping(port):
    """'ours' / 'foreign' / 'free'"""
    try:
        with urllib.request.urlopen("http://127.0.0.1:%d/api/ping" % port, timeout=1.5) as r:
            data = json.loads(r.read().decode("utf-8"))
            return "ours" if data.get("app") == bl.APP_ID else "foreign"
    except urllib.error.HTTPError:
        return "foreign"
    except (urllib.error.URLError, OSError, ValueError):
        pass
    s = socket.socket()
    s.settimeout(0.5)
    try:
        return "foreign" if s.connect_ex(("127.0.0.1", port)) == 0 else "free"
    finally:
        s.close()


def idle_watch(httpd):
    while True:
        time.sleep(min(20, max(1, IDLE_SEC / 3)))
        if time.time() - Ctx.last_hit > IDLE_SEC:
            log("%d초 동안 요청이 없어 종료" % IDLE_SEC)
            httpd.shutdown()
            return


def main():
    ap = argparse.ArgumentParser(description="Horango Dev Board 서버")
    ap.add_argument("--port", type=int, default=bl.PORT)
    ap.add_argument("--board", default=bl.DEFAULT_BOARD)
    ap.add_argument("--catalog", default=None, help="모델 목록 파일(기본: board.json 의 catalog)")
    ap.add_argument("--thumbs", default=None)
    ap.add_argument("--concepts", default=None, help="원화 폴더(기본: board.json 의 concept_dir)")
    ap.add_argument("--gamedata", default=None, help="원본 수치 game_data.json (기본: 이 폴더 옆 unity/…)")
    ap.add_argument("--overrides", default=None, help="보드 수치 덮어쓰기 파일 (기본: 게임 저장 폴더 data_overrides.json)")
    ap.add_argument("--open", action="store_true", help="브라우저로 열기")
    a = ap.parse_args()

    Ctx.board = bl.resolve(os.getcwd(), a.board)
    Ctx.catalog_override = bl.resolve(os.getcwd(), a.catalog) if a.catalog else None
    if a.thumbs:
        Ctx.thumbs = bl.resolve(os.getcwd(), a.thumbs)
    if a.concepts:
        Ctx.concept_override = bl.resolve(os.getcwd(), a.concepts)
    if a.gamedata:
        Ctx.gamedata = bl.resolve(os.getcwd(), a.gamedata)
    if a.overrides:
        Ctx.overrides = bl.resolve(os.getcwd(), a.overrides)
    Ctx.log_path = os.path.join(os.path.dirname(Ctx.board), "server.log")
    url = "http://127.0.0.1:%d/" % a.port

    state = ping(a.port)
    if state == "ours":
        log("이미 떠 있음 → 브라우저만 엶")
        if a.open:
            webbrowser.open(url)
        return 0
    if state == "foreign":
        msg = ("포트 %d 을(를) 다른 프로그램이 쓰고 있어서 에셋 보드를 열 수 없어요.\n"
               "그 프로그램을 끄거나, server.py 의 --port 로 다른 번호를 주세요." % a.port)
        log(msg)
        message_box(msg)
        return 2
    try:
        httpd = Server(("127.0.0.1", a.port), Handler)
    except OSError as e:
        msg = "포트 %d 을(를) 열지 못했어요: %s" % (a.port, e)
        log(msg)
        message_box(msg)
        return 2
    if not os.path.exists(Ctx.board):
        bl.atomic_write_json(Ctx.board, bl.empty_board())
    log("시작 %s (board=%s)" % (url, Ctx.board))
    threading.Thread(target=idle_watch, args=(httpd,), daemon=True).start()
    if os.path.abspath(Ctx.board) == os.path.abspath(bl.DEFAULT_BOARD):  # 웹 판과 맞추기(remote.json 이 있을 때만): 켜져 있는 동안 20초마다
        def web_sync():
            import remote
            while True:
                r = remote.quiet_sync("page")
                if r in ("pushed", "pulled", "merged"):
                    log("웹 판과 맞춤: " + r)
                if r == "off":
                    return
                time.sleep(20)
        threading.Thread(target=web_sync, daemon=True).start()
    if a.open:
        threading.Timer(0.3, lambda: webbrowser.open(url)).start()
    try:
        httpd.serve_forever(poll_interval=0.5)
    finally:
        httpd.server_close()
    return 0


if __name__ == "__main__":
    if sys.stdout is None:  # pythonw 는 stdout 이 없다
        sys.stdout = sys.stderr = open(os.devnull, "w")
    sys.exit(main())
