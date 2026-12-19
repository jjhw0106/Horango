"""Horango Dev Board — '3D 모델' 탭이 쓰는 자료를 모은다 (표준 라이브러리만).

게임을 빌드하지 않고 모델이 게임 안에서 어떻게 보이는지 브라우저에서 확인하려면, 게임이 모델을 세울 때 쓰는 값이
필요하다. 그 값을 여기에 다시 적지 않고 **게임 파일에서 그대로 읽어** 보낸다 (게임이 바뀌면 뷰어도 따라 바뀌게):

    model_catalog.json        모델 목록 (경로·크기·뼈대)
    game_data.json            아이템(무기·방어구 칸), 공룡(크기 배수·색), 용병, 주인공 속도, 지역 밝기·안개색
    World/CreatureView.cs     종 → 모델·걷는 속도·사람형 여부·손에 든 무기 (Table)
    World/CameraRig.cs        카메라 각도 A·B·C 와 기본값, 화각
    Shaders/HorangoToon.shader 툰 명암·외곽선 기본값
    Scripts/**/*.cs           게임이 이름으로 부르는 동작 (글자 그대로 찾음)

읽지 못한 값은 뷰어가 가진 기본값을 쓰고, 무엇을 못 읽었는지 'warnings' 로 알려 준다.
"""
import json
import os
import re

GAME_REL = os.path.join("unity", "Assets", "Game")
MODELS_REL = os.path.join(GAME_REL, "Resources", "Models")
CATALOG_REL = os.path.join(GAME_REL, "Resources", "Data", "model_catalog.json")
GAMEDATA_REL = os.path.join(GAME_REL, "Resources", "Data", "game_data.json")
AI3D_REL = os.path.join("art", "ai3d")

# 브라우저에 내줄 수 있는 파일 (모델과 그 모델이 가리키는 그림·데이터)
MODEL_EXT = (".glb", ".gltf")
SERVE_EXT = MODEL_EXT + (".bin", ".png", ".jpg", ".jpeg", ".webp")
# 파일 주소의 첫 마디 → 그 폴더 (작업 폴더 뿌리 기준)
ROOTS = {"models": MODELS_REL, "ai3d": AI3D_REL}


def _read(path):
    try:
        with open(path, encoding="utf-8-sig") as f:
            return f.read()
    except (OSError, UnicodeDecodeError):
        return None


def _read_json(path):
    text = _read(path)
    if text is None:
        return None
    try:
        return json.loads(text)
    except ValueError:
        pass
    try:                                   # 게임 데이터에는 // 설명 줄이 섞여 있다 (유니티는 그냥 읽음)
        return json.loads(_strip_comments(text))
    except ValueError:
        return None


def _strip_comments(text):
    """문자열 밖의 // 부터 줄 끝까지를 지운다."""
    out, i, n, in_str = [], 0, len(text), False
    while i < n:
        c = text[i]
        if in_str:
            out.append(c)
            if c == "\\" and i + 1 < n:
                out.append(text[i + 1])
                i += 1
            elif c == '"':
                in_str = False
        elif c == '"':
            in_str = True
            out.append(c)
        elif c == "/" and text[i:i + 2] == "//":
            while i < n and text[i] != "\n":
                i += 1
            continue
        else:
            out.append(c)
        i += 1
    return "".join(out)


def _mtime(path):
    try:
        return int(os.path.getmtime(path) * 1000)
    except OSError:
        return 0


# ───────────────────────── 작업 폴더(브랜치) 찾기

def _branch_of(root):
    """작업 폴더의 브랜치 이름 (git 을 부르지 않고 .git 파일만 읽음)."""
    dot = os.path.join(root, ".git")
    try:
        if os.path.isfile(dot):  # worktree: 'gitdir: <경로>'
            with open(dot, encoding="utf-8") as f:
                line = f.read().strip()
            gitdir = line.split(":", 1)[1].strip() if line.startswith("gitdir:") else ""
            # WSL 에서 만든 작업 폴더는 /mnt/c/… 로 적혀 있다 — 윈도우 파이썬에서 읽을 수 있게 바꿈
            m = re.match(r"^/mnt/([a-zA-Z])/(.*)$", gitdir)
            if m and os.name == "nt":
                gitdir = "%s:\\%s" % (m.group(1).upper(), m.group(2).replace("/", "\\"))
            head = os.path.join(gitdir, "HEAD")
        else:
            head = os.path.join(dot, "HEAD")
        with open(head, encoding="utf-8") as f:
            text = f.read().strip()
        return text.split("refs/heads/", 1)[1] if "refs/heads/" in text else text[:8]
    except (OSError, IndexError):
        return ""


