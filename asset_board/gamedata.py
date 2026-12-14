"""게임 수치 덮어쓰기(보드 '데이터' 탭, w12) — server.py(윈도우)와 board.py(WSL)가 같이 쓴다. 표준 라이브러리만.

원본 수치는 저장소의 unity/Assets/Game/Resources/Data/game_data.json (git 안, 읽기만).
보드에서 고친 값은 게임 저장 폴더의 data_overrides.json 에 '바꾼 칸만' 따로 적는다(git 밖):
    {"version": 1,
     "Player":    {"CritChance": 0.15},
     "Items":     {"stone_spear": {"Damage": 14}},          # 표 이름 → 줄 키(Id/Kind/Species/Out) → 칸
     "Nodes":     {"tree_common": {"Hp": 25}},
     "Creatures": {"Trex": {"Hp": 400, "Drops": [...]}},
     "Recipes":   {"arrow": {"Count": 5}},
     "log": [{"at": "2026-12-15 10:00", "what": "아이템 돌창 공격 12 → 14"}]}
게임은 켤 때(F9 새 게임도) 이 파일을 원본 위에 덮어 읽는다(GameData.ApplyOverrides — 같은 규칙).
exe 를 다시 빌드할 필요가 없고, 저장소 파일은 그대로다. 확정할 때만 apply_to_text 로 game_data.json 에 합쳐 PR 로 올린다.
"""
import copy
import json
import os
import re
import subprocess
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
GAME_DATA_REL = os.path.join("unity", "Assets", "Game", "Resources", "Data", "game_data.json")
OVERRIDES_NAME = "data_overrides.json"
# 유니티 Application.persistentDataPath = LocalLow/<회사>/<제품> (ProjectSettings: Horango/Horango)
SAVE_SUBDIR = ("AppData", "LocalLow", "Horango", "Horango")

# 표 이름 → 줄을 찾는 키
TABLES = {"Items": "Id", "Nodes": "Kind", "Creatures": "Species", "Recipes": "Out"}
TABLE_KO = {"Player": "플레이어", "Items": "아이템", "Nodes": "캘 것", "Creatures": "공룡", "Recipes": "레시피"}
LOG_KEEP = 200

# 원본 json 에 칸이 없을 때 게임이 쓰는 값 (C# GameData.cs 의 기본값과 같게)
DEFAULTS = {
    "Items": {"Tier": 1, "Stack": 50, "Power": 0, "Damage": 0, "Speed": 1.0, "Range": 0.0, "Armor": 0, "Heal": 0,
              "Mana": 0, "Cooldown": 0.0},
    "Nodes": {"Hp": 5, "MinPower": 1, "Respawn": 120.0, "Tool": "None", "Drops": []},
    "Creatures": {"Hp": 30, "Damage": 0, "Speed": 4.0, "AggroRange": 7.0, "AttackRange": 1.8, "Cooldown": 1.4,
                  "Respawn": 120.0, "Tier": 1, "Behavior": "Flee", "Drops": []},
    "Recipes": {"Count": 1, "Station": None, "In": {}},
}
FIELD_KO = {
    "Damage": "공격", "Speed": "속도", "Range": "사거리", "Armor": "방어", "Heal": "회복", "Power": "캐는 힘",
    "Cooldown": "쿨타임", "Mana": "마나", "Stack": "쌓기", "Tier": "단계", "Hp": "체력", "MinPower": "필요 힘",
    "Respawn": "다시 생김(초)", "Drops": "드랍", "AggroRange": "알아채는 거리", "AttackRange": "공격 거리",
    "Behavior": "행동", "Count": "개수", "In": "재료", "Station": "작업대",
}
BEHAVIORS = ("Flee", "Defensive", "Aggressive")
PLAYER_KO = {
    "MaxHp": "최대 체력", "HandDamage": "맨손 공격", "Regen": "초당 체력 회복", "StationRange": "작업대 쓰는 거리",
    "ReachRange": "손 닿는 거리", "InventorySlots": "가방 칸", "ToolBonus": "맞는 도구 보너스", "DamageSpread": "피해 흔들림",
    "CritChance": "치명타 확률", "CritMultiplier": "치명타 배수", "MaxStamina": "최대 기력", "RollCost": "구르기 기력",
    "RollCooldown": "구르기 쿨타임", "RollInvulnerable": "구르기 무적 시간", "RollDistance": "구르기 거리",
    "RunSpeed": "달리기 배수", "StaminaRegen": "초당 기력 회복", "StaminaDelay": "기력 회복 대기",
    "MaxMana": "최대 마나", "ManaRegen": "초당 마나 회복", "TargetRange": "타겟 거리",
}
# C# 에서 int 인 칸 (소수를 넣으면 게임이 못 읽음)
INT_FIELDS = {
    "Player": ("MaxHp", "HandDamage", "InventorySlots", "MaxMana"),
    "Items": ("Tier", "Stack", "Power", "Damage", "Armor", "Heal", "Mana"),
    "Nodes": ("Hp", "MinPower"),
    "Creatures": ("Hp", "Damage", "Tier"),
    "Recipes": ("Count",),
}


