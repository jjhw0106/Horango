"""에셋 보드 공통 함수 — server.py(윈도우 파이썬)와 board.py(WSL 파이썬)가 같이 쓴다. 표준 라이브러리만.

board.json 을 읽고 쓰는 규칙은 여기 한 곳에만 둔다:
  - 쓰기는 잠금 파일(board.json.lock) 안에서: 읽기 → 고치기 → rev+1 → 임시 파일에 쓰고 바꿔치기
  - 쓰기 전 이전 판을 backups/ 에 남긴다(2분에 한 번 + 쓴 쪽이 바뀔 때, 최근 20개)
"""
import json
import os
import re
import shutil
import time
from datetime import datetime, timezone

HERE = os.path.dirname(os.path.abspath(__file__))


def main_board_dir(here=HERE):
    """보드 폴더. 작업 브랜치 폴더(<Horango>/.claude/worktrees/<이름>/asset_board)에서 돌아도
    board.json 은 브랜치마다 갈라지면 안 되므로 원본 <Horango>/asset_board 를 쓴다(board.json 은 git 밖)."""
    m = re.match(r"^(.*?)[\\/]\.claude[\\/]worktrees[\\/][^\\/]+[\\/](asset_board)$", here)
    if m and os.path.isdir(os.path.join(m.group(1), m.group(2))):
        return os.path.join(m.group(1), m.group(2))
    return here


BOARD_DIR = main_board_dir()
DEFAULT_BOARD = os.path.join(BOARD_DIR, "board.json")
DEFAULT_CATALOG_REL = "../unity/Assets/Game/Resources/Data/model_catalog.json"
DEFAULT_CONCEPT_REL = "../conceptArt"  # 원화 폴더: <분류>/<이름>/<이름>_front.png (+_side/_back/_top)
PORT = 38417
APP_ID = "horango-asset-board"

STATUS = {"keep": "그대로 둠", "plan": "바꿀 예정", "doing": "진행 중", "done": "끝"}
STEPS = {"art": "원화", "model": "모델 교체", "check": "검사 통과", "icon": "아이콘"}
PRIO = {"high": "높음", "normal": "보통", "low": "낮음"}
WSTATE = {"open": "열림", "done": "반영함", "hold": "보류"}
DEFAULT_CATEGORIES = {
    "characters": "캐릭터", "creatures": "공룡", "environment": "배경(자연)",
    "buildings": "건물·설치물", "equipment": "무기·방어구", "props": "소품·아이템",
}
BACKUP_KEEP = 20
BACKUP_EVERY_SEC = 120
TEXT_FIELDS = ("art", "user_note", "user_at", "claude_note", "claude_at")


def now_utc():
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def today():
    return datetime.now().strftime("%Y-%m-%d")


def empty_board():
    return {
        "schema": 1, "rev": 0, "updated": "", "updated_by": "",
        "catalog": DEFAULT_CATALOG_REL, "concept_dir": DEFAULT_CONCEPT_REL,
        "known_ids": [], "seq": {"u": 0, "w": 0, "r": 0},
        "assets": {}, "custom": [], "wishes": [], "releases": [],
    }


# ---------- 경로 ----------
def to_local_path(p):
    """'C:/x' 와 '/mnt/c/x' 를 지금 돌고 있는 쪽(윈도우/WSL)에 맞게 바꾼다."""
    p = (p or "").strip().strip('"')
    if os.name == "nt":
        m = re.match(r"^/mnt/([a-zA-Z])/(.*)$", p)
        if m:
            return m.group(1).upper() + ":/" + m.group(2)
    else:
        m = re.match(r"^([a-zA-Z]):[\\/](.*)$", p)
        if m:
            return "/mnt/" + m.group(1).lower() + "/" + m.group(2).replace("\\", "/")
    return p


