"""보드 웹 판(https://horango-board.pages.dev)과 이 PC의 board.json 을 맞춘다 — 표준 라이브러리만.

  python3 asset_board/remote.py            # 한 번 맞추기 (바뀐 쪽을 따라가고, 양쪽이 다 바뀌었으면 항목별로 합침)
  python3 asset_board/remote.py status

설정은 원본 폴더의 asset_board/remote.json {url, token, pass} (git 밖). 이 파일이 없으면 아무 일도 안 한다.
마지막으로 맞춘 판은 asset_board/remote_state.json (git 밖) — 양쪽이 다 바뀌었을 때 "무엇이 바뀌었나"의 기준.
board.py 는 실행 앞뒤로, server.py 는 켜져 있는 동안 주기적으로 sync() 를 부른다. 인터넷이 없으면 조용히 넘어간다.
"""
import copy
import json
import os
import re
import sys
import urllib.error
import urllib.request

import boardlib as bl

CONF = os.path.join(bl.BOARD_DIR, "remote.json")
STATE = os.path.join(bl.BOARD_DIR, "remote_state.json")
SKIP = ("rev", "updated", "updated_by")  # 저장하는 쪽이 매기는 값 — 내용 비교에서 뺀다
LOCAL_WINS = ("claude_note", "claude_at")  # 양쪽이 같은 칸을 고쳤을 때: Claude 칸은 이 PC, 나머지는 웹(사용자가 쓴 글)이 이긴다


def conf():
    try:
        with open(CONF, encoding="utf-8") as f:
            c = json.load(f)
        return c if c.get("url") and c.get("token") else None
    except (OSError, ValueError):
        return None


def _call(c, method, path, body=None, timeout=6):
    data = json.dumps(body, ensure_ascii=False).encode("utf-8") if body is not None else None
    req = urllib.request.Request(c["url"].rstrip("/") + path, data=data, method=method, headers={
        "Authorization": "Bearer " + c["token"], "Content-Type": "application/json", "User-Agent": "horango-board-sync"})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return r.status, json.loads(r.read().decode("utf-8"))
    except urllib.error.HTTPError as e:
        try:
            return e.code, json.loads(e.read().decode("utf-8"))
        except ValueError:
            return e.code, {}


def content(b):
    b = bl.normalize(copy.deepcopy(b))
    for k in SKIP:
        b.pop(k, None)
    return b


def _keyed(lst):
    return isinstance(lst, list) and all(isinstance(x, dict) and "id" in x for x in lst)


def merge3(base, mine, theirs, key=""):
    """base 에서 mine(이 PC)·theirs(웹)가 각각 바꾼 것을 합친다. 같은 칸을 둘 다 바꿨으면 LOCAL_WINS 만 이 PC, 나머지는 웹."""
    if mine == theirs:
        return copy.deepcopy(mine)
    if mine == base:
        return copy.deepcopy(theirs)
    if theirs == base:
        return copy.deepcopy(mine)
    if isinstance(mine, dict) and isinstance(theirs, dict):
        b = base if isinstance(base, dict) else {}
        out = {}
        for k in list(mine) + [k for k in theirs if k not in mine]:
            in_m, in_t, in_b = k in mine, k in theirs, k in b
            if in_m and in_t:
                out[k] = merge3(b.get(k), mine[k], theirs[k], k)
            elif in_m:  # 웹에 없음: 웹이 지웠나(기준엔 있고 이 PC가 안 고쳤으면 지움), 이 PC가 새로 넣었나
                if not (in_b and mine[k] == b[k]):
                    out[k] = copy.deepcopy(mine[k])
            else:
                if not (in_b and theirs[k] == b[k]):
                    out[k] = copy.deepcopy(theirs[k])
        return out
    if _keyed(mine) and _keyed(theirs):
        b = {x["id"]: x for x in base} if _keyed(base) else {}
        m = {x["id"]: x for x in mine}
        t = {x["id"]: x for x in theirs}
        out, used = [], set()
        for x in mine + [y for y in theirs if y["id"] not in m]:
            i = x["id"]
            if i in m and i in t:
                if i not in b and m[i] != t[i]:  # 양쪽이 같은 번호로 서로 다른 새 항목을 만듦 → 웹 것에 새 번호
                    out.append(copy.deepcopy(m[i]))
                    used.add(i)
                    y = copy.deepcopy(t[i])
                    pre = re.match(r"^[A-Za-z]*", i).group(0)
                    nums = [int(n.group(1)) for n in (re.match(r"^%s(\d+)$" % re.escape(pre), z) for z in list(m) + list(t) + list(used)) if n]
                    y["id"] = "%s%d" % (pre, max(nums or [0]) + 1)
                    used.add(y["id"])
                    out.append(y)
                else:
                    out.append(merge3(b.get(i), m[i], t[i]))
            elif i in m:
                if not (i in b and m[i] == b[i]):
                    out.append(copy.deepcopy(m[i]))
            else:
                if not (i in b and t[i] == b[i]):
                    out.append(copy.deepcopy(t[i]))
        return out
    if key == "seq" or (isinstance(mine, int) and isinstance(theirs, int) and key in ("u", "w", "r")):
        return max(mine, theirs)
    return copy.deepcopy(mine if key in LOCAL_WINS else theirs)