# ---------- 경로 ----------
def project_root(here=HERE):
    return os.path.dirname(here)


def game_data_path(root=None):
    return os.path.join(root or project_root(), GAME_DATA_REL)


def _windows_profile():
    """윈도우 사용자 폴더 (윈도우: USERPROFILE / WSL: cmd.exe 로 물어 /mnt/c/… 로)."""
    if os.name == "nt":
        return os.environ.get("USERPROFILE") or os.path.expanduser("~")
    try:
        out = subprocess.run(["cmd.exe", "/c", "echo %USERPROFILE%"], capture_output=True, text=True, timeout=10,
                             cwd="/mnt/c").stdout.strip()
        m = re.match(r"^([A-Za-z]):\\(.*)$", out)
        if m:
            return "/mnt/" + m.group(1).lower() + "/" + m.group(2).replace("\\", "/")
    except (OSError, subprocess.SubprocessError):
        pass
    return None


def overrides_path():
    """게임 저장 폴더의 data_overrides.json. 시험할 때는 HORANGO_OVERRIDES 로 바꿀 수 있다."""
    env = os.environ.get("HORANGO_OVERRIDES")
    if env:
        return env
    prof = _windows_profile()
    return os.path.join(prof, *SAVE_SUBDIR, OVERRIDES_NAME) if prof else None


# ---------- 읽기·쓰기 ----------
def load_json(path, default=None):
    try:
        with open(path, "r", encoding="utf-8-sig") as f:
            return json.load(f)
    except (OSError, ValueError):
        return default


def empty_overrides():
    return {"version": 1, "Player": {}, "Items": {}, "Nodes": {}, "Creatures": {}, "Recipes": {}, "log": []}


def load_overrides(path=None):
    o = load_json(path or overrides_path(), None)
    base = empty_overrides()
    if isinstance(o, dict):
        for k in base:
            if k in o:
                base[k] = o[k]
    return base


def save_overrides(ov, path=None):
    path = path or overrides_path()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(ov, f, ensure_ascii=False, indent=1)
    os.replace(tmp, path)


def count_overrides(ov):
    n = len(ov.get("Player") or {})
    for t in TABLES:
        for fields in (ov.get(t) or {}).values():
            n += len(fields or {})
    return n