def resolve(base_dir, p):
    p = to_local_path(p)
    if not p:
        return ""
    if not os.path.isabs(p):
        p = os.path.join(base_dir, p)
    return os.path.normpath(p)


def catalog_path(board, board_path, override=None):
    return resolve(os.path.dirname(board_path), override or board.get("catalog") or DEFAULT_CATALOG_REL)


def concept_root(board, board_path, override=None):
    return resolve(os.path.dirname(board_path), override or board.get("concept_dir") or DEFAULT_CONCEPT_REL)


IMAGE_EXT = (".png", ".jpg", ".jpeg", ".webp", ".gif")


def concept_index(root):
    """{'creatures/velociraptor': {'front': 'creatures/velociraptor/velociraptor_front.png' 또는 '', 'v': mtime}}"""
    out = {}
    try:
        cats = [e for e in os.scandir(root) if e.is_dir()]
    except OSError:
        return out
    for c in cats:
        try:
            names = [e for e in os.scandir(c.path) if e.is_dir()]
        except OSError:
            continue
        for n in names:
            front = os.path.join(n.path, n.name + "_front.png")
            ok = os.path.isfile(front)
            out[c.name + "/" + n.name] = {"front": (c.name + "/" + n.name + "/" + n.name + "_front.png") if ok else "",
                                          "v": int(os.path.getmtime(front)) if ok else 0}
    return out


def find_art(p, project_root, c_root):
    """원화 칸의 상대 경로는 Horango 폴더 → 원화 폴더의 부모 → 원화 폴더 순으로 찾는다(옛 위치 my-project/ConceptArt 경로도 찾게)."""
    p = to_local_path(p)
    if not p:
        return ""
    if os.path.isabs(p):
        return os.path.normpath(p)
    tries = [os.path.join(b, p) for b in (project_root, os.path.dirname(c_root), c_root)]
    for t in tries:
        if os.path.exists(t):
            return os.path.normpath(t)
    return os.path.normpath(tries[0])


# ---------- 읽기 ----------
def read_json(path, tries=5):
    last = None
    for i in range(tries):
        try:
            with open(path, "r", encoding="utf-8") as f:
                return json.load(f)
        except FileNotFoundError:
            raise
        except (OSError, ValueError) as e:  # 바꿔치기 순간이면 잠깐 뒤 다시
            last = e
            time.sleep(0.05 * (i + 1))
    raise last


def load_board(path):
    try:
        b = read_json(path)
    except FileNotFoundError:
        b = empty_board()
    return normalize(b)


def load_catalog(path):
    """(catalog dict 또는 None, 오류 문구)"""
    try:
        c = read_json(path)
    except FileNotFoundError:
        return None, "모델 목록 파일이 아직 없어요"
    except Exception as e:  # noqa
        return None, "모델 목록을 못 읽었어요: %s" % e
    if not isinstance(c, dict) or not isinstance(c.get("models"), list):
        return None, "모델 목록 모양이 이상해요(models 없음)"
    return c, ""


# ---------- 정리 ----------
def _state(d):
    d = d if isinstance(d, dict) else {}
    st = d.get("status") if d.get("status") in STATUS else "keep"
    steps = d.get("steps") if isinstance(d.get("steps"), dict) else {}
    out = {"status": st, "steps": {k: bool(steps.get(k)) for k in STEPS}}
    for k in TEXT_FIELDS:
        v = d.get(k)
        out[k] = v if isinstance(v, str) else ""
    return out


def is_default_state(s):
    return s["status"] == "keep" and not any(s["steps"].values()) and not any(
        s[k] for k in ("art", "user_note", "claude_note"))


def _str_list(val, by_line=False, dedup=True):
    if isinstance(val, str):
        items = val.splitlines() if by_line else re.split(r"[\s,]+", val)
    elif isinstance(val, list):
        items = [str(x) for x in val if x is not None]
    else:
        items = []
    out = []
    seen = set()
    for x in items:
        s = x.strip()
        if not s:
            continue
        if dedup:
            if s in seen:
                continue
            seen.add(s)
        out.append(s)
    return out


