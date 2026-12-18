#!/usr/bin/env python3
"""모델 텍스처를 빌드에서 GPU 압축(PC BC7/DXT · 모바일 ASTC)되게 하고, 화면에 보이는 크기로 줄인다.

  python3 tools/shrink_textures.py            # 전부 처리 (이미 처리한 것은 그대로 둔다)
  python3 tools/shrink_textures.py --dry      # 무엇이 어떻게 바뀌는지 표만 본다
  python3 tools/shrink_textures.py --check    # 처리 안 된 것이 있으면 종료 코드 1 (빌드 전 점검용)
  python3 tools/shrink_textures.py --list     # 텍스처별 표(원본 크기 → 빌드 크기·어림 용량)까지 전부

왜: glb 안에 든 텍스처는 유니티(glTFast)가 압축 없이 빌드에 넣는다(1024² 한 장 = 5.6MB).
    glb 밖 PNG는 유니티 텍스처 가져오기가 맡아서 플랫폼별로 압축한다(같은 1024² = 0.7~1.4MB).

하는 일
 1) glb 안 텍스처를 그 폴더의 textures/<모델>_<쓰임>.png 로 꺼내고 glb는 그 파일을 가리키게 한다.
    그림은 바이트 그대로 꺼낸다(다시 저장하지 않음). 뼈대·동작·메시 데이터도 바이트 그대로 — 저장 전에 대조한다.
 2) 텍스처 .meta 에 아래 RULES 표의 '빌드에 들어갈 최대 크기'와 '압축 품질'을 적는다.
    원본 그림은 줄이지 않는다 — 흐려 보이면 표의 숫자만 올리고 다시 돌리면 된다.
 3) 어느 모델도 안 쓰는 텍스처를 알려 준다(지우지는 않는다).

같은 입력이면 같은 결과가 나온다(.meta 의 guid 도 경로에서 만든다). 표준 라이브러리만 쓴다.
"""
import argparse, fnmatch, hashlib, json, os, struct, sys, re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELS = "unity/Assets/Game/Resources/Models"
ASSET_PREFIX = "Assets/Game/Resources/Models/"

# ───────── 규칙 표 ─────────
# (텍스처 경로 무늬 — Models/ 아래, 위에서부터 처음 맞는 줄, 빌드 최대 크기, 압축 품질)
#   high   = PC BC7 · 모바일 ASTC 4x4 (1픽셀 1바이트, 눈으로 원본과 구분 안 됨)
#   normal = PC DXT1/DXT5 · 모바일 ASTC 6x6 (불투명이면 1픽셀 0.5바이트)
# 기준(게임 카메라: 위에서 50°쯤, 캐릭터가 화면 높이의 1/6): 화면에 크게 잡히는 것은 1024, 손에 드는 것·작은 소품은 512.
RULES = [
    ("*_mr.*",                                   256, "normal"),  # 금속·거칠기 맵 — 툰 화면에선 안 쓰고, 툰을 꺼도 거칠기만 살짝
    ("characters/*",                            1024, "high"),    # 주인공·용병
    ("creatures/ai3d/textures/barrow_king_*",   1024, "high"),    # 보스
    ("creatures/*",                              512, "high"),    # 일반 몬스터
    ("equipment/*",                              512, "high"),    # 손에 드는 장비·방어구
    ("buildings/ai3d/*",                        1024, "high"),    # 문·제단 (화면에 크게 선다)
    ("environment/ai3d/textures/Tree_*",        1024, "high"),    # 나무 (키 4~6m)
    ("environment/ai3d/textures/Node_Amber_Tree_*", 1024, "high"),
    ("environment/ai3d/*",                       512, "high"),    # 돌·풀·광석 등 흩뿌리는 소품
    ("environment/textures/*",                  1024, "normal"),  # 무료 팩 나무·돌이 같이 쓰는 텍스처
    ("*",                                       1024, "normal"),
]
# 코드가 이름으로 불러 쓰는 텍스처 (모델이 안 가리켜도 '안 씀'으로 치지 않는다)
USED_BY_CODE = {"environment/textures/Leaves_TwistedTree.png"}