# ---------- 합치기 (C# GameData.ApplyOverrides 와 같은 규칙) ----------
def merge(base, ov):
    """원본 위에 덮어쓰기를 얹은 새 표. 없는 줄은 건너뛰고 그 목록을 돌려준다."""
    d = copy.deepcopy(base)
    missing = []
    for k, v in (ov.get("Player") or {}).items():
        d.setdefault("Player", {})[k] = copy.deepcopy(v)
    for table, key in TABLES.items():
        rows = {r.get(key): r for r in d.get(table, [])}
        for rid, fields in (ov.get(table) or {}).items():
            row = rows.get(rid)
            if row is None:
                missing.append("%s %s" % (TABLE_KO[table], rid))
                continue
            for f, v in (fields or {}).items():
                row[f] = copy.deepcopy(v)
    return d, missing


# ---------- 검사 ----------
def _num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool)


def validate(d):
    """합친 표를 게임이 받아들일 수 있나 — 없는 아이템·음수·범위. 문제 목록(빈 목록 = 괜찮음)."""
    errs = []
    items = {i.get("Id"): i for i in d.get("Items", [])}
    stations = {b.get("Station") for b in d.get("Buildings", []) if b.get("Station")}

    def name(i):
        return (items.get(i) or {}).get("Name") or i

    def item_ref(i, where):
        if i not in items:
            errs.append("%s: 없는 아이템 '%s'" % (where, i))

    def drops(lst, where):
        if not isinstance(lst, list):
            errs.append("%s: 드랍 형식이 이상해요" % where)
            return
        for dr in lst:
            if not isinstance(dr, dict):
                errs.append("%s: 드랍 형식이 이상해요" % where)
                continue
            item_ref(dr.get("Item"), where + " 드랍")
            mn, mx, ch = dr.get("Min", 1), dr.get("Max", 1), dr.get("Chance", 1.0)
            if not (_num(mn) and _num(mx) and mn >= 0 and mx >= mn):
                errs.append("%s 드랍 %s: 개수는 0 이상, 최소 ≤ 최대" % (where, name(dr.get("Item"))))
            if not (_num(ch) and 0 < ch <= 1):
                errs.append("%s 드랍 %s: 확률은 0보다 크고 1(100%%) 이하" % (where, name(dr.get("Item"))))

    def nonneg(row, fields, where):
        for f in fields:
            if f in row and (not _num(row[f]) or row[f] < 0):
                errs.append("%s %s: 0 이상의 숫자여야 해요 (%r)" % (where, FIELD_KO.get(f, f), row[f]))

    def ints(table, row, where):
        for f in INT_FIELDS[table]:
            v = row.get(f)
            if _num(v) and v != int(v):
                errs.append("%s %s: 정수여야 해요 (%r)" % (where, FIELD_KO.get(f, f), v))

    ints("Player", d.get("Player", {}), "플레이어")
    for t, k in TABLES.items():
        for r in d.get(t, []):
            ints(t, r, "%s %s" % (TABLE_KO[t], r.get("Name") or r.get(k)))
    for t in ("Nodes", "Creatures"):
        for r in d.get(t, []):
            for dr in r.get("Drops") or []:
                if isinstance(dr, dict) and any(_num(dr.get(f)) and dr[f] != int(dr[f]) for f in ("Min", "Max")):
                    errs.append("%s %s 드랍: 개수는 정수" % (TABLE_KO[t], r.get("Name")))
    for r in d.get("Recipes", []):
        for k, v in (r.get("In") or {}).items() if isinstance(r.get("In"), dict) else []:
            if _num(v) and v != int(v):
                errs.append("레시피 %s 재료 %s: 정수" % (r.get("Out"), k))

    p = d.get("Player", {})
    for k, v in p.items():
        if not _num(v) or v < 0:
            errs.append("플레이어 %s: 0 이상의 숫자여야 해요 (%r)" % (k, v))
    for k in ("CritChance", "DamageSpread"):
        if _num(p.get(k)) and p[k] > 1:
            errs.append("플레이어 %s: 1 이하여야 해요 (1 = 100%%)" % k)
    for k in ("MaxHp", "InventorySlots", "MaxStamina"):
        if _num(p.get(k)) and p[k] < 1:
            errs.append("플레이어 %s: 1 이상이어야 해요" % k)

    for i in d.get("Items", []):
        where = "아이템 " + (i.get("Name") or i.get("Id"))
        nonneg(i, ("Tier", "Power", "Damage", "Speed", "Range", "Armor", "Heal", "Mana", "Cooldown"), where)
        if "Stack" in i and (not _num(i["Stack"]) or i["Stack"] < 1):
            errs.append(where + " 쌓기: 1 이상")
        if i.get("Ammo"):
            if (items.get(i["Ammo"]) or {}).get("Kind") != "Ammo":
                errs.append(where + ": 화살 '%s' 이 Ammo 아이템이 아님" % i["Ammo"])
        if (i.get("Ammo") or (i.get("Mana") or 0) > 0) and ((i.get("Range") or 0) <= 0 or (i.get("Cooldown") or 0) <= 0):
            errs.append(where + ": 원거리 무기는 사거리·쿨타임이 0보다 커야 해요")
    for n in d.get("Nodes", []):
        where = "캘 것 " + (n.get("Name") or n.get("Kind"))
        nonneg(n, ("Hp", "MinPower", "Respawn"), where)
        if _num(n.get("Hp")) and n["Hp"] < 1:
            errs.append(where + " 체력: 1 이상")
        drops(n.get("Drops", []), where)
    for c in d.get("Creatures", []):
        where = "공룡 " + (c.get("Name") or c.get("Species"))
        nonneg(c, ("Hp", "Damage", "Speed", "AggroRange", "AttackRange", "Cooldown", "Respawn", "Tier"), where)
        if _num(c.get("Hp")) and c["Hp"] < 1:
            errs.append(where + " 체력: 1 이상")
        if c.get("Behavior", "Flee") not in BEHAVIORS:
            errs.append(where + " 행동: %s 중 하나" % "/".join(BEHAVIORS))
        drops(c.get("Drops", []), where)
    for r in d.get("Recipes", []):
        where = "레시피 " + name(r.get("Out"))
        item_ref(r.get("Out"), "레시피")
        if "Count" in r and (not _num(r["Count"]) or r["Count"] < 1):
            errs.append(where + " 개수: 1 이상")
        ins = r.get("In") or {}
        if not isinstance(ins, dict) or not ins:
            errs.append(where + ": 재료가 하나는 있어야 해요")
        else:
            for k, v in ins.items():
                item_ref(k, where)
                if not _num(v) or v < 1:
                    errs.append("%s 재료 %s: 1 이상" % (where, name(k)))
        st = r.get("Station")
        if st and st not in stations:
            errs.append("%s: 없는 작업대 '%s'" % (where, st))
    return errs