def normalize(b):
    if not isinstance(b, dict):
        b = {}
    out = empty_board()
    out["rev"] = int(b.get("rev") or 0)
    for k in ("updated", "updated_by", "catalog", "concept_dir"):
        if isinstance(b.get(k), str) and b.get(k):
            out[k] = b[k]
    if isinstance(b.get("known_ids"), list):
        out["known_ids"] = sorted({str(x) for x in b["known_ids"]})
    seq = b.get("seq") if isinstance(b.get("seq"), dict) else {}
    out["seq"] = {"u": int(seq.get("u") or 0), "w": int(seq.get("w") or 0), "r": int(seq.get("r") or 0)}
    assets = b.get("assets") if isinstance(b.get("assets"), dict) else {}
    for aid, d in assets.items():
        s = _state(d)
        if not is_default_state(s):  # 기본값뿐인 줄은 저장하지 않는다(파일을 작게)
            out["assets"][str(aid)] = s
    for d in b.get("custom") or []:
        if not isinstance(d, dict) or not d.get("id"):
            continue
        s = _state(d)
        s.update({
            "id": str(d["id"]), "category": str(d.get("category") or "props"),
            "name": str(d.get("name") or "(이름 없음)"), "sub": str(d.get("sub") or ""),
            "created": str(d.get("created") or ""),
        })
        out["custom"].append(s)
    for d in b.get("wishes") or []:
        if not isinstance(d, dict) or not d.get("id"):
            continue
        out["wishes"].append({
            "id": str(d["id"]), "text": str(d.get("text") or ""), "asset": str(d.get("asset") or ""),
            "prio": d.get("prio") if d.get("prio") in PRIO else "normal",
            "state": d.get("state") if d.get("state") in WSTATE else "open",
            "created": str(d.get("created") or ""), "by": "claude" if d.get("by") == "claude" else "user",
            "user_note": str(d.get("user_note") or ""), "user_at": str(d.get("user_at") or ""),
            "claude_note": str(d.get("claude_note") or ""), "claude_at": str(d.get("claude_at") or ""),
        })
    for d in b.get("releases") or []:
        if not isinstance(d, dict) or not d.get("id"):
            continue
        out["releases"].append({
            "id": str(d["id"]),
            "version": str(d.get("version") or ""),
            "date": str(d.get("date") or ""),
            "build": str(d.get("build") or ""),
            "title": str(d.get("title") or ""),
            "summary": str(d.get("summary") or ""),
            "changes": _str_list(d.get("changes"), by_line=True, dedup=False),
            "wishes": _str_list(d.get("wishes"), by_line=False, dedup=True),
            "assets": _str_list(d.get("assets"), by_line=False, dedup=True),
            "by": "claude" if d.get("by") == "claude" else "user",
            "created": str(d.get("created") or ""),
        })
    # 번호표는 이미 쓴 번호보다 작아지지 않게
    for key, rows in (("u", out["custom"]), ("w", out["wishes"]), ("r", out["releases"])):
        for r in rows:
            m = re.match(r"^%s(\d+)$" % key, r["id"])
            if m:
                out["seq"][key] = max(out["seq"][key], int(m.group(1)))
    return out