# 유니티 6000.6 이 새 PNG에 만들어 주는 .meta 그대로 (@이름@ 자리만 채운다)
META_TEMPLATE = """fileFormatVersion: 2
guid: @guid@
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: @srgb@
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: @size@
  textureSettings:
    serializedVersion: 2
    filterMode: @filter@
    aniso: 1
    mipBias: 0
    wrapU: @wrapu@
    wrapV: @wrapv@
    wrapW: 0
  nPOTScale: 1
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 100
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: @alpha@
  alphaIsTransparency: 0
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: @size@
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: @comp@
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: Standalone
    maxTextureSize: @size@
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: @comp@
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: @size@
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: @comp@
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


# ───────── glb 읽기·쓰기 ─────────
def parse_glb(b):
    if b[:4] != b"glTF": raise ValueError("glb 아님")
    n, kind = struct.unpack("<I4s", b[12:20])
    if kind != b"JSON": raise ValueError("JSON 덩어리가 먼저 와야 함")
    j = json.loads(b[20:20 + n])
    rest = b[20 + n:]
    binary = b""
    if len(rest) >= 8:
        m, kind = struct.unpack("<I4s", rest[:8])
        if kind == b"BIN\0": binary = rest[8:8 + m]
    return j, binary


def glb_bytes(j, binary):
    js = json.dumps(j, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    js += b" " * (-len(js) % 4)
    binary = bytes(binary) + b"\0" * (-len(binary) % 4)
    total = 12 + 8 + len(js) + 8 + len(binary)
    return struct.pack("<4sII", b"glTF", 2, total) + struct.pack("<I4s", len(js), b"JSON") + js + struct.pack("<I4s", len(binary), b"BIN\0") + binary


def view_bytes(j, binary, i):
    bv = j["bufferViews"][i]
    o = bv.get("byteOffset", 0)
    return binary[o:o + bv["byteLength"]]


def walk_views(node, fn):
    """JSON 어디에 있든 "bufferView": 정수 를 찾아 fn(옛 번호)가 돌려준 값으로 바꾼다."""
    if isinstance(node, dict):
        for k, v in node.items():
            if k == "bufferView" and isinstance(v, int): node[k] = fn(v)
            else: walk_views(v, fn)
    elif isinstance(node, list):
        for v in node: walk_views(v, fn)


def signature(j, binary):
    """그림을 뺀 나머지(뼈대·동작·메시)의 지문 — 버퍼 위치 대신 실제 바이트의 해시로 견준다."""
    c = json.loads(json.dumps(j))
    views = c.pop("bufferViews", [])
    c.pop("buffers", None); c.pop("images", None)
    def h(i):
        bv = views[i]
        return [hashlib.sha1(view_bytes(j, binary, i)).hexdigest(), bv.get("byteStride"), bv.get("target")]
    walk_views(c, h)
    return json.dumps(c, sort_keys=True)


def image_info(data):
    """(확장자, 가로, 세로, 알파 채널 있음)"""
    if data[:8] == b"\x89PNG\r\n\x1a\n":
        w, h = struct.unpack(">II", data[16:24])
        return ".png", w, h, data[25] in (4, 6) or b"tRNS" in data[:4096]
    if data[:2] == b"\xff\xd8":
        i = 2
        while i + 9 < len(data):
            if data[i] != 0xFF: i += 1; continue
            mk = data[i + 1]
            if mk in (0xC0, 0xC1, 0xC2):
                h, w = struct.unpack(">HH", data[i + 5:i + 9])
                return ".jpg", w, h, False
            if mk in (0xD8, 0x01) or 0xD0 <= mk <= 0xD7: i += 2; continue
            i += 2 + struct.unpack(">H", data[i + 2:i + 4])[0]
    return None, 0, 0, False


ROLES = (("base", lambda m: m.get("pbrMetallicRoughness", {}).get("baseColorTexture")),
         ("mr", lambda m: m.get("pbrMetallicRoughness", {}).get("metallicRoughnessTexture")),
         ("normal", lambda m: m.get("normalTexture")),
         ("occlusion", lambda m: m.get("occlusionTexture")),
         ("emissive", lambda m: m.get("emissiveTexture")))


def image_uses(j):
    """그림 번호 → {'roles': [...], 'alpha': 투명 잘라내기·반투명에 쓰임, 'sampler': {...}}"""
    uses = {}
    for m in j.get("materials", []):
        for role, get in ROLES:
            t = get(m)
            if not t: continue
            tex = j["textures"][t["index"]]
            if "source" not in tex: continue
            u = uses.setdefault(tex["source"], {"roles": [], "alpha": False, "sampler": {}})
            if role not in u["roles"]: u["roles"].append(role)
            if role == "base" and m.get("alphaMode", "OPAQUE") != "OPAQUE": u["alpha"] = True
            if "sampler" in tex: u["sampler"] = j.get("samplers", [])[tex["sampler"]]
    return uses


# ───────── 텍스처 .meta ─────────
def rule_for(rel):
    for pat, size, quality in RULES:
        if fnmatch.fnmatchcase(rel, pat): return size, quality
    return 1024, "normal"


def pot(n):
    """유니티 기본(가장 가까운 2의 거듭제곱)."""
    p = 1
    while p * 2 <= n: p *= 2
    return p * 2 if n - p > p * 2 - n else p


def built_size(w, h, limit):
    w, h = pot(w), pot(h)
    while max(w, h) > limit: w //= 2; h //= 2
    return max(w, 1), max(h, 1)


def meta_get(text, key):
    m = re.search(r"^\s*" + key + r": (-?\d+)\s*$", text, re.M)
    return int(m.group(1)) if m else None


def meta_set(text, key, value):
    return re.sub(r"^(\s*(?:- )?" + key + r": )-?\d+\s*$", lambda m: m.group(1) + str(value), text, flags=re.M)


def new_meta(rel, use, limit, quality):
    roles = use["roles"] if use else ["base"]
    s = use["sampler"] if use else {}
    color = "base" in roles or "emissive" in roles or not roles
    minf, magf = s.get("minFilter"), s.get("magFilter")
    filt = 2 if minf == 9987 else 0 if minf in (9728, 9984, 9986) or (minf is None and magf == 9728) else 1
    wrap = {33071: 1, 33648: 2}
    vals = {"guid": hashlib.md5((ASSET_PREFIX + rel).encode("utf-8")).hexdigest(),
            "srgb": 1 if color else 0, "filter": filt,
            "wrapu": wrap.get(s.get("wrapS"), 0), "wrapv": wrap.get(s.get("wrapT"), 0),
            "alpha": 1 if (use is None or use["alpha"]) else 0, "size": limit, "comp": 2 if quality == "high" else 1}
    text = META_TEMPLATE
    for k, v in vals.items(): text = text.replace("@" + k + "@", str(v))
    return text


def bytes_estimate(w, h, alpha, quality=None):
    """빌드에 들어가는 어림 용량(밉맵 포함). quality None = 압축 없음(glb 안에 든 그림)."""
    per = 4.0 if quality is None else 1.0 if (quality == "high" or alpha) else 0.5
    return int(w * h * per * 4 / 3)


# ───────── 본 작업 ─────────
def split(blob, stem, log=None):
    """glb 바이트 → (그림을 뺀 glb 바이트 또는 None(꺼낼 것 없음), 꺼낸 그림 [(파일 이름, 바이트, 쓰임, (가로, 세로, 알파))], 바깥 그림 [(uri, 쓰임)])"""
    j, binary = parse_glb(blob)
    if len(j.get("buffers", [])) > 1:
        if log: log(f"  ! {stem}.glb: 버퍼가 여럿이라 건너뜀")
        return None, [], []
    uses = image_uses(j)
    before = signature(j, binary)
    inside, outside, taken = [], [], set()
    for i, im in enumerate(j.get("images", [])):
        use = uses.get(i)
        if "bufferView" not in im:
            uri = im.get("uri", "")
            if uri and not uri.startswith("data:"): outside.append((uri, use))
            continue
        data = view_bytes(j, binary, im["bufferView"])
        ext, w, h, alpha = image_info(data)
        if ext is None:
            if log: log(f"  ! {stem}.glb 그림 #{i}: PNG·JPG가 아니라 꺼내지 못함(그대로 둠)")
            continue
        name = f"{stem}_{'_'.join(use['roles']) if use else 'img%d' % i}"
        if name in taken: name += f"_{i}"
        taken.add(name)
        inside.append((name + ext, data, use, (w, h, alpha)))
        del im["bufferView"]; im.pop("mimeType", None)
        im["uri"] = "textures/" + name + ext
    if not inside: return None, [], outside
    # 아직 쓰이는 버퍼 조각만 원래 순서대로 다시 담는다 (조각 안의 바이트는 그대로, 4바이트 맞춤)
    used = set(); walk_views(j, lambda v: (used.add(v), v)[1])
    remap, nb, nv = {}, bytearray(), []
    for old, bv in enumerate(j.get("bufferViews", [])):
        if old not in used: continue
        nb += b"\0" * (-len(nb) % 4)
        nbv = dict(bv); nbv["byteOffset"] = len(nb)
        nb += view_bytes(j, binary, old)
        remap[old] = len(nv); nv.append(nbv)
    walk_views(j, lambda v: remap[v])
    j["bufferViews"] = nv
    j["buffers"][0]["byteLength"] = len(nb) + (-len(nb) % 4)
    if signature(j, bytes(nb)) != before:
        raise RuntimeError(f"{stem}.glb: 그림 말고 다른 데이터(뼈대·동작·메시)가 달라짐 — 저장하지 않음")
    return glb_bytes(j, nb), inside, outside


def same_as_source(blob, dst):
    """dst(게임 폴더의 glb)가 원본 glb(blob)를 이 도구로 처리한 결과와 같은가 — import_ai3d.py 가 '바뀐 것만 복사'할 때 쓴다."""
    if not os.path.exists(dst): return False
    have = open(dst, "rb").read()
    if have == blob: return True
    out, inside, _ = split(blob, os.path.splitext(os.path.basename(dst))[0])
    if out is None or out != have: return False
    for name, data, _, _ in inside:
        t = os.path.join(os.path.dirname(dst), "textures", name)
        if not (os.path.exists(t) and open(t, "rb").read() == data): return False
    return True


def extract(path, rel, dry, log):
    """glb 한 개: 안에 든 그림을 꺼낸다. 돌려주는 값 = ([(텍스처 rel, 쓰임, 안에 있던 그림의 (가로, 세로, 알파) 또는 None)], 바꿨나)"""
    d = os.path.dirname(rel)
    out, inside, outside = split(open(path, "rb").read(), os.path.splitext(os.path.basename(rel))[0], log)
    refs = [(os.path.normpath(os.path.join(d, uri)).replace("\\", "/"), use, None) for uri, use in outside]
    refs += [(f"{d}/textures/{name}", use, dims) for name, data, use, dims in inside]
    if out is None or dry: return refs, out is not None
    for name, data, use, dims in inside:
        full = os.path.join(os.path.dirname(path), "textures", name)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        if not (os.path.exists(full) and open(full, "rb").read() == data):
            with open(full, "wb") as f: f.write(data)
    tmp = path + ".tmp"
    with open(tmp, "wb") as f: f.write(out)
    os.replace(tmp, path)
    return refs, True


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--dry", action="store_true", help="바꾸지 않고 표만")
    ap.add_argument("--check", action="store_true", help="처리할 것이 남았으면 종료 코드 1")
    ap.add_argument("--list", action="store_true", help="텍스처별 표까지 전부")
    a = ap.parse_args(argv)
    dry = a.dry or a.check
    base = os.path.join(ROOT, MODELS)
    lines = []; log = lines.append

    tex = {}      # 텍스처 rel → {'use', 'models': [...], 'embedded': (w, h, alpha) 또는 None}
    changed = []
    for dp, dn, fn in sorted(os.walk(base)):
        for f in sorted(fn):
            rel = os.path.relpath(os.path.join(dp, f), base).replace("\\", "/")
            if f.lower().endswith(".glb"):
                refs, did = extract(os.path.join(dp, f), rel, dry, log)
                if did: changed.append(f"텍스처 꺼냄   {rel}  ({sum(1 for r in refs if r[2])}장)")
            elif f.lower().endswith(".gltf"):
                j = json.load(open(os.path.join(dp, f), encoding="utf-8"))
                uses = image_uses(j)
                refs = [(os.path.normpath(os.path.join(os.path.dirname(rel), im["uri"])).replace("\\", "/"), uses.get(i), None)
                        for i, im in enumerate(j.get("images", [])) if im.get("uri") and not im["uri"].startswith("data:")]
            else: continue
            for trel, use, emb in refs:
                t = tex.setdefault(trel, {"use": use, "models": [], "embedded": None})
                t["models"].append(rel)
                if emb: t["embedded"] = emb
                if use and t["use"] is None: t["use"] = use

    # 모델이 안 가리키는 그림 파일도 표에 넣는다(규칙은 똑같이 적용)
    unused = []
    for dp, dn, fn in sorted(os.walk(base)):
        for f in sorted(fn):
            if not f.lower().endswith((".png", ".jpg", ".jpeg")): continue
            rel = os.path.relpath(os.path.join(dp, f), base).replace("\\", "/")
            if rel not in tex:
                tex[rel] = {"use": None, "models": [], "embedded": None}
                if rel not in USED_BY_CODE: unused.append(rel)

    rows, groups = [], {}
    for trel in sorted(tex):
        t = tex[trel]
        full = os.path.join(base, trel)
        limit, quality = rule_for(trel)
        if t["embedded"] and not os.path.exists(full):       # --dry: 아직 glb 안에 있음
            w, h, alpha = t["embedded"]
            alpha_used = bool(t["use"] and t["use"]["alpha"])
            was = bytes_estimate(pot(w), pot(h), alpha, None)
            meta = None
        elif os.path.exists(full):
            _, w, h, alpha = image_info(open(full, "rb").read(64 * 1024))
            mp = full + ".meta"
            meta = open(mp, encoding="utf-8").read() if os.path.exists(mp) else None
            fresh = meta is None
            if fresh: meta = new_meta(trel, t["use"], limit, quality)
            alpha_used = alpha and meta_get(meta, "alphaUsage") != 0
            cur, curq = meta_get(meta, "maxTextureSize"), "high" if meta_get(meta, "textureCompression") == 2 else "normal"
            was = bytes_estimate(pot(w), pot(h), alpha, None) if t["embedded"] else bytes_estimate(*built_size(w, h, cur), alpha_used, curq)
            new = meta
            if built_size(w, h, cur) != built_size(w, h, limit): new = meta_set(new, "maxTextureSize", limit)
            if curq != quality: new = meta_set(new, "textureCompression", 2 if quality == "high" else 1)
            if fresh or new != meta:
                changed.append(f"{'설정 새로   ' if fresh else '설정 바꿈   '} {trel}  → 최대 {limit}, {quality}")
                if not dry:
                    with open(mp, "w", encoding="utf-8", newline="\n") as f: f.write(new)
        else:
            log(f"  ! 텍스처 파일 없음: {trel}  ← {t['models'][0]}"); continue
        bw, bh = built_size(w, h, limit)
        now = bytes_estimate(bw, bh, alpha_used, quality)
        rows.append((trel, w, h, bw, bh, quality, was, now, len(t["models"])))
        parts = os.path.dirname(trel).split("/")
        if parts[-1].lower() == "textures": parts = parts[:-1]
        g = groups.setdefault("/".join(parts), [0, 0, 0])
        g[0] += 1; g[1] += was; g[2] += now

    mb = lambda n: f"{n / 1048576:7.1f}MB"
    if a.list:
        print(f"{'텍스처':58s} {'원본':>9s} {'빌드':>9s} {'압축':6s} {'전':>9s} {'후':>9s} 쓰는 모델")
        for trel, w, h, bw, bh, q, was, now, n in rows:
            print(f"{trel:60s} {w:4d}x{h:<4d} {bw:4d}x{bh:<4d} {q:6s} {mb(was)} {mb(now)} {n}")
        print()
    print(f"{'묶음':28s} {'장':>3s} {'전(어림)':>10s} {'후(어림)':>10s}")
    for g in sorted(groups):
        print(f"{g:30s} {groups[g][0]:3d} {mb(groups[g][1])} {mb(groups[g][2])}")
    print(f"{'합계':30s} {sum(v[0] for v in groups.values()):3d} {mb(sum(v[1] for v in groups.values()))} {mb(sum(v[2] for v in groups.values()))}")
    if unused:
        print("\n어느 모델도 안 쓰는 텍스처(Resources 안이라 빌드에는 들어감 — 지워도 됨):")
        for u in unused: print("   ", u)
    for l in lines: print(l)
    print()
    if changed:
        print(("바꿀 것" if dry else "바꾼 것") + f" {len(changed)}건:")
        for c in changed: print("  ", c)
        if not dry: print("\n다음: tools/unity.sh setup (유니티가 새 텍스처를 가져온다) → test·playtest")
    else:
        print("바꿀 것 없음 — 전부 처리돼 있음")
    return 1 if (a.check and changed) else 0


if __name__ == "__main__":
    sys.exit(main())