# ---------- 바꾼 것 기록 ----------
BEHAVIOR_KO = {"Flee": "도망", "Defensive": "맞으면 반격", "Aggressive": "먼저 공격"}


def _range(x):
    mn, mx = x.get("Min", 1), x.get("Max", 1)
    return "%s" % mn if mn == mx else "%s-%s" % (mn, mx)


def _fmt(v, names=None):
    names = names or {}
    if isinstance(v, dict):
        return ", ".join("%s %s" % (names.get(k, k), x) for k, x in v.items())
    if isinstance(v, list):
        return ", ".join("%s %s%s" % (names.get(x.get("Item"), x.get("Item")), _range(x),
                                         "" if x.get("Chance", 1) >= 1 else " %d%%" % round(x["Chance"] * 100))
                         for x in v if isinstance(x, dict))
    if isinstance(v, str) and v in BEHAVIOR_KO:
        return BEHAVIOR_KO[v]
    return "없음" if v is None else str(v)


def describe_changes(base, old_ov, new_ov):
    """덮어쓰기가 바뀐 칸마다 한 줄: '아이템 돌창 공격 12 → 14' (원래 값으로 되돌리면 '… → 원래 12')."""
    old_d, _ = merge(base, old_ov)
    new_d, _ = merge(base, new_ov)
    lines = []
    names = {r.get("Id"): r.get("Name") or r.get("Id") for r in base.get("Items", [])}

    def _f(v):
        return _fmt(v, names)

    def label(table, row):
        return row.get("Name") or {r.get("Id"): r.get("Name") for r in base.get("Items", [])}.get(row.get("Out")) \
            or row.get(TABLES.get(table, ""), "")

    keys = set((old_ov.get("Player") or {})) | set((new_ov.get("Player") or {}))
    for k in sorted(keys):
        a, b = old_d.get("Player", {}).get(k), new_d.get("Player", {}).get(k)
        if a != b:
            back = k not in (new_ov.get("Player") or {})
            lines.append("플레이어 %s %s → %s%s" % (PLAYER_KO.get(k, k), _f(a), "원래 " if back else "", _f(b)))
    for table, key in TABLES.items():
        o, n = old_ov.get(table) or {}, new_ov.get(table) or {}
        rows_old = {r.get(key): r for r in old_d.get(table, [])}
        rows_new = {r.get(key): r for r in new_d.get(table, [])}
        for rid in sorted(set(o) | set(n)):
            ro, rn = rows_old.get(rid), rows_new.get(rid)
            if ro is None or rn is None:
                continue
            for f in sorted(set(o.get(rid) or {}) | set(n.get(rid) or {})):
                a = ro.get(f, DEFAULTS.get(table, {}).get(f))
                b = rn.get(f, DEFAULTS.get(table, {}).get(f))
                if a != b:
                    back = f not in (n.get(rid) or {})
                    lines.append("%s %s %s %s → %s%s" % (TABLE_KO[table], label(table, rn), FIELD_KO.get(f, f),
                                                          _f(a), "원래 " if back else "", _f(b)))
    return lines