def sources(self_root, main_root):
    """모델을 읽어 올 수 있는 폴더들: 이 보드가 있는 폴더, 원본(main) 폴더, 그 아래 작업 브랜치 폴더.
    [{key, label, branch, root, catalog_mtime, self}] — key 는 주소에 쓰는 이름."""
    out, seen = [], set()

    def add(key, root, kind):
        root = os.path.abspath(root)
        norm = os.path.normcase(root)
        cat = os.path.join(root, CATALOG_REL)
        if norm in seen or not os.path.isfile(cat):
            return
        seen.add(norm)
        out.append({"key": key, "root": root, "kind": kind, "branch": _branch_of(root),
                    "catalog_mtime": _mtime(cat),
                    "self": norm == os.path.normcase(os.path.abspath(self_root))})

    add("self", self_root, "self")
    add("main", main_root, "main")
    wt = os.path.join(main_root, ".claude", "worktrees")
    try:
        names = sorted(os.listdir(wt))
    except OSError:
        names = []
    for name in names:
        if re.match(r"^[A-Za-z0-9][A-Za-z0-9._-]*$", name):
            add("wt:" + name, os.path.join(wt, name), "worktree")
    for s in out:
        where = "원본 폴더" if s["kind"] == "main" else "작업 폴더 " + os.path.basename(s["root"])
        s["label"] = "%s — %s" % (s["branch"] or "?", where) + (" · 이 보드" if s["self"] else "")
    return out


def source_root(key, self_root, main_root):
    for s in sources(self_root, main_root):
        if s["key"] == key:
            return s["root"]
    return None


# ───────────────────────── 파일 찾기

def _inside(path, root):
    root = os.path.normcase(os.path.abspath(root))
    return os.path.normcase(os.path.abspath(path)).startswith(root + os.sep)


def resolve_file(root, rel):
    """'models/characters/Hero_Base.glb' 같은 주소 → 실제 파일. 허용된 폴더·확장자가 아니면 None."""
    rel = rel.replace("\\", "/").lstrip("/")
    head, _, rest = rel.partition("/")
    base = ROOTS.get(head)
    if not base or not rest:
        return None
    base = os.path.join(root, base)
    full = os.path.normpath(os.path.join(base, *rest.split("/")))
    if not _inside(full, base) or not full.lower().endswith(SERVE_EXT):
        return None
    return full if os.path.isfile(full) else None


def _model_file(models_dir, path):
    """목록의 path(확장자 없음) → (파일 이름, 크기, 고친 때). 유니티처럼 glb 를 먼저, 다음 gltf."""
    for ext in MODEL_EXT:
        full = os.path.join(models_dir, *(path + ext).split("/"))
        try:
            st = os.stat(full)
            return path + ext, st.st_size, int(st.st_mtime * 1000)
        except OSError:
            continue
    return None, 0, 0


def _loose_files(root, used):
    """목록에 없는 모델 파일: Resources/Models 에서 목록이 안 가리키는 것 + art/ai3d 의 납품 파일."""
    out = []
    for key, rel in ROOTS.items():
        base = os.path.join(root, rel)
        for folder, dirs, files in os.walk(base):
            dirs[:] = [d for d in dirs if not d.startswith(".")]
            for name in files:
                if not name.lower().endswith(MODEL_EXT):
                    continue
                full = os.path.join(folder, name)
                url = key + "/" + os.path.relpath(full, base).replace(os.sep, "/")
                if url in used:
                    continue
                try:
                    st = os.stat(full)
                except OSError:
                    continue
                out.append({"file": url, "bytes": st.st_size, "mtime": int(st.st_mtime * 1000)})
    out.sort(key=lambda x: x["file"].lower())
    return out