# ---------- 잠금 · 쓰기 ----------
class Lock:
    """board.json.lock 을 O_EXCL 로 만들어 잡는다. 윈도우·WSL 양쪽에서 같은 파일로 동작. 10초 넘은 잠금은 버려진 것으로 본다."""

    def __init__(self, board_path, timeout=8.0):
        self.path = board_path + ".lock"
        self.timeout = timeout
        self.fd = None

    def __enter__(self):
        t0 = time.time()
        while True:
            try:
                self.fd = os.open(self.path, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
                os.write(self.fd, str(os.getpid()).encode())
                return self
            except (FileExistsError, FileNotFoundError, PermissionError):
                # 윈도우·WSL 공유 드라이브에선 남이 막 지우는 중인 잠금 파일을 만들면
                # '없음'(WSL)이나 '권한 없음'(윈도우)이 나오기도 한다 → 잡힌 것으로 보고 잠깐 뒤 다시
                try:
                    if time.time() - os.path.getmtime(self.path) > 10:
                        os.remove(self.path)
                        continue
                except OSError:
                    pass
                if time.time() - t0 > self.timeout:
                    raise TimeoutError("board.json.lock 을 잡지 못했어요")
                time.sleep(0.05)

    def __exit__(self, *a):
        try:
            os.close(self.fd)
        except OSError:
            pass
        for _ in range(20):
            try:
                os.remove(self.path)
                break
            except FileNotFoundError:
                break
            except OSError:
                time.sleep(0.05)


def _replace(src, dst):
    for i in range(40):  # 윈도우에서 상대가 파일을 잠깐 열고 있으면 실패하므로 몇 번 더
        try:
            os.replace(src, dst)
            return
        except PermissionError:
            time.sleep(0.05)
    os.replace(src, dst)


def atomic_write_json(path, data):
    tmp = "%s.%d.tmp" % (path, os.getpid())
    with open(tmp, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")
        f.flush()
        os.fsync(f.fileno())
    _replace(tmp, path)


def _backup(path, prev, writer):
    if prev is None:
        return
    bdir = os.path.join(os.path.dirname(path), "backups")
    os.makedirs(bdir, exist_ok=True)
    files = sorted(f for f in os.listdir(bdir) if f.startswith("board-") and f.endswith(".json"))
    if files:
        last = os.path.join(bdir, files[-1])
        young = time.time() - os.path.getmtime(last) < BACKUP_EVERY_SEC
        if young and prev.get("updated_by") == writer:
            return
    name = "board-%s-r%d.json" % (datetime.now().strftime("%Y%m%d-%H%M%S"), int(prev.get("rev") or 0))
    shutil.copyfile(path, os.path.join(bdir, name))
    files = sorted(f for f in os.listdir(bdir) if f.startswith("board-") and f.endswith(".json"))
    for f in files[:-BACKUP_KEEP]:
        try:
            os.remove(os.path.join(bdir, f))
        except OSError:
            pass


class Conflict(Exception):
    def __init__(self, current):
        super().__init__("rev 가 달라요")
        self.current = current


def write_board(path, new_board, writer, base_rev=None):
    """잠금 안에서 저장. base_rev 가 주어졌는데 지금 판과 다르면 Conflict(지금 판). 저장된 판을 돌려준다."""
    with Lock(path):
        try:
            prev_raw = read_json(path)
        except FileNotFoundError:
            prev_raw = None
        cur = normalize(prev_raw) if prev_raw is not None else empty_board()
        if base_rev is not None and int(base_rev) != cur["rev"]:
            raise Conflict(cur)
        b = normalize(new_board)
        b["rev"] = cur["rev"] + 1
        b["updated"] = now_utc()
        b["updated_by"] = writer
        _backup(path, prev_raw, writer)
        atomic_write_json(path, b)
        return b


def modify_board(path, fn, writer):
    """잠금 안에서 읽고 fn(board) 로 고쳐 저장(CLI 용). fn 의 반환값과 저장된 판을 돌려준다."""
    with Lock(path):
        try:
            prev_raw = read_json(path)
        except FileNotFoundError:
            prev_raw = None
        b = normalize(prev_raw) if prev_raw is not None else empty_board()
        rev0 = b["rev"]
        result = fn(b)
        b = normalize(b)
        b["rev"] = rev0 + 1
        b["updated"] = now_utc()
        b["updated_by"] = writer
        _backup(path, prev_raw, writer)
        atomic_write_json(path, b)
        return result, b