def _int_fix(table, f, v):
    """정수 칸의 120.0 → 120 (게임의 json 읽기가 정수 칸에 소수점 표기를 싫어함)."""
    if f in INT_FIELDS.get(table, ()) and isinstance(v, float) and v == int(v):
        return int(v)
    return v


def clean(base, ov):
    """원래 값과 같아진 칸·빈 줄을 덮어쓰기에서 뺀다 (원래 값으로 되돌린 것)."""
    ov = copy.deepcopy(ov)
    for k in list((ov.get("Player") or {})):
        ov["Player"][k] = _int_fix("Player", k, ov["Player"][k])
    for t in TABLES:
        for fields in (ov.get(t) or {}).values():
            for f in list(fields or {}):
                fields[f] = _int_fix(t, f, fields[f])
    out = empty_overrides()
    out["log"] = list(ov.get("log") or [])
    bp = base.get("Player", {})
    for k, v in (ov.get("Player") or {}).items():
        if bp.get(k) != v:
            out["Player"][k] = v
    for table, key in TABLES.items():
        rows = {r.get(key): r for r in base.get(table, [])}
        for rid, fields in (ov.get(table) or {}).items():
            row = rows.get(rid, {})
            keep = {f: v for f, v in (fields or {}).items() if row.get(f, DEFAULTS.get(table, {}).get(f)) != v}
            if keep:
                out[table][rid] = keep
    return out


def update(base, old_ov, new_ov, who="보드"):
    """보드에서 저장: 정리 → 합쳐서 검사 → 괜찮으면 바뀐 것을 기록에 붙여 돌려준다. (덮어쓰기, 문제 목록, 바뀐 줄)"""
    new_ov = clean(base, new_ov)
    merged, _ = merge(base, new_ov)
    errs = validate(merged)
    if errs:
        return None, errs, []
    changes = describe_changes(base, old_ov, new_ov)
    stamp = datetime.now().strftime("%Y-%m-%d %H:%M")
    new_ov["log"] = (list(old_ov.get("log") or []) + [{"at": stamp, "by": who, "what": c} for c in changes])[-LOG_KEEP:]
    return new_ov, [], changes


