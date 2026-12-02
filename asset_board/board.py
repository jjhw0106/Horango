#!/usr/bin/env python3
"""Horango 에셋 보드 — Claude 용 명령줄 (WSL python3, 표준 라이브러리만). 한 줄에 하나씩 짧게 출력한다.

  board.py summary                         전체 숫자
  board.py list [--cat C] [--status S] [--changed] [--q 글자]
  board.py wishes [--open]                 '바꾸고 싶은 것' 목록
  board.py inbox                           사용자가 쓴 뒤 아직 Claude 가 답 안 한 것
  board.py show <id>
  board.py reply <id|u1|w1> "답"           Claude 답(빈 글자면 지움)
  board.py set <id> --status 진행 --step 원화=1 --step 아이콘=0 --art art/final/x.png
  board.py set w1 --state 반영함 --prio 낮음
  board.py add-wish "글" [--asset id] [--prio 높음]
  board.py add-asset --cat creatures "익룡" [--sub 하늘]
  board.py rm <u1|w1|빠진 id>              직접 추가한 줄·바람·목록에서 빠진 메모 지우기
  board.py sync                            모델 목록을 다시 읽어 새로/빠짐 보고(메모는 그대로),
                                           원화 칸이 비었는데 ConceptArt/<분류>/<이름>/ 폴더가 있으면 그 경로를 채움
  공통: --board PATH  --catalog PATH  --concepts PATH(시험용)
id 는 정확히 안 써도 됨: 'trex' → creatures.trex 처럼 끝부분·이름으로 찾아 준다.
"""
import argparse
import os
import sys
from datetime import datetime, timezone

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import boardlib as bl  # noqa: E402

SHORT = {"keep": "그대로", "plan": "바꿀", "doing": "진행", "done": "끝"}
ALIAS_STATUS = {"keep": "keep", "그대로": "keep", "그대로둠": "keep", "plan": "plan", "바꿀": "plan", "바꿀예정": "plan",
                "예정": "plan", "doing": "doing", "진행": "doing", "진행중": "doing", "done": "done", "끝": "done", "완료": "done"}
ALIAS_STEP = {"art": "art", "원화": "art", "model": "model", "모델": "model", "모델교체": "model", "교체": "model",
              "check": "check", "검사": "check", "검사통과": "check", "icon": "icon", "아이콘": "icon"}
ALIAS_PRIO = {"high": "high", "높음": "high", "상": "high", "h": "high", "normal": "normal", "보통": "normal", "중": "normal",
              "n": "normal", "low": "low", "낮음": "low", "하": "low", "l": "low"}
ALIAS_WSTATE = {"open": "open", "열림": "open", "done": "done", "반영함": "done", "반영": "done", "hold": "hold", "보류": "hold"}


def die(msg, code=1):
    print(msg)
    sys.exit(code)


def pick(alias, v, what):
    k = (v or "").replace(" ", "").lower()
    if k not in alias:
        die("%s 값을 모르겠어요: %s (가능: %s)" % (what, v, ", ".join(sorted(set(alias)))))
    return alias[k]


def short(s, n=50):
    s = (s or "").replace("\r", "").replace("\n", "⏎")
    return s if len(s) <= n else s[: n - 1] + "…"