# ───────────────────────── 게임 코드에서 값 읽기

_NUM = r"(-?\d+(?:\.\d+)?)f?"


def _parse_species(text, warn):
    """CreatureView.Table 의 한 줄씩:  ["Draugr"] = new Species { Model = "…", WalkSpeed = 1.2f, … }"""
    out = {}
    if text is None:
        warn.append("CreatureView.cs 를 못 읽어 종별 속도·무기를 모릅니다")
        return out
    human = dict(re.findall(r'\["(\w+)"\]\s*=\s*"([^"]+)"', _block(text, "HumanAnims")))
    for m in re.finditer(r'\["(\w+)"\]\s*=\s*new Species\s*\{(.*?)\}\s*,?\s*$', text, re.M | re.S):
        name, body = m.group(1), m.group(2)
        model = re.search(r'Model\s*=\s*"([^"]+)"', body)
        if not model:
            continue
        sp = {"model": model.group(1)}
        for key, field in (("walk_speed", "WalkSpeed"), ("walk_anim", "WalkAnim"), ("lift", "Lift"),
                           ("weapon_scale", "WeaponScale"), ("length", "Length")):
            v = re.search(r"\b%s\s*=\s*%s" % (field, _NUM), body)
            if v:
                sp[key] = float(v.group(1))
        w = re.search(r'\bWeapon\s*=\s*"([^"]+)"', body)
        if w:
            sp["weapon"] = w.group(1)
        if re.search(r"\bHumanoid\s*=\s*true", body):
            sp["humanoid"] = True
            anims = dict(human)
            anims.update(re.findall(r'\["(\w+)"\]\s*=\s*"([^"]+)"', body))
            sp["anims"] = anims
        out[name] = sp
    if not out:
        warn.append("CreatureView.Table 모양이 바뀌어 종별 값을 못 읽었습니다")
    return out


def _block(text, name):
    """'name = new …{ … };' 한 덩어리 (없으면 빈 글)."""
    m = re.search(r"\b%s\b[^{;]*\{(.*?)\};" % re.escape(name), text or "", re.S)
    return m.group(1) if m else ""


def _parse_camera(text, warn):
    cam = {}
    if text:
        views = [{"name": n, "pitch": float(p), "distance": float(d)}
                 for n, p, d in re.findall(r'new View\("(\w+)",\s*%s,\s*%s\)' % (_NUM, _NUM), text)]
        if views:
            cam["views"] = views
        m = re.search(r"DefaultView\s*=\s*(\d+)", text)
        if m:
            cam["default"] = int(m.group(1))
        m = re.search(r"FieldOfView\s*=\s*%s" % _NUM, text)
        if m:
            cam["fov"] = float(m.group(1))
        m = re.search(r"Follow\s*=\s*%s" % _NUM, text)
        if m:
            cam["follow"] = float(m.group(1))
    if "views" not in cam:
        warn.append("CameraRig.cs 에서 카메라 각도를 못 읽어 기본값(A 50°·21m, B 40°·17m, C 35°·15m)을 씁니다")
    return cam


def _parse_toon(text, warn):
    """셰이더 Properties 의 숫자·색 기본값:  _ShadeStep ("…", Range(-1, 1)) = -0.1"""
    out = {}
    if text:
        for name, val in re.findall(r'^\s*(?:\[[^\]]*\]\s*)*(_\w+)\s*\("[^"]*",\s*[^=]*\)\s*=\s*([^\n{]+)', text, re.M):
            val = val.strip()
            if val.startswith("("):
                nums = re.findall(r"-?\d+(?:\.\d+)?", val)
                if len(nums) >= 3:
                    out[name] = [float(x) for x in nums[:4]]
            else:
                try:
                    out[name] = float(val)
                except ValueError:
                    pass
    if "_ShadeStep" not in out:
        warn.append("툰 셰이더 기본값을 못 읽어 뷰어 기본값을 씁니다")
    return out


def _code_names(scripts_dir):
    """게임 코드가 글자 그대로 부르는 이름들 (동작 이름·부품 이름 판별용)."""
    names = set()
    for folder, _dirs, files in os.walk(scripts_dir):
        for name in files:
            if name.endswith(".cs"):
                text = _read(os.path.join(folder, name)) or ""
                names.update(re.findall(r'"([A-Za-z0-9][A-Za-z0-9_.\-]{2,40})"', text))
    return names