# ---------- 확정: game_data.json 글자에 합치기 (줄 모양 그대로) ----------
def _js(v):
    """지금 파일과 같은 모양: { "a": 1, "b": { "c": 2 } }, [ { … }, { … } ]"""
    if isinstance(v, dict):
        return "{ " + ", ".join("%s: %s" % (json.dumps(k, ensure_ascii=False), _js(x)) for k, x in v.items()) + " }" if v else "{}"
    if isinstance(v, list):
        return "[ " + ", ".join(_js(x) for x in v) + " ]" if v else "[]"
    return json.dumps(v, ensure_ascii=False)


def _ordered(row, fields):
    """칸 순서 유지: 있던 칸은 그 자리, 새 칸은 Slot·Desc·Drops 앞(없으면 끝)."""
    out = {}
    new = [f for f in fields if f not in row]
    for k, v in row.items():
        if k in ("Slot", "Desc", "Drops") and new:
            for f in new:
                out[f] = fields[f]
            new = []
        out[k] = fields.get(k, v)
    for f in new:
        out[f] = fields[f]
    return out


def _depth(ln):
    t = re.sub(r'"(?:[^"\\]|\\.)*"', '""', ln)
    return t.count("{") + t.count("[") - t.count("}") - t.count("]")


def apply_to_text(text, ov):
    """game_data.json 글자 위에 덮어쓰기를 합친다 — 한 항목이 한 줄(공룡은 드랍이 둘째 줄)인 지금 모양을 그대로 두고
    그 항목 줄만 바꾼다. (바뀐 글자, 바꾼 칸 수, 못 찾은 것 목록)"""
    lines = text.split("\n")
    changed, missing = 0, []
    for table, key in TABLES.items():
        for rid, fields in (ov.get(table) or {}).items():
            if not fields:
                continue
            pat = re.compile(r'^(\s*)\{\s*"%s"\s*:\s*"%s"\s*[,}]' % (re.escape(key), re.escape(rid)))
            for i, ln in enumerate(lines):
                m = pat.match(ln)
                if not m:
                    continue
                j, depth = i, _depth(ln)
                while depth > 0 and j + 1 < len(lines):
                    j += 1
                    depth += _depth(lines[j])
                block = "\n".join(lines[i:j + 1]).rstrip()
                comma = "," if block.endswith(",") else ""
                row = json.loads(block[:-1] if comma else block)
                row = _ordered(row, fields)
                ind = m.group(1)
                if j > i and "Drops" in row:   # 두 줄 모양: 드랍만 둘째 줄
                    drops = row.pop("Drops")
                    head = _js(row)[:-2] + ","
                    new_lines = [ind + head, ind + "  " + '"Drops": ' + _js(drops) + " }" + comma]
                else:
                    new_lines = [ind + _js(row) + comma]
                lines[i:j + 1] = new_lines
                changed += len(fields)
                break
            else:
                missing.append("%s %s" % (TABLE_KO[table], rid))
    text = "\n".join(lines)
    pv = ov.get("Player") or {}
    if pv:
        m = re.search(r'"Player"\s*:\s*\{(.*?)\}', text, re.S)
        if not m:
            missing.append("플레이어")
        else:
            body = m.group(1)
            for k, v in pv.items():
                val = json.dumps(v, ensure_ascii=False)
                body2, n = re.subn(r'("%s"\s*:\s*)(-?[0-9.eE+-]+|true|false|null|"[^"]*")' % re.escape(k),
                                   lambda mm: mm.group(1) + val, body)
                if n == 0:
                    body2 = body.rstrip() + ',\n              "%s": %s ' % (k, val)
                body = body2
                changed += 1
            text = text[:m.start(1)] + body + text[m.end(1):]
    json.loads(text)  # 깨지지 않았는지
    return text, changed, missing