def local_time(iso):
    if not iso:
        return ""
    try:
        return datetime.strptime(iso, "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=timezone.utc).astimezone().strftime("%m-%d %H:%M")
    except ValueError:
        return iso


def needs_reply(s):
    """사용자가 메모를 쓴 뒤 Claude 가 아직 답하지 않았나"""
    return bool(s.get("user_note")) and (not s.get("claude_at") or (s.get("user_at") or "") > s["claude_at"])


def wish_needs_reply(w):
    has = bool(w["user_note"]) if w.get("by") == "claude" else bool(w["text"] or w["user_note"])
    return has and (not w["claude_at"] or (w["user_at"] or "") > w["claude_at"])


class Ctx:
    def __init__(self, a):
        self.board_path = bl.resolve(os.getcwd(), a.board) if a.board else bl.DEFAULT_BOARD
        self.cat_override = bl.resolve(os.getcwd(), a.catalog) if a.catalog else None
        self.concept_override = bl.resolve(os.getcwd(), a.concepts) if a.concepts else None
        self.board = bl.load_board(self.board_path)
        self.cat_path = bl.catalog_path(self.board, self.board_path, self.cat_override)
        self.catalog, self.cat_err = bl.load_catalog(self.cat_path)
        self.concept_root = bl.concept_root(self.board, self.board_path, self.concept_override)
        self.models = {m["id"]: m for m in (self.catalog or {}).get("models", []) if isinstance(m, dict) and m.get("id")}
        self.cats = dict(bl.DEFAULT_CATEGORIES)
        if self.catalog and isinstance(self.catalog.get("categories"), dict):
            self.cats = dict(self.catalog["categories"])

    def warn_catalog(self):
        if self.catalog is None:
            print("! %s: %s" % (self.cat_err, self.cat_path))

    def missing_ids(self):
        if self.catalog is None:
            return []
        return sorted(k for k in self.board["assets"] if k not in self.models)

    def rows(self):
        """(id, 이름, 분류, 상태 dict, 종류 'cat'|'custom'|'missing')"""
        out = []
        for mid, m in self.models.items():
            out.append((mid, m.get("name_ko") or mid, m.get("category", ""), state_of(self.board, mid), "cat"))
        for c in self.board["custom"]:
            out.append((c["id"], c["name"], c["category"], c, "custom"))
        for mid in self.missing_ids():
            out.append((mid, mid, mid.split(".")[0], self.board["assets"][mid], "missing"))
        return out

    def find(self, key):
        """정확한 id → 끝부분/이름 일치 순으로 찾는다. ('cat'|'custom'|'wish'|'missing', id)"""
        b = self.board
        wish_ids = {w["id"] for w in b["wishes"]}
        cust_ids = {c["id"] for c in b["custom"]}
        if key in self.models:
            return "cat", key
        if key in cust_ids:
            return "custom", key
        if key in wish_ids:
            return "wish", key
        if key in b["assets"]:
            return "missing", key
        k = key.lower()
        hits = [mid for mid, m in self.models.items()
                if mid.lower().split(".")[-1] == k or (m.get("name_ko") or "") == key or mid.lower().endswith("." + k)]
        hits += [c["id"] for c in b["custom"] if c["name"] == key]
        if len(hits) == 1:
            return ("custom" if hits[0] in cust_ids else "cat"), hits[0]
        if len(hits) > 1:
            die("여러 개가 맞아요: " + ", ".join(hits[:10]))
        cand = [mid for mid in self.models if k in mid.lower()][:8]
        die("없는 id: %s%s" % (key, ("  (비슷한 것: " + ", ".join(cand) + ")") if cand else ""))


def concept_key(mid):
    cat, _, name = mid.partition(".")
    return cat + "/" + name


def concept_art_path(c, mid, info):
    """원화 칸에 넣을 경로: my-project 기준 'ConceptArt/<분류>/<이름>/<이름>_front.png' (앞모습이 없으면 폴더)"""
    base = os.path.basename(os.path.normpath(c.concept_root))
    return base + "/" + (info["front"] or concept_key(mid) + "/")


def state_of(b, mid):
    return b["assets"].get(mid) or bl._state({})


def steps_txt(s):
    done = [bl.STEPS[k] for k in bl.STEPS if s["steps"].get(k)]
    return ("✓" + ",".join(done)) if done else ""


def row_line(mid, name, cat, s, kind):
    parts = [mid, name if name != mid else "", "[%s]" % SHORT[s["status"]], steps_txt(s)]
    if s.get("art"):
        parts.append("원화:" + short(s["art"], 30))
    if s.get("user_note"):
        parts.append('내:"%s"' % short(s["user_note"]))
    if s.get("claude_note"):
        parts.append('C:"%s"' % short(s["claude_note"], 40))
    if kind == "custom":
        parts.append("[직접]")
    if kind == "missing":
        parts.append("[목록에서 빠짐]")
    if needs_reply(s):
        parts.append("!답필요")
    return " ".join(p for p in parts if p)


def wish_line(w):
    parts = [w["id"], "[%s/%s]" % (bl.WSTATE[w["state"]], bl.PRIO[w["prio"]]), short(w["text"], 60)]
    if w["asset"]:
        parts.append("→" + w["asset"])
    if w["user_note"]:
        parts.append('내:"%s"' % short(w["user_note"]))
    if w["claude_note"]:
        parts.append('C:"%s"' % short(w["claude_note"], 40))
    if w.get("by") == "claude":
        parts.append("[Claude가 씀]")
    if wish_needs_reply(w):
        parts.append("!답필요")
    return " ".join(parts)


# ---------- 명령 ----------
def cmd_summary(c, a):
    c.warn_catalog()
    b = c.board
    rows = c.rows()
    cnt = {k: 0 for k in bl.STATUS}
    steps = {k: 0 for k in bl.STEPS}
    todo = 0
    for _, _, _, s, kind in rows:
        if kind == "missing":
            continue
        cnt[s["status"]] += 1
        todo += s["status"] != "keep"
        for k in bl.STEPS:
            steps[k] += bool(s["steps"].get(k))
    ws = {k: sum(1 for w in b["wishes"] if w["state"] == k) for k in bl.WSTATE}
    reply = sum(1 for r in rows if needs_reply(r[3])) + sum(1 for w in b["wishes"] if wish_needs_reply(w))
    new = [m for m in c.models if b["known_ids"] and m not in b["known_ids"]]
    print("rev %d (%s) · 모델 %d + 직접 %d · %s" % (
        b["rev"], ("%s %s" % (b["updated_by"], local_time(b["updated"]))) if b["updated"] else "아직 저장 전",
        len(c.models), len(b["custom"]),
        " · ".join("%s %d" % (SHORT[k], v) for k, v in cnt.items())))
    print("단계: %s (손볼 것 %d)" % (" · ".join("%s %d" % (bl.STEPS[k], v) for k, v in steps.items()), todo))
    print("바꾸고 싶은 것 %d (%s) · 답 필요 %d · 목록에서 빠짐 %d · 새 모델 %d%s" % (
        len(b["wishes"]), " · ".join("%s %d" % (bl.WSTATE[k], v) for k, v in ws.items()), reply,
        len(c.missing_ids()), len(new), "" if b["known_ids"] else " (sync 전)"))


def cmd_list(c, a):
    c.warn_catalog()
    st = pick(ALIAS_STATUS, a.status, "상태") if a.status else None
    q = (a.q or "").lower()
    n = 0
    for mid, name, cat, s, kind in c.rows():
        if a.cat and cat != a.cat and c.cats.get(cat) != a.cat:
            continue
        if st and s["status"] != st:
            continue
        if a.changed and kind == "cat" and bl.is_default_state(s):
            continue
        if q and q not in (mid + " " + name + " " + s.get("user_note", "") + " " + s.get("claude_note", "")).lower():
            continue
        print(row_line(mid, name, cat, s, kind))
        n += 1
    if n == 0:
        print("(없음)")


def cmd_wishes(c, a):
    ws = [w for w in c.board["wishes"] if not a.open or w["state"] == "open"]
    for w in ws:
        print(wish_line(w))
    if not ws:
        print("(없음)")


def cmd_inbox(c, a):
    n = 0
    for mid, name, cat, s, kind in c.rows():
        if needs_reply(s):
            print(row_line(mid, name, cat, s, kind))
            n += 1
    for w in c.board["wishes"]:
        if wish_needs_reply(w):
            print(wish_line(w))
            n += 1
    if not n:
        print("(답할 것 없음)")


def claude_line(s):
    if not s.get("claude_note"):
        return "Claude 답: -"
    return "Claude 답 (%s): %s" % (local_time(s.get("claude_at")), s["claude_note"])


def fmt_size(sz):
    if not isinstance(sz, dict) or not sz:
        return "-"
    names = {"height": "높이", "width": "너비", "length": "길이", "depth": "깊이", "radius": "반지름"}
    return " ".join("%s %sm" % (names.get(k, k), v) for k, v in sz.items())


def cmd_show(c, a):
    kind, rid = c.find(a.id)
    b = c.board
    if kind == "wish":
        w = next(x for x in b["wishes"] if x["id"] == rid)
        print("%s [%s/%s] 만든 날 %s%s" % (w["id"], bl.WSTATE[w["state"]], bl.PRIO[w["prio"]], w["created"],
                                        (" → " + w["asset"]) if w["asset"] else ""))
        print("글: " + w["text"])
        if w["user_note"]:
            print("내 메모 (%s): %s" % (local_time(w["user_at"]), w["user_note"]))
        print(claude_line(w))
        return
    if kind == "custom":
        s = next(x for x in b["custom"] if x["id"] == rid)
        print("%s %s (%s) [직접 추가, %s]" % (rid, s["name"], "/".join(x for x in (c.cats.get(s["category"], s["category"]), s["sub"]) if x), s["created"]))
    elif kind == "missing":
        s = b["assets"][rid]
        print("%s [목록에서 빠짐 — 모델 목록에 더는 없음]" % rid)
    else:
        m = c.models[rid]
        s = state_of(b, rid)
        anims = m.get("anims") or []
        print("%s %s (%s)%s" % (rid, m.get("name_ko", ""), "/".join(x for x in (c.cats.get(m.get("category"), m.get("category")), m.get("sub")) if x),
                                (" 묶음:" + m["group"]) if m.get("group") else ""))
        print("크기 %s · %s · 출처 %s" % (fmt_size(m.get("size_m")),
                                       ("뼈대 있음 동작 %d(%s)" % (len(anims), ",".join(anims))) if m.get("rigged") else "고정(뼈대 없음)",
                                       m.get("source", "-")))
        extra = "경로 %s" % m.get("path", "-")
        if m.get("used_by"):
            extra += " · 쓰는 곳 " + ",".join(m["used_by"])
        if m.get("attach"):
            extra += " · 붙는 곳 " + ",".join(map(str, m["attach"]))
        if m.get("notes"):
            extra += " · 참고 " + m["notes"]
        print(extra)
        ci = bl.concept_index(c.concept_root).get(concept_key(rid))
        if ci:
            print("원화 폴더: %s (%s)" % (concept_art_path(c, rid, {"front": ""}), "앞모습 있음" if ci["front"] else "앞모습 아직 없음"))
    print("[%s] 단계 %s" % (bl.STATUS[s["status"]], " ".join(bl.STEPS[k] + ("✓" if s["steps"][k] else "·") for k in bl.STEPS)))
    if s.get("art"):
        print("원화: " + s["art"])
    if s.get("user_note"):
        print("내 메모 (%s): %s" % (local_time(s.get("user_at")), s["user_note"]))
    print(claude_line(s))
    rel = [w for w in b["wishes"] if w["asset"] == rid]
    for w in rel:
        print("관련 바람: " + wish_line(w))


def _target(b, kind, rid):
    """고칠 dict 를 돌려준다(카탈로그 줄은 없으면 만든다)."""
    if kind == "wish":
        return next(x for x in b["wishes"] if x["id"] == rid)
    if kind == "custom":
        return next(x for x in b["custom"] if x["id"] == rid)
    if rid not in b["assets"]:
        b["assets"][rid] = bl._state({})
    return b["assets"][rid]


def save(c, fn):
    res, b = bl.modify_board(c.board_path, fn, "claude")
    return res, b["rev"]


def cmd_reply(c, a):
    kind, rid = c.find(a.id)

    def fn(b):
        t = _target(b, kind, rid)
        t["claude_note"] = a.text
        t["claude_at"] = bl.now_utc() if a.text else ""
    _, rev = save(c, fn)
    print("ok rev %d %s 답 %s" % (rev, rid, "저장" if a.text else "지움"))


def cmd_set(c, a):
    kind, rid = c.find(a.id)
    ch = []
    if kind == "wish":
        if a.status or a.step or a.art is not None or a.name or a.sub is not None or a.cat:
            die("바람(w)에는 --state --prio --asset --text 만 돼요")
    elif a.state or a.prio or a.asset is not None or a.text:
        die("--state --prio --asset --text 는 바람(w)에만 돼요")
    if (a.name or a.sub is not None or a.cat) and kind != "custom":
        die("--name --sub --cat 은 직접 추가한 줄(u)에만 돼요")
    st = pick(ALIAS_STATUS, a.status, "상태") if a.status else None
    steps = {}
    for s in a.step or []:
        k, eq, v = s.partition("=")
        steps[pick(ALIAS_STEP, k, "단계")] = (not eq) or v.strip().lower() not in ("0", "", "false", "no", "x", "아니")

    def fn(b):
        t = _target(b, kind, rid)
        if st:
            t["status"] = st
            ch.append("상태=" + bl.STATUS[st])
        for k, v in steps.items():
            t["steps"][k] = v
            ch.append("%s=%d" % (bl.STEPS[k], v))
        if a.art is not None:
            t["art"] = a.art
            ch.append("원화")
        for key, val, alias, label in (("prio", a.prio, ALIAS_PRIO, "중요도"), ("state", a.state, ALIAS_WSTATE, "상태")):
            if val:
                t[key] = pick(alias, val, label)
                ch.append("%s=%s" % (label, val))
        for key, val in (("asset", a.asset), ("text", a.text), ("name", a.name), ("sub", a.sub), ("category", a.cat)):
            if val is not None:
                t[key] = val
                ch.append(key)
    if not (st or steps or a.art is not None or a.prio or a.state or a.asset is not None or a.text or a.name
            or a.sub is not None or a.cat):
        die("바꿀 것이 없어요 (--status --step --art …)")
    _, rev = save(c, fn)
    print("ok rev %d %s %s" % (rev, rid, " ".join(ch)))


def cmd_add_wish(c, a):
    if a.asset:
        a.asset = c.find(a.asset)[1]
    prio = pick(ALIAS_PRIO, a.prio, "중요도") if a.prio else "normal"

    def fn(b):
        b["seq"]["w"] += 1
        wid = "w%d" % b["seq"]["w"]
        b["wishes"].append({"id": wid, "text": a.text, "asset": a.asset or "", "prio": prio, "state": "open",
                            "created": bl.today(), "by": "claude",
                            "user_note": "", "user_at": "", "claude_note": "", "claude_at": ""})
        return wid
    wid, rev = save(c, fn)
    print("ok rev %d %s" % (rev, wid))


def cmd_add_asset(c, a):
    cat = a.cat
    if cat not in c.cats:
        back = {v: k for k, v in c.cats.items()}
        if cat in back:
            cat = back[cat]
        else:
            die("분류를 모르겠어요: %s (가능: %s)" % (a.cat, ", ".join(c.cats)))

    def fn(b):
        b["seq"]["u"] += 1
        uid = "u%d" % b["seq"]["u"]
        row = bl._state({"status": "plan"})
        row.update({"id": uid, "category": cat, "name": a.name, "sub": a.sub or "", "created": bl.today()})
        b["custom"].append(row)
        return uid
    uid, rev = save(c, fn)
    print("ok rev %d %s (%s, 바꿀 예정)" % (rev, uid, c.cats[cat]))


def cmd_rm(c, a):
    kind, rid = c.find(a.id)
    if kind == "cat":
        die("모델 목록에 있는 줄은 지울 수 없어요. 메모만 지우려면 set/reply 로 비우세요")

    def fn(b):
        if kind == "wish":
            b["wishes"] = [w for w in b["wishes"] if w["id"] != rid]
        elif kind == "custom":
            b["custom"] = [x for x in b["custom"] if x["id"] != rid]
        else:
            b["assets"].pop(rid, None)
    _, rev = save(c, fn)
    print("ok rev %d %s 지움" % (rev, rid))


def cmd_sync(c, a):
    if c.catalog is None:
        die("! %s: %s" % (c.cat_err, c.cat_path))
    ids = sorted(c.models)
    old = set(c.board["known_ids"])
    added = [i for i in ids if i not in old] if old else []
    removed = sorted(i for i in old if i not in c.models)
    with_notes = c.missing_ids()
    ci = bl.concept_index(c.concept_root)
    filled = []

    def fn(b):
        b["known_ids"] = ids
        for mid in ids:
            info = ci.get(concept_key(mid))
            st = b["assets"].get(mid)
            if info and not (st and st["art"]):
                t = _target(b, "cat", mid)
                t["art"] = concept_art_path(c, mid, info)
                filled.append(mid)
    _, rev = save(c, fn)
    first = "" if old else " (첫 동기화 — 지금 목록을 기준으로 삼음)"
    print("모델 %d개 (%s)%s · 새로 %d%s · 빠짐 %d%s · 메모 남은 빠진 줄 %d%s · rev %d" % (
        len(ids), (c.catalog or {}).get("updated", "-"), first,
        len(added), (": " + ", ".join(added[:20]) + (" …" if len(added) > 20 else "")) if added else "",
        len(removed), (": " + ", ".join(removed[:20])) if removed else "",
        len(with_notes), (": " + ", ".join(with_notes)) if with_notes else "", rev))
    if filled:
        print("원화 칸 채움 %d: %s" % (len(filled), ", ".join(filled[:20]) + (" …" if len(filled) > 20 else "")))


def main(argv=None):
    common = argparse.ArgumentParser(add_help=False)
    common.add_argument("--board", default=argparse.SUPPRESS)
    common.add_argument("--catalog", default=argparse.SUPPRESS)
    common.add_argument("--concepts", default=argparse.SUPPRESS)
    ap = argparse.ArgumentParser(prog="board.py", description="Horango 에셋 보드 (Claude 용)", parents=[common])
    sp = ap.add_subparsers(dest="cmd", required=True)
    sp.add_parser("summary", parents=[common])
    p = sp.add_parser("list", parents=[common])
    p.add_argument("--cat")
    p.add_argument("--status")
    p.add_argument("--changed", action="store_true")
    p.add_argument("--q")
    p = sp.add_parser("wishes", parents=[common])
    p.add_argument("--open", action="store_true")
    sp.add_parser("inbox", parents=[common])
    p = sp.add_parser("show", parents=[common])
    p.add_argument("id")
    p = sp.add_parser("reply", parents=[common])
    p.add_argument("id")
    p.add_argument("text")
    p = sp.add_parser("set", parents=[common])
    p.add_argument("id")
    for f in ("--status", "--art", "--prio", "--state", "--asset", "--text", "--name", "--sub", "--cat"):
        p.add_argument(f)
    p.add_argument("--step", action="append", help="원화=1 / 모델=0 …")
    p = sp.add_parser("add-wish", parents=[common])
    p.add_argument("text")
    p.add_argument("--asset")
    p.add_argument("--prio")
    p = sp.add_parser("add-asset", parents=[common])
    p.add_argument("name")
    p.add_argument("--cat", required=True)
    p.add_argument("--sub")
    p = sp.add_parser("rm", parents=[common])
    p.add_argument("id")
    sp.add_parser("sync", parents=[common])
    a = ap.parse_args(argv)
    a.board = getattr(a, "board", None)
    a.catalog = getattr(a, "catalog", None)
    a.concepts = getattr(a, "concepts", None)
    c = Ctx(a)
    {"summary": cmd_summary, "list": cmd_list, "wishes": cmd_wishes, "inbox": cmd_inbox, "show": cmd_show,
     "reply": cmd_reply, "set": cmd_set, "add-wish": cmd_add_wish, "add-asset": cmd_add_asset, "rm": cmd_rm,
     "sync": cmd_sync}[a.cmd](c, a)


if __name__ == "__main__":
    main()