def _const(text, name, warn, label):
    m = re.search(r"\b%s\s*=\s*%s" % (name, _NUM), text or "")
    if m:
        return float(m.group(1))
    warn.append("%s 값을 못 읽었습니다" % label)
    return None


_HEXV = r'H\("([0-9A-Fa-f]{6})"\)(?:\s*\*\s*([0-9.]+)f?)?'
_LOOK_COLORS = {"Sun": "sun", "AmbientSky": "amb_sky", "AmbientEquator": "amb_equator", "AmbientGround": "amb_ground",
                "Fog": "fog", "Plants": "plants", "Trees": "trees", "Stones": "stones"}
_LOOK_NUMS = {"SunIntensity": "sun_intensity", "ShadowStrength": "shadow", "FogNear": "fog_near", "FogFar": "fog_far",
              "Exposure": "exposure"}


def _look_fields(text):
    """RegionLook 한 덩어리(기본값 줄들이나 지역 한 칸)에서 화면 값을 읽는다. 색은 [hex, 배수]."""
    out = {}
    ground = re.search(r"Ground\s*=\s*new GroundPalette\s*\{(.*?)\}", text, re.S)
    if ground:
        m = re.search(r"\bGrass\s*=\s*" + _HEXV, ground.group(1))
        if m:
            out["grass"] = [m.group(1), 1.0]
        text = text.replace(ground.group(0), "")
    text = re.sub(r"Motes\s*=\s*new\[\].*", "", text, flags=re.S)     # 입자 색은 안 씀
    for name, key in _LOOK_COLORS.items():
        m = re.search(r"\b%s\s*=\s*%s" % (name, _HEXV), text)
        if m:
            out[key] = [m.group(1), float(m.group(2) or 1)]
    for name, key in _LOOK_NUMS.items():
        m = re.search(r"\b%s\s*=\s*%s" % (name, _NUM), text)
        if m:
            out[key] = float(m.group(1))
    return out


def _parse_region_looks(text, village_id="village"):
    """World/RegionLook.cs 의 지역 표 → {"default": {...}, "table": {지역 id: 기본값에서 바뀐 것만}}. 파일이 없으면(옛 브랜치) None."""
    if not text:
        return None
    cls = re.search(r"class RegionLook\b(.*?)static readonly Dictionary<string, RegionLook> Table", text, re.S)
    body = re.search(r"Dictionary<string, RegionLook> Table\s*=.*?\{(.*?)\n        \};", text, re.S)
    if not cls or not body:
        return None
    default = _look_fields(cls.group(1))
    gp = re.search(r"class GroundPalette\b.*?\bGrass\s*=\s*" + _HEXV, text, re.S)
    if gp:
        default["grass"] = [gp.group(1), 1.0]
    table = {}
    keys = list(re.finditer(r'\[(?:"([^"]+)"|GameData\.VillageId)\]\s*=\s*new RegionLook', body.group(1)))
    for i, k in enumerate(keys):
        end = keys[i + 1].start() if i + 1 < len(keys) else len(body.group(1))
        table[k.group(1) or village_id] = _look_fields(body.group(1)[k.end():end])
    return {"default": default, "table": table}


# ───────────────────────── 한 폴더의 자료 모으기