def _load_state():
    try:
        with open(STATE, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


def _save_state(local_rev, remote_rev, board):
    bl.atomic_write_json(STATE, {"local_rev": local_rev, "remote_rev": remote_rev, "base": content(board)})


def sync(writer="sync", board_path=None, tries=3):
    """돌려주는 말: 'off'(설정 없음) · 'same' · 'pushed'(이 PC → 웹) · 'pulled'(웹 → 이 PC) · 'merged' · 'offline'."""
    c = conf()
    if not c:
        return "off"
    path = board_path or bl.DEFAULT_BOARD
    for _ in range(tries):
        try:
            code, res = _call(c, "GET", "/api/board")
        except (OSError, ValueError):
            return "offline"
        if code != 200 or "board" not in res:
            return "offline"
        remote = res["board"]
        rrev = int(remote.get("rev") or 0)
        local = bl.load_board(path)
        lrev = local["rev"]
        st = _load_state()
        lc, rc = content(local), content(remote)
        if st is None or rrev == 0:  # 처음(또는 맞춘 기록을 잃음): 이 PC 것을 올린다 — 웹에 있던 것은 backups/ 에 남긴다
            if rrev and lc != rc:
                os.makedirs(os.path.join(bl.BOARD_DIR, "backups"), exist_ok=True)
                bl.atomic_write_json(os.path.join(bl.BOARD_DIR, "backups", "web_before_push_rev%d.json" % rrev), remote)
            mode, target = "pushed", lc
        elif lc == rc:
            _save_state(lrev, rrev, local)
            return "same"
        else:
            l_changed = lc != st["base"]
            r_changed = rc != st["base"]
            if l_changed and not r_changed:
                mode, target = "pushed", lc
            elif r_changed and not l_changed:
                mode, target = "pulled", rc
            else:
                mode, target = "merged", content(merge3(st["base"], lc, rc))
        try:
            if target != lc:
                local = bl.write_board(path, dict(target), "web" if mode == "pulled" else writer, base_rev=lrev)
                lrev = local["rev"]
            if target != rc:
                code, res = _call(c, "PUT", "/api/board", {"base_rev": rrev, "board": dict(target), "writer": writer})
                if code == 409:
                    continue  # 그 사이 웹에서 또 바뀜 → 다시
                if code != 200:
                    return "offline"
                rrev = int(res.get("rev") or rrev + 1)
        except bl.Conflict:
            continue  # 그 사이 이 PC에서 또 바뀜 → 다시
        except (OSError, ValueError):
            return "offline"
        _save_state(lrev, rrev, target)
        return mode
    return "busy"


def quiet_sync(writer="sync"):
    try:
        return sync(writer)
    except Exception:  # noqa — 동기화 때문에 보드가 멈추면 안 된다
        return "error"


if __name__ == "__main__":
    c = conf()
    if not c:
        sys.exit("remote.json 이 없어요 — 웹 판을 쓰지 않는 폴더입니다")
    if len(sys.argv) > 1 and sys.argv[1] == "status":
        st = _load_state() or {}
        print("주소 %s · 마지막으로 맞춘 판: 이 PC %s / 웹 %s" % (c["url"], st.get("local_rev"), st.get("remote_rev")))
    else:
        print({"same": "이미 같아요", "pushed": "이 PC → 웹 으로 올렸어요", "pulled": "웹 → 이 PC 로 받았어요", "merged": "양쪽 바뀐 것을 합쳤어요",
               "offline": "웹에 닿지 못했어요", "busy": "계속 바뀌는 중이라 다음에 다시", "off": "설정 없음"}.get(sync(), "?"))