def info(root):
    """뷰어가 필요한 것 전부: 모델 목록(파일 크기 포함), 목록에 없는 파일, 게임 값."""
    warn = []
    cat_path = os.path.join(root, CATALOG_REL)
    catalog = _read_json(cat_path)
    if not isinstance(catalog, dict):
        return {"ok": False, "error": "모델 목록을 못 읽었어요: " + cat_path}
    models_dir = os.path.join(root, MODELS_REL)
    models, used = [], set()
    for m in catalog.get("models") or []:
        if not isinstance(m, dict) or not m.get("id"):
            continue
        rel, size, mt = _model_file(models_dir, str(m.get("path") or ""))
        e = {k: m.get(k) for k in ("id", "category", "sub", "group", "name_ko", "path", "size_m", "rigged",
                                   "anims", "attach", "source", "used_by", "notes")}
        e["file"] = "models/" + rel if rel else None
        e["bytes"], e["mtime"] = size, mt
        if rel:
            used.add("models/" + rel)
        models.append(e)

    scripts = os.path.join(root, GAME_REL, "Scripts")
    world = os.path.join(scripts, "World")
    data = _read_json(os.path.join(root, GAMEDATA_REL)) or {}
    if not data:
        warn.append("game_data.json 을 못 읽어 아이템·공룡 값을 모릅니다")
    character_cs = _read(os.path.join(world, "CharacterView.cs"))
    pm = re.search(r'PlayerModel\s*=\s*"([^"]+)"', character_cs or "")
    hidden = re.search(r'foreach \(var part in new\[\] \{([^}]*)\}\) Show\(part, false\)', character_cs or "")
    relax = re.search(r"\bHeroArmRelax\s*=\s*%s" % _NUM, character_cs or "")
    names = _code_names(scripts)
    clip_names = set()
    for m in models:
        for a in m.get("anims") or []:
            clip_names.add(str(a).split("|")[-1])

    def keep(rows, keys):
        return [{k: r[k] for k in keys if k in r} for r in rows if isinstance(r, dict)]

    game = {
        "player_model": pm.group(1) if pm else "characters.barbarian",
        "hidden_parts": re.findall(r'"([^"]+)"', hidden.group(1)) if hidden else
        ["Barbarian_Round_Shield", "Mug", "2H_Axe", "1H_Axe_Offhand"],
        "species": _parse_species(_read(os.path.join(world, "CreatureView.cs")), warn),
        "camera": _parse_camera(_read(os.path.join(world, "CameraRig.cs")), warn),
        "toon": _parse_toon(_read(os.path.join(root, GAME_REL, "Resources", "Shaders", "HorangoToon.shader")), warn),
        "player_speed": _const(_read(os.path.join(scripts, "Core", "Movement.cs")), "PlayerSpeed", warn, "주인공 걷는 속도"),
        "roll_time": _const(_read(os.path.join(scripts, "Player", "PlayerMotor.cs")), "RollTime", warn, "구르기 시간"),
        "player": data.get("Player") or {},
        "items": keep(data.get("Items") or [], ("Id", "Name", "Kind", "Slot", "Tool", "Speed", "Tier")),
        "creatures": keep(data.get("Creatures") or [], ("Species", "Name", "Model", "Scale", "Tint", "Speed", "Rank")),
        "mercs": keep(data.get("Mercs") or [], ("Id", "Name", "Model", "Weapon", "Role", "Speed")),
        "arm_relax": float(relax.group(1)) if relax else 0,       # 주인공 팔 내리기(도) — 없으면(옛 브랜치) 0
        "region_looks": _parse_region_looks(_read(os.path.join(world, "RegionLook.cs"))),
        "regions": keep(data.get("Regions") or [], ("Id", "Name", "Light", "Fog", "Dungeon")),
        # 게임 코드가 이름으로 부르는 동작만 추림 (목록의 동작 이름과 겹치는 것)
        "used_anims": sorted(names & clip_names),
    }
    return {"ok": True, "root": root, "catalog_mtime": _mtime(cat_path),
            "categories": catalog.get("categories") or {}, "models": models,
            "loose": _loose_files(root, used), "game": game, "warnings": warn,
            "sig": signature(root)}


def signature(root):
    """목록·수치·모델 폴더가 바뀌었는지 가볍게 알아보는 표시 (모델 파일 하나하나는 안 봄)."""
    parts = [_mtime(os.path.join(root, CATALOG_REL)), _mtime(os.path.join(root, GAMEDATA_REL))]
    for rel in (MODELS_REL, AI3D_REL):
        newest, count = 0, 0
        for folder, dirs, files in os.walk(os.path.join(root, rel)):
            dirs[:] = [d for d in dirs if not d.startswith(".")]
            for name in files:
                if name.lower().endswith(MODEL_EXT):
                    count += 1
                    newest = max(newest, _mtime(os.path.join(folder, name)))
        parts += [count, newest]
    return ":".join(str(p) for p in parts)
